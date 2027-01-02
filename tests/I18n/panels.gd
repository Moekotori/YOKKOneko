extends SceneTree
## Switch existing panels, including edited fields and values wider than the demo data.

const Tuning := preload("res://app/play_tuning.gd")
const LANGUAGES := ["zh_CN", "en", "ko", "ja", "zh_CN"]
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var host := Control.new()
	root.add_child(host)
	host.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	# A nested skin picker does not open a library, start imports or read any user skins.
	var skins := preload("res://pages/skins/skins.tscn").instantiate()
	var offset := preload("res://pages/play/offset/offset.tscn").instantiate()
	var replays := preload("res://pages/song_select/replays/import_options.tscn").instantiate()
	var sheet := preload("res://components/studio_sheet.tscn").instantiate()
	for panel in [skins, offset, replays, sheet]:
		host.add_child(panel)
	skins.show()
	var importer := skins.get_node("%Import") as MenuButton
	var exporter := skins.get_node("%Export") as MenuButton
	importer.configure(true, true)
	exporter.configure({"id": "sample", "name": "Sample"}, 4)
	skins.display.configure({"variant": 1, "stage_cover": true, "top": 32, "bottom": 31,
		"cut": 1.5, "center": false, "plain": true, "mute": false}, PackedStringArray(["Blue"]))
	var original: Dictionary = skins.display.values()
	skins._local_imported(0, 0, PackedStringArray([
		JSON.stringify(["issue.file", "Today · Blue.osk", "skins.decode_error"]), "raw diagnostic"]))
	offset.open(Tuning.new(false), {"identity": "test", "title": "Blue Signal", "version": "Insane",
		"stable_ms": 12}, false, false, -14)
	var editor := offset.get_node("%Editor")
	editor.entry.text = "-109"
	editor.commit()
	var total: String = offset.get_node("%Total").text
	editor.entry.text = "-"
	editor.commit()
	replays.size.x = 820
	replays.show_auto(true)
	replays.report({"ready": 12385, "total": 24365, "added": 12, "duplicates": 53,
		"skipped": 7, "limited": true, "issues": ["sample"]})
	sheet.present("studio.report", "", Vector2(1060, 850), false)
	var early: Label = sheet.label(sheet.row(), "studio.early", Color.WHITE, 26, [326])
	var hint: Label = sheet.paragraph(sheet.items, "stats.explain", Color.WHITE, 18, ["osu!mania"])
	var button: Button = sheet.action("studio.correct", Callable(), false, [-14])
	for code in LANGUAGES:
		TranslationServer.set_locale(code)
		await process_frame
		await process_frame
		var variants := skins.display.get_node("Variants") as OptionButton
		_check(replays.get_node("%Auto").atr(replays.get_node("%Auto").text) == tr("replays.auto_on"), "Replay import translation")
		_check(skins.display.values() == original, "Skin settings changed")
		_check(skins.status.tooltip_text == "Today · Blue.osk · " + tr("skins.decode_error") + "\n" + tr("issue.system.fallback"),
			"Skin filename or error changed")
		_check(variants.get_item_text(1) == tr("skins.cover") % "Blue", "Cover name")
		_check(importer.get_popup().get_item_tooltip(2) == tr("skins.local_hint"), "Local import hint")
		_check(importer.get_global_rect().end.x <= exporter.global_position.x and
			exporter.get_global_rect().end.x <= skins.get_node("%View").global_position.x,
			"Skin transfer buttons overlap the preview selector")
		for key in ["Hint", "LayoutHint"]:
			var label := skins.display.get_node(key) as Label
			_check(label.get_visible_line_count() >= label.get_line_count(), "Clipped skin hint " + key)
		_check(editor.entry.text == "-" and offset.get_node("%Apply").disabled, "Uncommitted offset was lost")
		_check(offset.get_node("%Total").text == total, "Effective offset changed")
		_check(offset.get_node("%Effective").get_global_rect().end.x < offset.get_node("%Total").global_position.x,
			"Offset label overlaps its value")
		_check(offset.get_node("%Keys").get_global_rect().end.x < offset.get_node("%Cancel").global_position.x,
			"Offset shortcut overlaps Cancel")
		var limits: Array = Tuning.LIMITS.song
		_check(offset.get_node("%Status").text == tr("offset.invalid") % [limits[0], limits[1]], "Offset warning")
		var summary := replays.get_node("%Summary") as Label
		_check(summary.text == tr("replays.summary") % [12385, 24365], "Stale replay count")
		_fits(summary)
		_check(replays.get_node("%Status").tooltip_text.ends_with(tr("replays.limit")), "Replay limit hint")
		_check(early.text == tr("studio.early") % 326, "Stale analysis")
		_check(button.text == tr("studio.correct") % -14, "Stale action")
		_check(hint.get_visible_line_count() >= hint.get_line_count(), "Hidden explanation")
	skins._offer("skin.zip", PackedStringArray(["", "alt"]), PackedStringArray(["", "Today"]))
	var choices := skins.configurations as ItemList
	_check(choices.get_item_auto_translate_mode(0) == Node.AUTO_TRANSLATE_MODE_ALWAYS, "Default preset")
	_check(choices.get_item_text(1) == "Today" and not choices.can_auto_translate(), "User preset name")
	host.queue_free()
	await process_frame
	print("i18n panels: %d errors" % _errors)
	quit(1 if _errors else 0)

func _fits(label: Label) -> void:
	var font := label.get_theme_font("font")
	var px := label.get_theme_font_size("font_size")
	var width := font.get_string_size(label.atr(label.text), HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	_check(width <= label.size.x + 1, "Clipped text " + label.text)

func _check(valid: bool, message: String) -> void:
	if not valid:
		_errors += 1
		printerr(TranslationServer.get_locale(), " ", message)
