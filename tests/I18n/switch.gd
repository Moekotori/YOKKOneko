extends SceneTree
## Exercise live controls without saving anything to the player's profile.

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var language := root.get_node("Language")
	_check(language.resolve("system", "zh_HK") == "zh_CN", "Chinese locale")
	_check(language.resolve("system", "fr_FR") == "en", "Fallback locale")
	_check(language.resolve("en", "zh_CN") == "en", "Explicit preference")
	_check(language.resolve("invalid", "zh_CN") == "zh_CN", "Unknown preference")
	_check(language.choose("invalid") == ERR_INVALID_PARAMETER, "Invalid choice")

	var home := load("res://pages/home/home.tscn").instantiate() as Control
	var output := load("res://components/audio_output/output.tscn").instantiate() as Window
	root.add_child(home)
	root.add_child(output)
	home.get_node("Tools/Settings").pressed.emit()
	var drawer := home.get_node("Settings")
	var search := drawer.get_node("%Search") as LineEdit
	var buffers := output.get_node("%Frames") as OptionButton
	buffers.select(2)
	for code in ["zh_CN", "en", "zh_CN"]:
		TranslationServer.set_locale(code)
		await process_frame
		var chinese: bool = code == "zh_CN"
		_check(tr("settings.title") == ("设置" if chinese else "Settings"), "Translation")
		var title := drawer.get_node("%Title") as Label
		_check(title.is_visible_in_tree() and title.tr(title.text) == tr("settings.title"), "Drawer title")
		_check(title.get_global_rect().end.x < search.global_position.x, "The localized title fits beside search")
		var tabs := drawer.get_node("%Tabs") as HBoxContainer
		_check(tabs.get_global_rect().end.x < drawer.get_node("%Edited").global_position.x,
				"Category labels fit beside the changes filter")
		_check(search.tr(search.placeholder_text) == ("搜索设置" if chinese else "Search settings"), "Search hint")
		_check(home.get_node("Menu/Play/Caption/Title").visible == chinese, "Menu")
		_check(home.get_node("Player/Pick/Tempo").text == "128 BPM", "Home player tempo")
		_check(drawer.get_node("%Level").tooltip_text == tr("settings.percent_hint") % [0, 100], "Volume limits")
		_check(drawer.get_node("%ScaleLevel").tooltip_text == tr("settings.percent_hint") % [40, 100], "Scale limits")
		var play := home.get_node("Menu/Play/Caption") as HBoxContainer
		var line := home.get_node("Menu/Cursor/End") as ColorRect
		var width := play.get_combined_minimum_size().x * play.get_global_transform().get_scale().x
		var gap := line.get_global_rect().end.x - play.global_position.x - width
		_check(gap >= 0 and gap < 12, "The underline follows the localized title")
		_check(buffers.selected == 2 and buffers.get_item_text(2) == tr("audio.frames") % 64, "Buffer")
		for query in ["language", "语言", "English"]:
			search.text = query
			search.text_changed.emit(query)
			_check(drawer.get_node("%LanguageChoice").is_visible_in_tree(), "Search " + query)
			_check(not drawer.get_node("%Gain").is_visible_in_tree(), "Filter " + query)
	home.queue_free()
	output.queue_free()
	await process_frame
	print("i18n switch: %d errors" % _errors)
	quit(1 if _errors else 0)

func _check(ok: bool, description: String) -> void:
	if not ok:
		_errors += 1
		printerr(description)
