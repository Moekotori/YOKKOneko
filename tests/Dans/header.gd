extends SceneTree
## Exercise the header without opening a library or audio device.

const Header := preload("res://pages/dan/header.tscn")
const Motion := preload("res://components/motion/preference.gd")
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var header := Header.instantiate()
	root.add_child(header)
	var title: Control = header.get_node("Brand")
	var downloads: Control = header.get_node("Downloads")
	var keys: Control = header.get_node("Keys")
	var series: OptionButton = header.get_node("Series")
	var long_name := "Very long course series ".repeat(4)
	header.enable(PackedStringArray([long_name]))
	header.set_downloads(143, false)
	for locale in ["en", "ko", "ja", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		await process_frame
		_check(title.get_rect().end.x <= keys.position.x and keys.get_rect().end.x <= downloads.position.x,
			"Title, tabs and downloads fit in " + locale)
		_check(downloads.caption == tr("download.get") + "   143", "Localized download count in " + locale)
		_check(series.get_item_text(0) == "dan.series", "Missing series label in " + locale)
		series.select(1)
		_check(series.get_item_text(1).ends_with("…") and header.selected_series() == long_name,
			"Keep the full series name for filtering")
		series.select(0)
	Motion.apply(header, false)
	for tab in keys.get_children():
		for down in [true, false]:
			var event := InputEventMouseButton.new()
			event.button_index = MOUSE_BUTTON_LEFT
			event.position = tab.get_global_rect().get_center()
			event.pressed = down
			root.push_input(event, true)
		_check(tab.button_pressed and header.keys == [0, 4, 7, -1][tab.get_index()], "Select " + tab.name)
		_check(header._mark.bounds == Vector2(tab.position.x, tab.size.x), "Instant mark on " + tab.name)
	header.reset(false)
	_check(header.keys == 0 and keys.get_child(0).button_pressed, "Reset the active mode")
	_check(not header.get_node("Skins").visible and not downloads.visible, "Hide unavailable actions")
	print("Dan header checks: ", _errors, " errors")
	quit(int(_errors != 0))
