extends SceneTree
## Exercise live controls without saving anything to the player's profile.

const CAPTIONS := {
	"zh_CN": ["简体中文", "设置", "搜索设置", "开始游戏"],
	"en": ["English", "Settings", "Search settings", "Play"],
	"ko": ["한국어", "설정", "설정 검색", "플레이"],
	"ja": ["日本語", "設定", "設定を検索", "プレイ"],
}
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var language := root.get_node("Language")
	_check(language.resolve("system", "zh_HK") == "zh_CN", "Chinese locale")
	_check(language.resolve("system", "zh-Hant-TW") == "zh_CN", "Chinese script and region")
	_check(language.resolve("system", "ko_KR") == "ko", "Korean locale")
	_check(language.resolve("system", "ja-JP") == "ja", "Japanese locale")
	_check(language.resolve("system", "fr_FR") == "en", "Fallback locale")
	_check(language.resolve("en", "zh_CN") == "en", "Explicit preference")
	_check(language.resolve("invalid", "zh_CN") == "zh_CN", "Unknown preference")
	_check(language.choose("invalid") == ERR_INVALID_PARAMETER, "Invalid choice")

	var home := load("res://pages/home/home.tscn").instantiate() as Control
	var drawer := home.get_node("Settings")
	drawer.preview = true
	var output = load("res://components/audio_output/output.tscn").instantiate()
	root.add_child(home)
	root.add_child(output)
	home.get_node("Tools/Settings").pressed.emit()
	var choice := drawer.get_node("%LanguageChoice") as OptionButton
	_check(choice.item_count == CAPTIONS.size() + 1, "All options including system")
	var search := drawer.get_node("%Search") as LineEdit
	var buffers := output.get_node("%Frames") as OptionButton
	output.open({"mode": 0, "id": "", "hz": 0, "frames": 64}, "", false, true)
	output.show_devices([{"mode": 0, "id": "test", "name": "DAC", "is_default": true}], "")
	for code in ["zh_CN", "en", "ko", "ja", "zh_CN"]:
		var expected: Array = CAPTIONS[code]
		var index: int = language.OPTIONS.keys().find(code)
		_check(index > 0 and choice.get_item_text(index) == expected[0], "Language name " + code)
		choice.select(index)
		choice.item_selected.emit(index)
		await process_frame
		_check(TranslationServer.get_locale() == code and tr("settings.title") == expected[1], "Translation " + code)
		var title := drawer.get_node("%Title") as Label
		_check(title.is_visible_in_tree() and title.tr(title.text) == tr("settings.title"), "Drawer title")
		_check(title.get_global_rect().end.y < search.global_position.y, "The localized title fits above search")
		var tabs := drawer.get_node("%Tabs") as HBoxContainer
		var edited := drawer.get_node("%Edited") as Button
		_check(tabs.get_global_rect().end.x < edited.global_position.x,
				"Category labels fit beside the changes filter")
		_check(edited.get_minimum_size().x <= drawer.get_node("%ChangedMark").position.x,
				"Changes filter fits beside the count in " + code)
		var frames := drawer.get_node("%FrameMode") as OptionButton
		var font := frames.get_theme_font("font")
		var px := frames.get_theme_font_size("font_size")
		var padding := frames.get_theme_stylebox("normal").get_minimum_size().x + frames.get_theme_icon("arrow").get_width()
		for i in frames.item_count:
			var item := tr(frames.get_item_text(i))
			_check(font.get_string_size(item, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x + padding <= -frames.offset_left,
					"Frame limit fits in %s: %s" % [code, item])
		_check(search.tr(search.placeholder_text) == expected[2], "Search hint " + code)
		var caption := home.get_node("Menu/Play/Caption/Title") as Label
		_check(caption.visible == (code != "en") and caption.tr(caption.text) == expected[3], "Menu " + code)
		_check(home.get_node("Player/Pick/Tempo").text == "128 BPM", "Home player tempo")
		_check(drawer.get_node("%Level").tooltip_text == tr("settings.percent_hint") % [0, 100], "Volume limits")
		_check(drawer.get_node("%ScaleLevel").tooltip_text == tr("settings.percent_hint") % [40, 100], "Scale limits")
		var play := home.get_node("Menu/Play/Caption") as HBoxContainer
		var line := home.get_node("Menu/Cursor/End") as ColorRect
		var width := play.get_combined_minimum_size().x * play.get_global_transform().get_scale().x
		var gap := line.get_global_rect().end.x - play.global_position.x - width
		_check(gap >= 0 and gap < 12, "The underline follows the localized title")
		_check(buffers.selected == 2 and buffers.get_item_text(2) == tr("audio.frames") % 64, "Buffer")
		_check(output.device.text == tr("audio.default") + "  ·  DAC", "Localized default with the original device name")
		for query in ["音量", "볼륨"]:
			search.text = query
			search.text_changed.emit(query)
			_check(drawer.get_node("%Gain").is_visible_in_tree(), "Volume search " + query)
		for query in ["language", "语言", "言語", "언어", "English", "한국어", "日本語", "简体中文", "日语", "韩语"]:
			search.text = query
			search.text_changed.emit(query)
			_check(drawer.get_node("%LanguageChoice").is_visible_in_tree(), "Search " + query)
			_check(not drawer.get_node("%Gain").is_visible_in_tree(), "Filter " + query)
		search.clear()
		search.text_changed.emit("")
	drawer.get_node("%LanguageRow/Restore").pressed.emit()
	await process_frame
	_check(choice.selected == 0 and TranslationServer.get_locale() == language.resolve("system", OS.get_locale()),
			"Reset returns to the system locale")
	home.queue_free()
	output.queue_free()
	await process_frame
	print("i18n switch: %d errors" % _errors)
	quit(1 if _errors else 0)

func _check(ok: bool, description: String) -> void:
	if not ok:
		_errors += 1
		printerr(description)
