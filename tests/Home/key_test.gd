extends SceneTree
## Headless input stays inside this viewport. No global key injection or settings writes.
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(passed: bool, message: String) -> void:
	if not passed:
		printerr(message)
		errors += 1

func _key(code: Key, down: bool, echo := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.pressed = down
	event.echo = echo
	root.push_input(event, true)

func _run() -> void:
	root.size = Vector2i(1280, 720)
	var drawer = load("res://pages/settings/drawer.tscn").instantiate()
	drawer.hide()
	root.add_child(drawer)
	drawer.shortcuts = preload("res://app/shortcuts.gd").new()
	drawer.shortcuts.values["4K"][0] = KEY_Z
	var mouse := InputEventMouseButton.new()
	mouse.button_index = MOUSE_BUTTON_XBUTTON2
	var wheel := InputEventMouseButton.new()
	wheel.button_index = MOUSE_BUTTON_WHEEL_DOWN
	drawer.shortcuts.values["4K:1"] = [KEY_Q, drawer.shortcuts.input_code(mouse)]
	drawer.shortcuts.values["4K:2"] = [drawer.shortcuts.input_code(wheel)]
	drawer.shortcuts.values.center_alt[0] = KEY_V
	drawer.open(0.55, false, false, true, 0.68, 0.68, 0.55)
	await process_frame
	drawer.search.text = "磁轴"
	drawer.search.text_changed.emit("磁轴")
	await process_frame
	var entry := drawer.get_node("%TestKeys") as Button
	_check(entry.is_visible_in_tree() and not entry.get_global_rect().intersects(
		drawer.get_node("%EditKeys").get_global_rect()), "Search and adjacent buttons")
	entry.pressed.emit()
	await process_frame
	var panel = drawer.get_node("KeyTest")
	var row = panel.get_node("%Table/Lane")
	_check(row.get_node("Key").text == "Z", "Rebound lane")
	_key(KEY_D, true)
	_key(KEY_Z, true)
	_key(KEY_Z, true, true)
	_key(KEY_Z, false)
	_key(KEY_Z, true)
	_key(KEY_Z, false)
	await process_frame
	await process_frame
	_check(panel.get_node("%Count").text == "2" and row.get_node("Gap").text.ends_with("ms") and
		panel.get_node("%Held").text == "0 / 4", "Short taps, duplicate suppression and interval")
	_key(KEY_F, true)
	mouse.pressed = true
	root.push_input(mouse, true)
	_key(KEY_Q, true)
	_key(KEY_F, false)
	_key(KEY_Q, false)
	await process_frame
	await process_frame
	_check(panel.get_node("%Count").text == "3" and panel.get_node("%Held").text == "1 / 4", "Mouse holds a shared lane")
	mouse.pressed = false
	root.push_input(mouse, true)
	wheel.pressed = true
	root.push_input(wheel, true)
	await process_frame
	await process_frame
	_check(panel.get_node("%Count").text == "4" and panel.get_node("%Held").text == "0 / 4", "Wheel pulse releases immediately")
	panel.get_node("%Seven").button_pressed = true
	for key in drawer.shortcuts.lanes(7):
		_key(key, true)
	await process_frame
	await process_frame
	_check(panel.get_node("%Held").text == "7 / 7" and panel.get_node("%Peak").text == "7" and
		panel.get_node("%Count").text == "7", "7K chord including Space and reset on switch")
	_key(KEY_V, true)
	_key(KEY_SPACE, false)
	await process_frame
	await process_frame
	_check(panel.get_node("%Held").text == "7 / 7" and panel.get_node("%Count").text == "7", "Hold transfer")
	_key(KEY_V, false)
	_key(KEY_V, true)
	_key(KEY_V, false)
	await process_frame
	await process_frame
	_check(panel.get_node("%Held").text == "6 / 7" and panel.get_node("%Count").text == "8", "Alternate tap")
	_check(panel.get_node("Center/Card").get_global_rect().encloses(panel.get_node("%Done").get_global_rect()),
		"Complete 7K layout")
	panel.notification(Node.NOTIFICATION_WM_WINDOW_FOCUS_OUT)
	_key(KEY_J, false)
	_check(not panel.get_node("Probe").is_processing() and panel.get_node("%Held").text == "—", "Focus loss")
	panel.get_node("%Reset").pressed.emit()
	_check(panel.get_node("%Count").text == "0" and panel.get_node("Probe").is_processing(), "Fresh capture")
	panel.get_node("%Rapid").button_pressed = true
	var limit := panel.get_node("%Limit") as OptionButton
	_check(limit.visible and limit.get_selected_id() == 100 and panel.get_node("%Hint").text.contains("SPACE"),
		"RT default and physical keys")
	limit.select(2)
	limit.item_selected.emit(2)
	_check(panel.get_node("Probe").GapLimitMs == 200, "RT target selection")
	for i in range(4):
		_key(KEY_S, true)
		_key(KEY_S, true, true)
		_key(KEY_S, false)
	await process_frame
	await process_frame
	_check(panel.get_node("%Count").text == "3" and panel.get_node("%Peak").text == "1 / 7" and
		row.get_node("Gap").text.ends_with("/ 3") and row.get_node("Shortest").text == "probe.reached",
		"RT counts only release and re-press pairs, not echo")
	var history := panel.get_node("%History") as OptionButton
	history.select(1)
	history.item_selected.emit(1)
	_check(history.get_selected_id() == 100 and panel.get_node("%Count").text == "3", "Zoom keeps results")
	panel.get_node("%Steady").button_pressed = true
	for key in drawer.shortcuts.lanes(7):
		_key(key, true)
	_key(KEY_S, false)
	_key(KEY_S, true)
	await process_frame
	await process_frame
	_check(not limit.visible and row.get_node("Shortest").text == "1" and
		panel.get_node("%Hint").text.contains("S") and panel.get_node("%Held").text == "7 / 7",
		"Same-frame interruption during a chord")
	var more := panel.get_node("%More") as OptionButton
	var decks := more.get_item_index(panel.BMS_ID + 16)
	more.select(decks)
	more.item_selected.emit(decks)
	_check(panel._bindings == drawer.shortcuts.lanes(16), "BMS double-play bindings")
	var wide := more.get_item_index(20)
	more.select(wide)
	more.item_selected.emit(wide)
	for key in drawer.shortcuts.lanes(20, true):
		_key(key, true)
	await process_frame
	await process_frame
	_check(panel.get_node("%Held").text == "20 / 20" and not panel.get_node("%Seven").button_pressed,
		"All lanes of the widest binding profile")
	panel.get_node("%Four").button_pressed = true
	await process_frame
	_check(panel.get_node("%Held").text == "0 / 4" and more.selected == 0 and
		row.get_node("Key").text == "Z", "Switching back clears held lanes and restores 4K bindings")
	_check(not panel.get_node("%Depth").visible, "No device-specific tab without a device")
	panel.get_node("%Depth").button_pressed = true
	await process_frame
	await process_frame
	_check(not panel.get_node("Probe/Travel").is_processing() and
		panel.get_node("%Hint").theme_type_variation == &"Warning", "Unavailable monitor cannot supply readings")
	panel.get_node("%Free").button_pressed = true
	_check(panel.get_node("Probe").is_processing() and not panel.get_node("%Hardware").visible,
		"Return to digital input after device failure")
	_key(KEY_ESCAPE, true)
	_check(not drawer.editing_keys and entry.has_focus() and not panel.get_node("Probe").is_processing(), "Close")
	drawer.queue_free()
	await process_frame
	print("Rapid Trigger panel: %d errors" % errors)
	quit(1 if errors else 0)
