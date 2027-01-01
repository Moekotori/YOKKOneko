extends SceneTree
## Run in an isolated desktop profile with a real window and dummy audio.
const Settings := preload("res://app/display_settings.gd")
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not OS.get_user_data_dir().begins_with(profile + "/") or DisplayServer.get_name() == "headless":
		push_error("Run with a real window and isolated APPDATA")
		quit(1)
		return
	var config := ConfigFile.new()
	config.set_value("display", "mode", Window.MODE_WINDOWED)
	config.set_value("display", "window_size", Vector2i(99999, 99999))
	config.set_value("display", "render_size", "invalid")
	config.save(Settings.PATH)
	var home := load("res://pages/home/home.tscn").instantiate() as Control
	root.add_child(home)
	var drawer: Control = home.settings
	drawer.reparent(root, false)
	drawer.display.restore()
	_check(root.mode == Window.MODE_WINDOWED and not root.borderless, "Restore a decorated window")
	_check(root.size == drawer.display.automatic_size(), "Replace out-of-bounds sizes")
	drawer.open(0.55, false, false, true, 0.68, 0.68, 0.55)
	await process_frame
	var mode := drawer.get_node("%WindowMode") as OptionButton
	var sizes := drawer.get_node("%ResolutionChoice") as OptionButton
	var search := drawer.get_node("%Search") as LineEdit
	search.text = "分辨率 resolution"
	search.text_changed.emit(search.text)
	await process_frame
	_check(sizes.is_visible_in_tree() and search.find_next_valid_focus() == sizes, "Search for resolution")
	drawer.list.show_all()
	await process_frame
	_choose(sizes, Vector2i(960, 540))
	_check(root.size == Vector2i(960, 540), "Preset changes the window's client area")
	root.size = Vector2i(916, 514)
	await process_frame
	_check(sizes.get_selected_metadata() == root.size, "Show custom size after native resize")
	_f11()
	_check(root.mode == Window.MODE_FULLSCREEN and mode.get_selected_id() == root.mode, "F11 in settings")
	_choose(sizes, Vector2i(960, 540))
	await RenderingServer.frame_post_draw
	_check(root.get_texture().get_image().get_size() == Vector2i(960, 540), "Actual fullscreen render target")
	_check(drawer.size == Vector2(1920, 1080), "Keep the logical canvas for input and layout")
	_f11()
	_check(root.mode == Window.MODE_WINDOWED and root.size == Vector2i(916, 514), "F11 restores window")
	mode.item_selected.emit(mode.get_item_index(Window.MODE_MAXIMIZED))
	_check(root.mode == Window.MODE_MAXIMIZED, "Enter maximized mode")
	root.mode = Window.MODE_WINDOWED
	await RenderingServer.frame_post_draw
	_check(mode.get_selected_id() == Window.MODE_WINDOWED and root.get_texture().get_image().get_size() == root.size,
			"Native restore returns to window resolution")
	mode.item_selected.emit(mode.get_item_index(Window.MODE_FULLSCREEN))
	drawer.get_node("%ResolutionRow/Restore").pressed.emit()
	await RenderingServer.frame_post_draw
	_check(root.get_texture().get_image().get_size() == root.size, "Automatic resolution is native")
	mode.item_selected.emit(mode.get_item_index(Window.MODE_WINDOWED))
	_choose(sizes, Vector2i(960, 540))
	drawer.close()
	drawer.free()
	home.free()
	root.mode = Window.MODE_MAXIMIZED
	var restored := Settings.new()
	root.add_child(restored)
	restored.restore()
	_check(root.mode == Window.MODE_WINDOWED and root.size == Vector2i(960, 540), "Reload persisted window")
	print("Desktop display: %d errors" % _errors)
	quit(1 if _errors else 0)

func _choose(menu: OptionButton, pixels: Vector2i) -> void:
	for i in menu.item_count:
		if menu.get_item_metadata(i) == pixels:
			menu.item_selected.emit(i)
			return
	_check(false, "Missing resolution: " + str(pixels))

func _f11() -> void:
	var event := InputEventKey.new()
	event.keycode = KEY_F11
	for down in [true, false]:
		event.pressed = down
		root.push_input(event, true)

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)
