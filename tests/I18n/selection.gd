extends SceneTree
## Switch while the settings drawer has disabled input on the song list.

class Catalog extends "res://dev/song_select_preview.gd":
	var requests := 0

	func _ready() -> void:
		set_process_unhandled_key_input(false)

	func RequestDetails(_index: int) -> void:
		requests += 1

	func Row(position: int) -> Dictionary:
		var row := super.Row(position)
		if row.has("kind"):
			row = row.duplicate()
			row.kind = 7 # Added date
			row.title_key = "Today"
			row.title = tr(row.title_key)
		return row

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	TranslationServer.set_locale("zh_CN")
	var demo := Catalog.new()
	root.add_child(demo)
	var page := preload("res://pages/song_select/song_select.tscn").instantiate()
	root.add_child(page)
	page.configure({"motion": false, "gain": 0.0, "muted": true})
	page.bind(demo)
	await process_frame
	var initial := demo.requests
	var raw := page.info.get_node("Info/Title") as Label
	raw.text = "Today"
	var bpm: Node = page.popups.get_node("Scroll/Bpm")
	bpm.select_chart({"index": 8, "bpm": 165.0, "common_bpm": true})
	bpm.configure({"rate": 1.0, "dynamic": false, "rate_min": 0.1, "rate_max": 3.0})
	bpm.get_node("Target").text = "172.5"
	page.popups.show_od({"od": 9.0, "automatic": true, "label": "OD9"})
	page.bars.show_mods({"rate": 1.0, "codes": "HD", "details": "HD"}, page.shortcuts)
	page.process_mode = Node.PROCESS_MODE_DISABLED
	for locale in ["ko", "ja", "en", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		_check(raw.atr(raw.text) == "Today", "Song title is metadata")
		_check(bpm.get_node("Source").text.begins_with(tr("bpm.common")), "Target BPM source")
		_check(bpm.get_node("Target").text == "172.5", "Language change overwrote a pending BPM")
		_check(page.popups.get_node("Scroll/Od/Entry").tooltip_text == tr("select.od_hint") % "OD9", "OD hint")
		_check(page.bars.get_node("Footer/Mods").tooltip_text == "HD\n" + tr("select.clear_mods"), "Active Mod hint")
		_check(page.bars.get_node("Footer/Start").caption == "select.launch", "Launch caption")
		_check(page.bars.get_node("Header/Open").tooltip_text == tr("select.sources") % page.shortcuts.label("sources"),
				"Open hint " + locale)
		_check(page.bars.get_node("Footer/Speed").tooltip_text == tr("select.speed") % ["Ctrl+↑", "Ctrl+↓"],
				"Speed hint " + locale)
		_check(page.popups.get_node("Sources/Replay").caption == "select.replay" and tr("select.replay") != "select.replay", "Replay import " + locale)
		var scratch: BaseButton = page.bars.search.scratch_button
		var font := scratch.get_theme_font("body", "Song")
		# The disc and disclosure arrow reserve 43 and 38 units on the compact button.
		for key in ["select.scratch", "select.scratch_on", "select.scratch_off"]:
			var width := font.get_string_size(tr(key), HORIZONTAL_ALIGNMENT_LEFT, -1, 14).x
			_check(width <= scratch.size.x - 43 - 38, "Scratch filter fits in " + locale)
		_check(demo.requests == initial and initial > 0, "Changing language must keep the current selection")
	page.process_mode = Node.PROCESS_MODE_INHERIT
	page._group_by(3)
	await process_frame
	TranslationServer.set_locale("ja")
	await process_frame
	_check(page.summary.visible and page.summary.get_node("Title").text == tr("Today"), "Group title")
	_check(page.bars.get_node("Footer/Start").caption == "select.enter_group", "Open group caption")
	page._open_pack()
	await process_frame
	TranslationServer.set_locale("ko")
	await process_frame
	_check(page.bars.get_node("Header/PackBack/Name").text == tr("Today"), "Open group's name")
	page.navigation.open_pack({"id": 0, "title": "Today"})
	_check(page.navigation.pack_name == "Today", "User collection name is metadata")
	page.queue_free()
	demo.queue_free()
	await process_frame
	print("i18n selection: %d errors" % _errors)
	quit(1 if _errors else 0)

func _check(ok: bool, label: String) -> void:
	if not ok:
		_errors += 1
		printerr(label)
