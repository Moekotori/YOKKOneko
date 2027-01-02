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
	search.text = "无边框"
	search.text_changed.emit(search.text)
	await process_frame
	_check(mode.is_visible_in_tree() and mode.get_item_index(Settings.BORDERLESS) >= 0, "Find borderless mode")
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
	var screen := root.current_screen
	var desktop := DisplayServer.screen_get_size(screen)
	mode.item_selected.emit(mode.get_item_index(Settings.BORDERLESS))
	await RenderingServer.frame_post_draw
	_check(root.borderless and root.mode == Window.MODE_FULLSCREEN and root.size == desktop
			and root.position == DisplayServer.screen_get_position(screen) and not root.always_on_top,
			"Borderless auto covers the current display without exclusive mode or topmost")
	_check(mode.get_selected_id() == Settings.BORDERLESS and sizes.get_selected_metadata() == Vector2i.ZERO
			and root.get_texture().get_image().get_size() == desktop, "Borderless uses native pixels")
	_check_panel_change(drawer.display)
	_f11()
	_check(mode.get_selected_id() == Window.MODE_FULLSCREEN and not root.borderless
			and sizes.get_selected_metadata() == Vector2i(960, 540), "F11 restores the fullscreen render target")
	_f11()
	_check(mode.get_selected_id() == Settings.BORDERLESS and root.size == desktop, "F11 restores borderless auto")
	_choose(sizes, Vector2i(960, 540))
	await RenderingServer.frame_post_draw
	_check(root.borderless and root.mode == Window.MODE_WINDOWED and root.size == Vector2i(960, 540)
			and root.get_texture().get_image().get_size() == root.size, "Smaller borderless window")
	_f11()
	_f11()
	_check(root.borderless and root.size == Vector2i(960, 540), "F11 restores borderless size")
	mode.item_selected.emit(mode.get_item_index(Window.MODE_WINDOWED))
	_check(not root.borderless and root.size == Vector2i(916, 514), "Keep the decorated size separate")
	mode.item_selected.emit(mode.get_item_index(Settings.BORDERLESS))
	drawer.get_node("%ResolutionRow/Restore").pressed.emit()
	_check(root.borderless and root.size == desktop, "Reset borderless to desktop size")
	mode.item_selected.emit(mode.get_item_index(Window.MODE_MAXIMIZED))
	_check(root.mode == Window.MODE_MAXIMIZED and not root.borderless, "Enter maximized mode")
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
	restored.select_mode(Settings.BORDERLESS)
	restored.free()
	root.borderless = false
	root.mode = Window.MODE_MAXIMIZED
	restored = Settings.new()
	root.add_child(restored)
	restored.restore()
	_check(restored.mode() == Settings.BORDERLESS and root.size == desktop, "Reload borderless mode")
	restored.select_resolution(Vector2i(960, 540))
	restored.toggle_fullscreen()
	restored.free()
	restored = Settings.new()
	root.add_child(restored)
	restored.restore()
	restored.toggle_fullscreen()
	_check(restored.mode() == Settings.BORDERLESS and root.size == Vector2i(960, 540), "Reload F11 return mode")
	if desktop == Vector2i(1920, 1080):
		_check_large_preferences(restored)
	print("Desktop display: %d errors" % _errors)
	quit(1 if _errors else 0)

func _check_large_preferences(display: Settings) -> void:
	var file := ConfigFile.new()
	var large := Vector2i(2560, 1440)
	file.set_value("display", "mode", Window.MODE_WINDOWED)
	file.set_value("display", "window_size", large)
	file.set_value("display", "borderless_size", large)
	file.set_value("display", "render_size", Vector2i(3840, 2160))
	file.save(Settings.PATH)
	display.restore()
	_check(root.size == display.automatic_size(), "Fit a large decorated window to 1080p")
	display.select_mode(Settings.BORDERLESS)
	_check(root.size == Vector2i(1920, 1080) and root.borderless, "Fit a large borderless window to 1080p")
	display.toggle_fullscreen()
	_check(display.resolution() == Vector2i.ZERO, "Use native rendering when 4K does not fit")
	file.load(Settings.PATH)
	_check(file.get_value("display", "window_size") == large and file.get_value("display", "borderless_size") == large
			and file.get_value("display", "render_size") == Vector2i(3840, 2160), "Keep all large-screen preferences")

func _check_panel_change(display: Settings) -> void:
	var watch := display._watch
	var native := Rect2i(root.position, root.size)
	var uhd := Rect2i(0, 0, 3840, 2160)
	var fhd := Rect2i(0, 0, 1920, 1080)
	_check(not watch.observe(Rect2i(), false), "Ignore disconnected output")
	_check(not watch.observe(uhd, true) and not watch.observe(fhd, true), "Skip intermediate sizes")
	_check(not watch.observe(fhd, false), "Do not activate the game in the background")
	_check(not watch.observe(fhd, true) and watch.observe(fhd, true), "Settle on 1080p")
	_check(not watch.observe(fhd, true), "Unchanged screen does not trigger a refit")
	_check(not watch.observe(uhd, true) and watch.observe(uhd, true), "Return to 4K")
	# Reproduce a native mode/size change while the monitor is unavailable.
	# No system display settings are modified by this test.
	watch.observe(Rect2i(), false)
	root.mode = Window.MODE_WINDOWED
	root.borderless = false
	root.size = Vector2i(800, 450)
	_check(display.is_stopped(), "Do not persist a transient native resize")
	_check(not watch.observe(native, true) and watch.observe(native, true), "Confirm the actual desktop")
	watch.settled.emit()
	_check(root.mode == Window.MODE_FULLSCREEN and root.borderless
			and Rect2i(root.position, root.size) == native, "Reapply borderless after native mode loss")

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
