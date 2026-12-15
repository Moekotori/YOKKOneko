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
		_check(drawer.get_node("Drawer/Banner/English").visible == chinese, "Banner")
		_check(home.get_node("Menu/Play/Caption/Title").visible == chinese, "Menu")
		_check(drawer.get_node("%Hint").text == tr("settings.track") % 128, "Track BPM")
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
