extends SceneTree
## Exercise selection and persistence values without opening any device.

var _applied: Dictionary
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _run() -> void:
	if not OS.has_feature("windows"):
		quit()
		return
	root.size = Vector2i(1280, 720)
	var panel := preload("res://components/audio_output/output.tscn").instantiate()
	root.add_child(panel)
	panel.apply_requested.connect(func(value: Dictionary) -> void: _applied = value)
	var automatic := {"id": "", "mode": 0, "hz": 0, "frames": 0}
	var toggle: CheckButton = panel.get_node("%PlayExclusive")
	var gameplay: Control = panel.get_node("%Gameplay")
	panel.open(automatic, "", false)
	_check(panel.borderless and panel.exclusive and panel.device.disabled, "modal opens with device search pending")
	panel.show_devices([{"mode": 2, "id": "driver", "name": "Test"}], "")
	panel.get_node("%Apply").pressed.emit()
	_check(gameplay.visible and not toggle.button_pressed, "old settings must not opt in to exclusive audio")
	_check(panel.get_node("%ModeHint").text == "audio.shared_hint", "shared output hint")
	automatic.play_exclusive = false
	_check(_applied == automatic, "shared defaults must round trip both automatic fields")
	toggle.button_pressed = true
	panel.get_node("%Apply").pressed.emit()
	_check(_applied.play_exclusive and _applied.mode == 0 and _applied.hz == 0, "keep shared output for previews")
	panel.open(_applied, "48000 Hz", false)
	panel.show_devices([{"mode": 0, "id": "dac", "name": "DAC", "is_default": true}, {"mode": 1, "id": "dac", "name": "DAC"},
		{"mode": 2, "id": "driver", "name": "ASIO"}], "")
	_check(toggle.button_pressed, "remember opt-in")
	_check(panel.device.text.contains("DAC") and panel.device.get_selected_metadata() == "", "show the system endpoint without pinning it")
	await process_frame
	await process_frame
	var buffer_rect: Rect2 = panel.frames.get_global_rect()
	_click(buffer_rect.get_center())
	await process_frame
	var menu: PopupMenu = panel.frames.get_popup()
	_check(menu.visible and not buffer_rect.intersects(Rect2(menu.position, menu.size)),
			"open the buffer list away from the release point")
	_escape()
	await process_frame
	_check(panel.visible and not menu.visible and panel.frames.selected == 0, "escape backs out of the list first")
	panel.device.select(1)
	panel.device.item_selected.emit(1)
	for mode in [1, 2, 0]:
		var tab: Button = panel.backend.get_node("Tabs").get_child(mode)
		_click(tab.get_global_rect().get_center())
		panel.get_node("%Apply").pressed.emit()
		_check(_applied.mode == mode and _applied.hz == (48000 if mode == 2 else 0), "backend rate")
		_check(_applied.id == ("driver" if mode == 2 else "dac"), "a mode change must not replace the selected DAC")
		_check((panel.rate.get_item_index(0) >= 0) == (mode != 2), "both WASAPI modes offer matching")
		_check(gameplay.visible == (mode == 0) and _applied.play_exclusive == (mode == 0), "manual backend")
		_check(panel.get_node("%ModeHint").text == panel.HINTS[mode], "hint must follow the selected backend")
		_check(panel.get_node("%Status").text == "48000 Hz", "keep the live output separate from the draft")
	panel.frames.select(1)
	panel.frames.item_selected.emit(1)
	panel.get_node("%Apply").pressed.emit()
	_check(not gameplay.visible and not _applied.play_exclusive, "manual buffer cannot trigger a trial")
	var manual := {"id": "test", "mode": 0, "hz": 96000, "frames": 256, "play_exclusive": false}
	panel.open(manual, "")
	panel.show_devices([{"mode": 0, "id": "test", "name": "Test"}], "")
	panel.get_node("%Apply").pressed.emit()
	_check(_applied == manual, "saved explicit format or device overwritten")
	panel.backend.select(1)
	panel.backend.item_selected.emit(1)
	_check(panel.device.selected == -1 and panel.get_node("%Apply").disabled, "do not seize the default device if the DAC is gone")
	_check(panel.get_node("%Warning").visible, "explain why the disconnected device needs reselecting")
	panel.device.select(0)
	panel.device.item_selected.emit(0)
	_check(not panel.get_node("%Apply").disabled, "explicitly reselecting the default must work")
	_check(not panel.get_node("%Warning").visible, "clear disconnected warning after reselecting")
	panel.backend.select(2)
	panel.backend.item_selected.emit(2)
	_check(panel.device.disabled and panel.get_node("%Apply").disabled, "missing ASIO driver")
	_escape()
	_check(not panel.visible, "escape closes the output sheet")
	panel.open(automatic, "", false)
	_click(Vector2(980, 240))
	_check(not panel.visible, "outside click closes the output sheet")
	panel.free()
	print("Shared and explicit audio settings, ", _errors, " errors")
	quit(int(_errors != 0))

func _escape() -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = KEY_ESCAPE
		event.pressed = down
		root.push_input(event, true)

func _click(point: Vector2) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		root.push_input(event, true)
