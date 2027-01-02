extends SceneTree
## Run with a fresh APPDATA and NEKO_ISOLATED_ROUND=1. No library or audio required.
const Pacing := preload("res://app/frame_pacing.gd")
const Tuning := preload("res://app/play_tuning.gd")
const Mode := Pacing.Mode
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _press(code: Key, ctrl := true, repeat := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.ctrl_pressed = ctrl
	event.echo = repeat
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _run() -> void:
	if OS.get_environment("NEKO_ISOLATED_ROUND") != "1" or OS.has_feature("mobile"):
		printerr("Use temporary APPDATA and NEKO_ISOLATED_ROUND=1 on desktop")
		quit(1)
		return
	var tuning := Tuning.new()
	tuning.write({"frame_mode": Mode.EIGHT, "custom_fps": 1600, "fps_counter": 0}, "")
	var pacing := Pacing.new()
	root.add_child(pacing)
	pacing.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	var menu := Engine.max_fps
	var drawer := load("res://pages/settings/drawer.tscn").instantiate() as Control
	drawer.hide()
	drawer.tuning = tuning
	root.add_child(drawer)
	var controls := preload("res://app/frame_controls.tscn").instantiate()
	root.add_child(controls)
	controls.bind(tuning, pacing, drawer)
	var meter: Label = controls.get_node("Meter")
	_check(not meter.is_processing() and not meter.visible, "disabled counter has no per-frame work")
	controls.round_activity(true, 7)
	_press(KEY_F7, false)
	_press(KEY_F7, true, true)
	_check(tuning.value("frame_mode") == Mode.EIGHT, "plain F7 and key repeat leave limiter unchanged")
	_press(KEY_F7)
	_press(KEY_F11)
	_check(tuning.value("frame_mode") == Mode.UNLIMITED and meter.is_processing(), "live shortcuts")
	_check(Tuning.new().value("frame_mode") == Mode.EIGHT, "no disk write while playing")
	if DisplayServer.get_name() != "headless":
		_check(Engine.max_fps == 0 and DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_DISABLED,
			"live unlimited mode")
		var deadline := Time.get_ticks_msec() + 800
		while not meter.visible and Time.get_ticks_msec() < deadline:
			await process_frame
		_check(meter.visible and meter.text.contains("FPS") and meter.text.contains("ms"), "compact readout")
	meter._present(2200, 23000)
	_check(meter.text.contains("MAX 23.0 ms"), "one long frame stays visible")
	_check(meter.get_line_count() == 1 and meter.mouse_filter == Control.MOUSE_FILTER_IGNORE,
		"long frame readout stays on one line and passes clicks through")
	var corner := meter.position
	var list := Control.new()
	root.add_child(list)
	list.size = meter.get_viewport_rect().size - Vector2(0, 107)
	controls.align_below(list)
	_check(meter.position.y == list.size.y and meter.size.y <= 17, "readout fits above the launch button")
	list.hide()
	_check(meter.position == corner, "return to corner outside selection")
	list.show()
	list.size.y -= 20
	_check(meter.position.y == list.size.y, "follow the resized list")
	list.free()
	_check(meter.position == corner, "release the selection anchor")
	_press(KEY_F7)
	_check(tuning.value("frame_mode") == Mode.CUSTOM and tuning.value("custom_fps") == 1600,
		"custom follows unlimited without changing its stored number")
	drawer.shortcuts.values["7K"][0] = KEY_F11
	_press(KEY_F11)
	_check(meter.is_processing(), "reserved lane key wins over the display shortcut")
	controls.round_activity(false, 0)
	var saved := Tuning.new()
	_check(Engine.max_fps == menu and saved.value("frame_mode") == Mode.CUSTOM and saved.value("fps_counter") == 1,
		"menu pacing restored and preferences persisted")
	drawer.open(0.55, false, false, true, 0.68, 0.68, 0.55)
	await process_frame
	var window_mode := root.mode
	_press(KEY_F11)
	_press(KEY_F7)
	await process_frame
	var notice: Control = controls.get_node("Notice")
	_check(notice.is_visible_in_tree() and notice.get_viewport_rect().encloses(notice.get_global_rect()),
		"mode notice stays on screen when the caption changes")
	_check(root.mode == window_mode and not meter.is_processing() and not meter.visible, "Ctrl+F11 leaves fullscreen alone")
	_check(drawer.get_node("%FrameMode").get_selected_id() == Mode.AUTO and not drawer.get_node("%FpsCounter").button_pressed,
		"open drawer tracks external changes")
	_check(Engine.max_fps == menu and Tuning.new().value("frame_mode") == Mode.AUTO, "menu shortcuts save immediately")
	if DisplayServer.get_name() != "headless":
		var options := drawer.get_node("%FrameMode") as OptionButton
		controls.round_activity(true, 4)
		for pair: Array in [[159.975, 480], [319.95, 640], [159.975, 480]]:
			pacing._apply(pair[0])
			_check(Engine.max_fps == pair[1] and options.get_item_text(options.selected).contains(str(pair[1]))
					and options.tooltip_text.contains(str(roundi(pair[0])) + " Hz"), "Retarget the open drawer and play limit")
		controls.round_activity(false, 0)
	controls.free()
	drawer.free()
	pacing.free()
	print("Frame controls checks, ", DisplayServer.get_name(), " / ", _errors, " errors")
	quit(int(_errors != 0))
