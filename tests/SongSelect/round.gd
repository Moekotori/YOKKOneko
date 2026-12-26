extends SceneTree
## Isolated silent smoke check. Shared output unless a secondary device is explicitly requested.
var _deadline := 0
var _app: Node
var _page: Control
var _exclusive := false

func _initialize() -> void:
	_run.call_deferred()

func _key(code: Key, shift := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.shift_pressed = shift
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _touch(field: Control, index: int, x: float, down: bool, canceled := false) -> void:
	var event := InputEventScreenTouch.new()
	event.index = index
	event.pressed = down
	event.canceled = canceled
	event.position = field.get_global_transform_with_canvas() * Vector2(field.size.x / 2.0 + x,field.size.y * .64)
	root.push_input(event, true)

func _multitouch(field: Control) -> bool:
	# Multiple fingers may hold the same lane. A canceled contact only releases its own lane.
	_touch(field, 0, -77, true)
	_touch(field, 1, 77, true)
	_touch(field, 2, -77, true)
	_touch(field, 0, 440, false)
	if not field.LanePressed(1) or not field.LanePressed(2):
		return false
	_touch(field, 2, 77, false, true)
	return not field.LanePressed(1) and field.LanePressed(2)

func _await_state(target: String) -> bool:
	while _page._state != target and _page._state != "error" and Time.get_ticks_msec() < _deadline:
		await process_frame
	if _page._state == target:
		if _exclusive and target in ["playing", "paused", "results"]:
			var audio := _app.get_node("Audio")
			var output: String = audio.OutputStatus()
			var running := target == "playing"
			if audio.Running() != running or (running and not output.contains("WasapiExclusive")):
				push_error("Unexpected output during %s (%s)" % [target, output])
				quit(1)
				return false
			print(target, " ", output if running else "output released")
		return true
	push_error("Expected %s, got %s (%s)" % [target, _page._state, _page.get_node("Overlay/Card/Details").text])
	quit(1)
	return false

func _select_output() -> bool:
	var args := OS.get_cmdline_user_args()
	if args.is_empty():
		return true
	if args.size() != 2 or args[0] != "--prefer-exclusive" or args[1].strip_edges().is_empty():
		return false
	var audio := _app.get_node("Audio")
	audio.RefreshDevices()
	var response: Array = await audio.DevicesReady
	var found := ""
	for device in response[0]:
		if device.mode != 0 or not device.name.contains(args[1]):
			continue
		if device.is_default or device.id.is_empty() or not found.is_empty():
			return false
		found = device.id
	if found.is_empty() or not response[1].is_empty():
		return false
	_app._output = {"mode": 0, "id": found, "hz": 0, "frames": 0, "play_exclusive": true}
	_exclusive = true
	return true

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND"):
		push_error("Use a temporary APPDATA and set NEKO_ISOLATED_ROUND for this hardware check.")
		quit(1)
		return
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	_app = load("res://app/windows.tscn").instantiate()
	root.add_child(_app)
	_app.get_node("Home")._level(0.0,true,false)
	if not await _select_output():
		push_error("Expected --prefer-exclusive followed by a unique idle secondary device name.")
		quit(1)
		return
	_app._enter_play("@builtin")
	# Budget for the round and its transitions after loading the desktop scene.
	_deadline = Time.get_ticks_msec() + 7500
	_page = _app.get_node("Play")
	if _app.get_node("Home").settings.tuning != _page.get_node("Studio").settings:
		push_error("Home and play must use the same tuning profile")
		quit(1)
		return
	var selection := _page.get_node("Select")
	while (selection._chart.is_empty() or selection._busy()) and Time.get_ticks_msec() < _deadline:
		await process_frame
	if selection._chart.is_empty():
		push_error("Missing originals")
		quit(1)
		return
	if not selection.size.is_equal_approx(_page.size) or not selection.is_visible_in_tree():
		push_error("Selection bounds %s do not fill %s" % [selection.size, _page.size])
		quit(1)
		return
	if DisplayServer.get_name() != "headless":
		await create_timer(.42).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://selection.png")
	var chart: Dictionary = selection._chart.duplicate()
	await _page._edit(chart.index)
	var editor := _page.get_node("Editor")
	var opened: Array = await editor.get_node("Draft").Completed
	if selection.visible or not editor.is_visible_in_tree() or not opened[2].is_empty():
		push_error("Editor should replace the selection and load the chart copy")
		quit(1)
		return
	editor._close(false)
	await editor.closed
	while selection._busy() and Time.get_ticks_msec() < _deadline:
		await process_frame
	if not selection.visible or selection._chart.get("index", -1) != chart.index:
		push_error("Editor exit must restore song selection")
		quit(1)
		return
	chart.merge({"from": 0, "to": 780, "loop": false})
	var menu_budget := Engine.max_fps
	var accumulated := Input.use_accumulated_input
	if _page.get_node("Studio").settings.write({"timing": 1, "global": 7, "song": -10, "visual": 3}, chart.identity) != OK:
		push_error("Cannot enable frame timing in the isolated profile")
		quit(1)
		return
	_page._begin(chart.index,chart)
	if not await _await_state("playing"):
		return
	var raw: bool = _page.get_node("Field").RawInputActive()
	print("Keyboard adapter ", DisplayServer.get_name(), " / ", _page.get_node("Field").KeyboardStatus())
	if DisplayServer.get_name() != "headless" and Input.use_accumulated_input:
		push_error("Manual play should receive individual input events")
		quit(1)
		return
	var model := _page.get_node("Round")
	_key(KEY_F7)
	if not await _await_state("paused"):
		return
	var offsets := _page.get_node("OffsetPanel")
	if not offsets.visible or model.Position().offset_ms != -3:
		push_error("F7 should pause before editing this chart")
		quit(1)
		return
	var meter := offsets.get_node("%Measurement")
	offsets.get_node("%Measure").pressed.emit()
	var stopped: Array = await meter.get_node("Probe").Completed
	if stopped[1] != "offset.muted" or meter.visible or not offsets.visible or _page._state != "paused":
		push_error("Muted calibration must return to the editor without resuming play")
		quit(1)
		return
	_key(KEY_RIGHT, true)
	_key(KEY_ENTER)
	var saved := preload("res://app/play_tuning.gd").new()
	if offsets.visible or _page._state != "paused" or saved.value("song", chart.identity) != 0:
		push_error("Apply should save the draft and stay paused")
		quit(1)
		return
	_page._retry()
	if not await _await_state("playing"):
		return
	if model.Position().offset_ms != 7 or model.Position().visual_ms != 3:
		push_error("Retry should use the edited timing and preserve the visual setting")
		quit(1)
		return
	if not _multitouch(_page.get_node("Field")):
		push_error("Touch IDs, overlapping holds or cancellation failed")
		quit(1)
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_PAUSED)
	if not await _await_state("paused"):
		return
	if Engine.max_fps != menu_budget or Input.use_accumulated_input != accumulated or _page.get_node("Field").RawInputActive():
		push_error("Pause must release keyboard capture and restore menu pacing")
		quit(1)
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_RESUMED)
	_page.get_node("PauseMenu/%Offset").pressed.emit()
	_key(KEY_LEFT)
	_key(KEY_ENTER)
	# Use physical pairs that differ only by the Windows E0 flag.
	_page.get_node("Field").BindKeys(PackedInt32Array([KEY_LEFT, KEY_KP_4, KEY_ENTER, KEY_KP_ENTER]))
	_page._continue()
	if not await _await_state("playing"):
		return
	if model.Position().offset_ms != 6:
		push_error("Resume should use the edited offset without restarting the chart")
		quit(1)
		return
	if raw and _page.get_node("Field").RawLaneMask() != 15:
		push_error("Extended keys or keypad bindings fell back to frame input")
		quit(1)
		return
	if _page.get_node("Field").LanePressed(2):
		push_error("A pre-pause contact remained pressed")
		quit(1)
		return
	if not await _await_state("results"):
		return
	var stats: Label = _page.get_node("Field/Timing")
	if not stats.text.contains("P99") or _page.get_node("Field").RawInputActive() or Engine.max_fps != menu_budget:
		push_error("Missing frame statistics or capture still held on results")
		quit(1)
		return
	var result: Dictionary = model.Results()
	if not result.practice or result.replay:
		push_error("Practice must not publish scores or replays.")
		quit(1)
		return
	_page.get_node("Studio").report(result, false)
	await process_frame
	_page.get_node("Sheet").close()
	model.Leave()
	if not await _await_state("select"):
		return
	if not selection.bars.get_node("Header/Offset").caption.contains("+6"):
		push_error("The selected difficulty should retain the last offset after leaving play")
		quit(1)
		return
	_page._home()
	await process_frame
	print("Silent practice and lifecycle passed, raw input active = ", raw)
	quit()
