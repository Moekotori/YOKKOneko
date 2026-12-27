extends SceneTree
## Small deterministic checks. No audio device, preference writes or library scan.
var _drawer: Control
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _open(motion := true) -> void:
	_drawer.open(0.55, false, motion, true, 0.68, 0.68, 0.55)

func _run() -> void:
	root.size = Vector2i(1280, 720)
	_drawer = load("res://pages/settings/drawer.tscn").instantiate()
	_drawer.hide()
	root.add_child(_drawer)
	await process_frame
	var panel := _drawer.get_node("Drawer") as Panel
	var entrance := panel.get_node("Entrance") as AnimationPlayer
	var header := _drawer.get_node("%Header") as Control
	var heading := header.get_node("Heading") as HBoxContainer
	var gear := heading.get_node("Gear") as TextureRect
	var first_group := _drawer.get_node("%Sections/Audio") as PanelContainer
	var rest := heading.position.x
	for interruption in [0.0, 0.06, 0.16, 0.28, 0.32, 0.41, 0.49]:
		_open()
		entrance.advance(interruption)
		var before := panel.position.x
		var rotation := gear.rotation
		var header_opacity := header.modulate.a
		_drawer.close()
		_expect(absf(before - panel.position.x) < 1, "Close keeps current pose")
		_expect(is_equal_approx(rotation, gear.rotation), "Gear reverses without jumping")
		_expect(is_equal_approx(header.modulate.a, header_opacity), "Search and close reverse together")
		if entrance.is_playing():
			entrance.advance(0.05)
			_expect(panel.position.x <= before, "Close moves toward the left")
			entrance.advance(0.30)
		_expect(not _drawer.visible and is_zero_approx(_drawer.self_modulate.a), "Dismissed")
	_open()
	entrance.advance(0.14)
	_expect(heading.position.x < rest and header.modulate.a > first_group.modulate.a, "Heading leads the controls")
	_expect(not is_zero_approx(gear.rotation), "Gear turns with the heading")
	_expect(panel.position.x < 0 and panel.get_rect().end.x > 0, "The drawer slides in from the left")
	_expect(_drawer.self_modulate.a > 0 and _drawer.self_modulate.a < 1, "The shade follows the drawer")
	entrance.advance(0.4)
	_expect(is_zero_approx(panel.position.x) and is_equal_approx(heading.position.x, rest) and is_zero_approx(gear.rotation), "No offset after reopening")
	_expect(is_equal_approx(header.modulate.a, 1.0), "Search and close are visible after reopening")
	_expect(panel.size.x <= _drawer.size.x * 0.35 and is_equal_approx(_drawer.self_modulate.a, 1.0),
			"The drawer leaves the home screen visible behind the scrim")
	_expect(is_zero_approx(panel.position.y) and is_equal_approx(panel.size.y, _drawer.size.y),
			"The drawer covers both vertical edges")
	var list := _drawer.get_node("%Scroll") as ScrollContainer
	_expect(not panel.has_node("Footer") and is_equal_approx(panel.get_global_rect().end.y, list.get_global_rect().end.y),
			"The settings list uses the space at the foot of the drawer")
	# Advancing AnimationPlayer by hand does not lay out the scroll container.
	await process_frame
	_drawer.get_node("%Scroll").scroll_vertical = 140
	await process_frame
	_expect(is_equal_approx(header.modulate.a, 1.0), "Pinned search keeps the title readable")
	var search := _drawer.get_node("%Search") as LineEdit
	var folded := header.position.y
	_expect(folded < 0 and search.global_position.y > 0, "Pinned search retains its top inset")
	_drawer.list.set_safe_margins(32, 14)
	_drawer.list.set_safe_margins(32, 14)
	_expect(is_equal_approx(header.position.y, folded + 32) and is_equal_approx(list.get_rect().end.y, panel.size.y - 14),
			"Safe margins affect content only and never accumulate")
	_drawer.list.set_safe_margins(0, 0)
	search.text = "music"
	search.text_changed.emit(search.text)
	_expect(header.position.y == folded, "Filter keeps the first header pose")
	for frame in 4:
		await process_frame
	_expect(header.position.y > folded and header.position.y < 0, "Filter unfolds the header")
	search.text = "music vol"
	search.text_changed.emit(search.text)
	_expect(is_equal_approx(_drawer.get_node("%Volume").modulate.a, 1.0), "A surviving result stays bright")
	for frame in 15:
		await process_frame
	_expect(is_zero_approx(header.position.y) and is_equal_approx(header.modulate.a, 1.0), "Heading and search unfold together")
	_drawer.list.show_all()
	await create_timer(0.36).timeout
	_expect(_drawer.list.scroll_vertical == 140 and search.has_focus(), "Restore the exact pre-search scroll")
	_expect(header.position.y == folded and is_equal_approx(header.modulate.a, 1.0), "Header follows the restored list")
	var preview := _drawer.get_node("%Bindings") as VBoxContainer
	preview.get_child(2).get_child(5).pressed.emit()
	for frame in 5:
		await process_frame
	var editor := _drawer.get_node("Shortcuts") as Control
	_expect(editor.modulate.a > 0 and editor.modulate.a < 1, "Shortcut editor fades in")
	_expect(editor.get_node("%Decks").visible and editor._target == "9K" and editor._index == 4,
			"Selecting a key opens the matching slot")
	var editor_opacity := editor.modulate.a
	var escape := InputEventKey.new()
	escape.keycode = KEY_ESCAPE
	escape.pressed = true
	root.push_input(escape, true)
	_expect(editor._target.is_empty() and editor.visible, "First Esc leaves capture")
	root.push_input(escape, true)
	_expect(is_equal_approx(editor.modulate.a, editor_opacity), "Shortcut editor reverses in place")
	for frame in 12:
		await process_frame
	_expect(not _drawer.editing_keys and panel.visible and is_equal_approx(panel.modulate.a, 1.0),
			"Shortcut cancellation restores the drawer")
	_drawer.list.navigate(3)
	await create_timer(0.34).timeout
	var retry := _drawer.get_node("%KeyRow/Actions").get_child(3).get_child(1) as Button
	for down in [true, false]:
		var press := InputEventMouseButton.new()
		press.position = retry.get_global_rect().get_center()
		press.button_index = MOUSE_BUTTON_LEFT
		press.pressed = down
		root.push_input(press, true)
	_expect(_drawer.editing_keys and _drawer._editor._target == "retry" and not _drawer._editor.get_node("%Decks").visible,
			"Action preview starts the matching capture in the regular keyboard panel")
	if _drawer.editing_keys:
		root.push_input(escape, true)
		root.push_input(escape, true)
		for frame in 12:
			await process_frame
	_drawer.get_node("%Close").pressed.emit()
	entrance.advance(0.3)
	_expect(not _drawer.visible, "Header close button dismisses the drawer")
	_open()
	entrance.advance(0.12)
	var indicator := _drawer.get_node("%Indicator") as Panel
	var display := _drawer.get_node("%Tabs/Display") as Button
	var keyboard := _drawer.get_node("%Tabs/Keyboard") as Button
	var start := indicator.position.x
	_drawer.list.navigate(3)
	for frame in 4:
		await process_frame
	_expect(indicator.position.x > start and indicator.position.x < keyboard.position.x, "Tab mark glides between headings")
	_drawer.list.navigate(1)
	_drawer.get_node("%Motion").button_pressed = false
	_expect(is_equal_approx(indicator.get_global_rect().get_center().x, display.get_global_rect().get_center().x)
			and indicator.global_position.y >= display.get_global_rect().end.y and indicator.size.x <= display.size.x,
			"Last selection settles immediately with motion off")
	_expect(not entrance.is_playing() and is_zero_approx(panel.position.x), "Motion off settles entry")
	_drawer.close()
	_expect(not _drawer.visible, "Motion off closes immediately")
	_open(false)
	_expect(not entrance.is_playing() and is_equal_approx(header.modulate.a, 1.0), "Motion off stays idle")
	_expect(is_zero_approx(panel.position.x) and is_equal_approx(_drawer.self_modulate.a, 1), "Instant open")
	await process_frame
	var cursor := _drawer.get_node("%RowCursor") as Node2D
	var mute := _drawer.get_node("%Mute") as CheckButton
	mute.grab_focus()
	_expect(is_equal_approx(cursor.modulate.a, 1.0) and absf(cursor.global_position.y - mute.global_position.y) < 8.0,
			"Motion off places the row highlight immediately")
	search.grab_focus()
	_expect(is_zero_approx(cursor.modulate.a), "Highlight leaves with keyboard focus")
	_drawer.queue_free()
	await process_frame
	print("Settings motion: %d errors" % _errors)
	quit(1 if _errors else 0)

func _expect(ok: bool, label: String) -> void:
	if not ok:
		_errors += 1
		printerr(label)
