extends SceneTree
## Exercise the drawer on top of the real menu. No audio playback or changes to the profile.
var _errors := 0
var _library_opened := false
var _editor_requests := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	root.size = Vector2i(1280, 720)
	var home := load("res://pages/home/home.tscn").instantiate() as Control
	home.library_requested.connect(func(): _library_opened = true)
	root.add_child(home)
	var panel := home.get_node("Settings/Drawer") as Panel
	var grip := panel.get_node("Grip") as Control
	var settings := home.get_node("Settings") as Control
	var opener := home.get_node("Tools/Settings") as Button
	var library := home.get_node("Tools/Library") as Button
	var menu := home.get_node("Menu") as Control
	var stage := home.get_node("Backdrop") as Control
	await create_timer(0.58).timeout
	var stage_pose := stage.get_global_transform()
	var menu_pose := menu.get_global_transform()
	opener.grab_focus()
	_click(opener)
	await create_timer(0.40).timeout
	_expect(settings.visible and is_zero_approx(panel.position.x), "Gear opens the left drawer")
	_expect(stage.get_global_transform() == stage_pose and menu.get_global_transform() == menu_pose,
			"The home page stays in place")
	for path in ["Menu", "Player", "Tools/Library", "Tools/Settings"]:
		var item := home.get_node(path) as Control
		_expect(item.is_visible_in_tree() and is_equal_approx(item.modulate.a, 1.0), "Still visible: " + path)

	var at := grip.get_global_rect().get_center()
	_button(at, true)
	_move(at - Vector2(72, 0))
	_expect(absf(panel.position.x + 72) < 1.0 and settings.self_modulate.a < 1.0, "The lip follows the pointer")
	_button(at - Vector2(72, 0), false)
	await create_timer(0.22).timeout
	_expect(settings.visible and is_zero_approx(panel.position.x), "A short pull springs back")
	_button(at, true)
	_move(at - Vector2(90, 0))
	_move(at - Vector2(220, 0))
	_expect(absf(panel.position.x + 220) < 1.0, "Successive motions use the original pointer position")
	_button(at - Vector2(220, 0), false)
	await create_timer(0.27).timeout
	_expect(not settings.visible and opener.has_focus(), "A long pull closes and returns focus")

	_click(opener)
	await create_timer(0.40).timeout
	_click(library)
	await create_timer(0.25).timeout
	_expect(not settings.visible and not _library_opened, "The scrim closes without activating the library")
	_click(opener)
	await create_timer(0.40).timeout
	_click(grip)
	await create_timer(0.25).timeout
	_expect(not settings.visible, "Clicking the grip closes the drawer")
	_click(opener)
	await create_timer(0.40).timeout
	_touch(at, true)
	var drag := InputEventScreenDrag.new()
	drag.position = at - Vector2(160, 0)
	root.push_input(drag, true)
	_expect(absf(panel.position.x + 160.0) < 1.0, "The touch drag follows the same edge")
	_touch(drag.position, false, true)
	await create_timer(0.2).timeout
	_expect(settings.visible and is_zero_approx(panel.position.x), "A canceled drag never dismisses the drawer")
	_touch(library.get_global_rect().get_center(), true)
	_touch(library.get_global_rect().get_center(), false)
	await create_timer(0.25).timeout
	_expect(not settings.visible and not _library_opened, "Touching the scrim closes only the drawer")
	for row: Button in menu.entries:
		_expect(not row.has_node("Hotkey"), "Menu entry without a shortcut badge: " + row.name)
	home.editor_requested.connect(func(_song: Dictionary): _editor_requests += 1)
	_key(KEY_DOWN)
	_key(KEY_ENTER)
	_expect(_editor_requests == 1, "Arrow keys and Enter still activate the selected entry")
	_key(settings.shortcuts.values["editor"][0])
	_expect(_editor_requests == 2, "Direct menu shortcuts still work after closing the drawer")
	menu.motion = false
	var cursor := menu.get_node("Cursor") as Control
	_expect(cursor.position == menu.selected_entry.position, "Turning motion off settles the current entry")
	home.queue_free()
	await process_frame
	print("Settings overlay: %d errors" % _errors)
	quit(1 if _errors else 0)

func _key(code: Key) -> void:
	for down in [true, false]:
		var key := InputEventKey.new()
		key.pressed = down
		key.keycode = code
		key.physical_keycode = code
		root.push_input(key, true)

func _click(control: Control) -> void:
	var at := control.get_global_rect().get_center()
	_button(at, true)
	_button(at, false)

func _button(at: Vector2, down: bool) -> void:
	var event := InputEventMouseButton.new()
	event.position = at
	event.pressed = down
	event.button_index = MOUSE_BUTTON_LEFT
	root.push_input(event, true)

func _touch(at: Vector2, down: bool, canceled := false) -> void:
	var event := InputEventScreenTouch.new()
	event.position = at
	event.pressed = down
	event.canceled = canceled
	root.push_input(event, true)

func _move(at: Vector2) -> void:
	var event := InputEventMouseMotion.new()
	event.position = at
	event.button_mask = MOUSE_BUTTON_MASK_LEFT
	root.push_input(event, true)

func _expect(ok: bool, description: String) -> void:
	if not ok:
		_errors += 1
		printerr(description)
