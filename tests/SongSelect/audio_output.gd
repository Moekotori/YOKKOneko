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
	var panel := preload("res://components/audio_output/output.tscn").instantiate()
	root.add_child(panel)
	panel.apply_requested.connect(func(value: Dictionary) -> void: _applied = value)
	var automatic := {"id": "", "mode": 0, "hz": 0, "frames": 0}
	var toggle: CheckButton = panel.get_node("%PlayExclusive")
	var gameplay: Control = panel.get_node("%Gameplay")
	panel.open(automatic, "")
	panel.show_devices([{"mode": 2, "id": "driver", "name": "Test"}], "")
	panel.get_node("%Apply").pressed.emit()
	_check(gameplay.visible and not toggle.button_pressed, "old settings must not opt in to exclusive audio")
	_check(panel.get_node("%Status").text == "audio.shared_hint", "shared output hint")
	automatic.play_exclusive = false
	_check(_applied == automatic, "shared defaults must round trip both automatic fields")
	toggle.button_pressed = true
	panel.get_node("%Apply").pressed.emit()
	_check(_applied.play_exclusive and _applied.mode == 0 and _applied.hz == 0, "keep shared output for previews")
	panel.open(_applied, "")
	panel.show_devices([{"mode": 0, "id": "dac", "name": "DAC"}, {"mode": 1, "id": "dac", "name": "DAC"},
		{"mode": 2, "id": "driver", "name": "ASIO"}], "")
	_check(toggle.button_pressed, "remember opt-in")
	panel.device.select(1)
	panel.device.item_selected.emit(1)
	for mode in [1, 2, 0]:
		panel.backend.select(mode)
		panel.backend.item_selected.emit(mode)
		panel.get_node("%Apply").pressed.emit()
		_check(_applied.mode == mode and _applied.hz == (48000 if mode == 2 else 0), "backend rate")
		_check(_applied.id == ("driver" if mode == 2 else "dac"), "a mode change must not replace the selected DAC")
		_check((panel.rate.get_item_index(0) >= 0) == (mode != 2), "both WASAPI modes offer matching")
		_check(gameplay.visible == (mode == 0) and _applied.play_exclusive == (mode == 0), "manual backend")
		_check(panel.get_node("%Status").text == panel.HINTS[mode], "hint must follow the selected backend")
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
	panel.device.select(0)
	panel.device.item_selected.emit(0)
	_check(not panel.get_node("%Apply").disabled, "explicitly reselecting the default must work")
	panel.hide()
	panel.free()
	print("Shared and explicit audio settings, ", _errors, " errors")
	quit(int(_errors != 0))
