extends SceneTree
## Isolated silent smoke check. Shared output unless a secondary device is explicitly requested.
var _deadline := 0
var _app: Node
var _page: Control
var _exclusive := false

func _initialize() -> void:
	_run.call_deferred()

func _key(code: Key, shift := false, ctrl := false) -> void:
	_edge(code, true, shift, ctrl)
	_edge(code, false, shift, ctrl)

func _edge(code: Key, down: bool, shift := false, ctrl := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.shift_pressed = shift
	event.ctrl_pressed = ctrl
	event.pressed = down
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

func _check_pause_art(pause: Control, chart: Dictionary, selection: Control) -> bool:
	var cover: Texture2D = selection.chart_cover(chart.index, chart.title)
	if not cover or pause.get_node("Backdrop").texture != cover:
		return false
	var catalog := _page.get_node("Catalog")
	catalog.CoverLoaded.emit(chart.index + 1, true, _page.MENU_BACKGROUND)
	catalog.CoverLoaded.emit(chart.index, false, _page.MENU_BACKGROUND)
	if pause.get_node("Backdrop").texture != cover:
		return false
	catalog.CoverLoaded.emit(chart.index, true, null)
	if pause.get_node("Backdrop").texture or _page.get_node("Art").texture != _page.MENU_BACKGROUND:
		return false
	catalog.CoverLoaded.emit(chart.index, true, cover)
	return pause.get_node("Scrim/Soft/Crop").texture == cover

func _check_no_pause(field: Control) -> bool:
	var confirm: Control = _page.get_node("QuickActions")
	if _page.get_node("Round").PausesLeft() != 0:
		return false
	_edge(KEY_ESCAPE, true)
	if not confirm.visible:
		return false
	_edge(KEY_ESCAPE, false)
	if confirm.visible:
		return false
	var touch := InputEventScreenTouch.new()
	touch.position = field.get_global_transform_with_canvas() * field.HudBounds("Score").get_center()
	touch.index = 4
	touch.pressed = true
	root.push_input(touch, true)
	_touch(field, 5, -77, true)
	_touch(field, 5, -77, false)
	if not confirm.visible:
		return false
	touch.pressed = false
	touch.canceled = true
	root.push_input(touch, true)
	return not confirm.visible and _page._state == "playing"

func _await_state(target: String) -> bool:
	while _page._state != target and _page._state != "error" and Time.get_ticks_msec() < _deadline:
		await process_frame
	if _page._state == target:
		if _exclusive and target in ["playing", "paused", "results"]:
			var audio := _app.get_node("Audio")
			var output: String = audio.OutputStatus()
			var running := target == "playing"
			if audio.Running() != running or (running and not output.contains(tr("audio.exclusive"))):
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
	var model := _page.get_node("Round")
	model.StateChanged.connect(func(state: String, _message: String) -> void:
		if _page.get_node("Overlay").visible != (state in ["results", "error"]):
			push_error("Unexpected round overlay visibility during " + state)
			quit(1)
	)
	_page._begin(chart.index,chart)
	if not await _await_state("playing"):
		return
	var countdown := _page.get_node("Field/Countdown") as Label
	var lanes: Rect2 = _page.get_node("Field").HudBounds("PlayArea")
	var center := countdown.get_rect().get_center()
	if not countdown.visible or countdown.text != "1.5" or not is_equal_approx(center.x, lanes.get_center().x) or center.y >= lanes.get_center().y:
		push_error("Practice should start with 1.5 seconds above the lane midpoint")
		quit(1)
		return
	var raw: bool = _page.get_node("Field").RawInputActive()
	print("Keyboard adapter ", DisplayServer.get_name(), " / ", _page.get_node("Field").KeyboardStatus())
	if DisplayServer.get_name() != "headless" and Input.use_accumulated_input:
		push_error("Manual play should receive individual input events")
		quit(1)
		return
	_key(KEY_TAB)
	var board := _page.get_node("RoundControls/Board")
	if not board.is_visible_in_tree():
		push_error("Tab should show local scores")
		quit(1)
		return
	_key(KEY_TAB, true)
	if board.is_visible_in_tree():
		push_error("Shift+Tab should hide the interface")
		quit(1)
		return
	_key(KEY_TAB, true)
	_key(KEY_TAB)
	_key(KEY_EQUAL)
	if model.Position().offset_ms != -2:
		push_error("Live offset step should be 1 ms")
		quit(1)
		return
	_key(KEY_MINUS)
	_key(KEY_QUOTELEFT)
	if _page._state != "playing":
		push_error("Tapping retry must not restart")
		quit(1)
		return
	_key(KEY_F7)
	if not await _await_state("paused"):
		return
	var offsets := _page.get_node("OffsetPanel")
	if model.Position().retries != 0 or model.Position().note_density.is_empty() \
			or _page.get_node("PauseMenu/%Jacket/Performance/Pauses/Value").text != "1":
		push_error("The first pause should show one pause, no retries and a chart profile")
		quit(1)
		return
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
	var pause := _page.get_node("PauseMenu")
	if not _check_pause_art(pause, chart, selection):
		push_error("Pause should only display the current chart's full cover, including late arrivals")
		quit(1)
		return
	_key(KEY_F4)
	_key(KEY_F3)
	if not pause.get_node("%SpeedHint").is_visible_in_tree() or not pause.get_node("%Jacket").is_visible_in_tree():
		push_error("Paused scroll shortcuts should show the speed without moving the menu")
		quit(1)
		return
	_key(KEY_O, false, true)
	var dim: HSlider = pause.get_node("%Dim/Slider")
	if not dim.is_visible_in_tree():
		push_error("Ctrl+O should open pause settings")
		quit(1)
		return
	pause.get_node("%Brightness/Slider").value = 38
	_key(KEY_O, false, true)
	if dim.is_visible_in_tree() or _page._state != "paused":
		push_error("Ctrl+O should close settings without resuming")
		quit(1)
		return
	_key(KEY_O, false, true)
	dim.value = 76
	_key(KEY_ESCAPE)
	if _page._state != "paused" or dim.is_visible_in_tree() or not pause.get_node("%Jacket").is_visible_in_tree():
		push_error("Esc should first return to the pause menu after adjusting the dim")
		quit(1)
		return
	_key(KEY_QUOTELEFT, false, true)
	_key(KEY_QUOTELEFT)
	_key(KEY_R, false, true)
	if _page._state != "paused" or _page.get_node("QuickActions").visible:
		push_error("Brief shortcut taps must not restart or exit from pause")
		quit(1)
		return
	_key(KEY_UP)
	if not _page.get_node("PauseMenu/%Return").has_focus():
		push_error("Up should start at the bottom of the pause actions")
		quit(1)
		return
	_key(KEY_DOWN)
	_key(KEY_DOWN)
	if not _page.get_node("PauseMenu/%Retry").has_focus():
		push_error("Pause navigation should wrap to resume then retry")
		quit(1)
		return
	_key(KEY_SPACE)
	if not await _await_state("playing"):
		return
	if not is_equal_approx(_page.get_node("Shade").color.a, 0.76):
		push_error("Retry should apply the paused gameplay dim")
		quit(1)
		return
	if model.Position().offset_ms != 7 or model.Position().visual_ms != 3:
		push_error("Retry should use the edited timing and preserve the visual setting")
		quit(1)
		return
	if not _multitouch(_page.get_node("Field")):
		push_error("Touch IDs, overlapping holds or cancellation failed")
		quit(1)
		return
	_edge(KEY_R, true, false, true)
	_page.propagate_notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_edge(KEY_R, false)
	if _page.get_node("QuickActions").visible:
		push_error("Focus loss must cancel a pending retry")
		quit(1)
		return
	var field := _page.get_node("Field")
	_touch(field, 3, -77, true)
	if _page._state != "playing" or field.LanePressed(2) or field.LanePressed(1) or field.RawInputActive():
		push_error("Focus loss should release input and continue the round")
		quit(1)
		return
	_page.propagate_notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_touch(field, 1, 77, true)
	if not field.LanePressed(2) or field.RawInputActive() != raw:
		push_error("Focus return should allow a fresh press on the same contact")
		quit(1)
		return
	for i in 4:
		_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
		_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
		if field.LanePressed(2) or field.RawInputActive() != raw or _page._state != "playing":
			push_error("Rapid focus changes must clear old holds and restore keyboard capture")
			quit(1)
			return
		_touch(field, 1, 77, true)
	_page.notification(Node.NOTIFICATION_APPLICATION_PAUSED)
	if not await _await_state("paused"):
		return
	if model.Position().retries != 1 or model.Position().pauses != 0:
		push_error("A retry resets manual pauses and a background pause keeps the count at zero")
		quit(1)
		return
	if Engine.max_fps != menu_budget or Input.use_accumulated_input != accumulated or _page.get_node("Field").RawInputActive():
		push_error("Pause must release keyboard capture and restore menu pacing")
		quit(1)
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_RESUMED)
	_page.get_node("PauseMenu/%CountIn").value = 1000
	dim.value = 31
	_page.get_node("PauseMenu/%Offset").pressed.emit()
	_key(KEY_LEFT)
	_key(KEY_ENTER)
	# Use physical pairs that differ only by the Windows E0 flag.
	_page.get_node("Field").BindKeys(PackedInt32Array([KEY_LEFT, KEY_KP_4, KEY_ENTER, KEY_KP_ENTER]), KEY_NONE)
	_key(KEY_ESCAPE)
	if not await _await_state("playing"):
		return
	var visuals := preload("res://app/play_visuals.gd").new(true)
	if not countdown.visible or countdown.text != "1":
		push_error("Resume should start at the selected one second")
		quit(1)
		return
	if not is_equal_approx(_page.get_node("Shade").color.a, 0.31) or visuals.dim != 31 or visuals.pause_brightness != 38:
		push_error("Resume should save independent gameplay and pause levels")
		quit(1)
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
	_key(KEY_QUOTELEFT)
	_key(KEY_R, false, true)
	_key(KEY_RIGHT)
	if _page._state != "results" or not _page.get_node("Overlay/Card/Continue").has_focus():
		push_error("Result navigation must survive a brief retry tap")
		quit(1)
		return
	_key(KEY_LEFT)
	_key(KEY_ENTER)
	await process_frame
	if not _page.get_node("Overlay/Report").visible or _page.get_node("Sheet").visible or _page._state != "results":
		push_error("Enter should open statistics on results")
		quit(1)
		return
	_key(KEY_ENTER)
	if _page.get_node("Overlay/Report").visible or not _page.card.visible:
		push_error("Enter should return to the same result")
		quit(1)
		return
	_key(KEY_QUOTELEFT, false, true)
	if not await _await_state("select"):
		return
	if not selection.bars.get_node("Header/Offset").caption.contains("+6"):
		push_error("The selected difficulty should retain the last offset after leaving play")
		quit(1)
		return
	while selection._busy() and Time.get_ticks_msec() < _deadline:
		await process_frame
	_page.get_node("Mods/Model").ToggleMod("no-pause")
	var active: Dictionary = _page.get_node("Mods").summary()
	_key(KEY_ENTER)
	if not await _await_state("playing"):
		return
	if not model.ManualInput() or not _check_no_pause(field):
		push_error("With no manual pauses left, Esc and a score tap must wait for confirmation")
		quit(1)
		return
	model.Leave()
	if not await _await_state("select"):
		return
	while selection._busy() and Time.get_ticks_msec() < _deadline:
		await process_frame
	_key(KEY_ENTER, false, true)
	if not await _await_state("playing"):
		return
	if model.ManualInput() or _page.get_node("Mods").summary().codes != active.codes:
		push_error("Ctrl+Enter should only activate autoplay for this round")
		quit(1)
		return
	if not model.Position().automatic or not _page.get_node("ReplayControls").visible:
		push_error("Ctrl+Enter must expose playback controls even with NP selected")
		quit(1)
		return
	if countdown.visible or not countdown.text.is_empty():
		push_error("A normal intro should leave the lanes clear")
		quit(1)
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	await process_frame
	if _page._state != "playing":
		push_error("Autoplay should continue in the background")
		quit(1)
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	var toggle := _app.get_node("Home").settings.get_node("%FocusPause") as CheckButton
	toggle.button_pressed = true
	if not preload("res://app/play_tuning.gd").new().pause_on_focus_loss:
		push_error("Focus pause setting did not persist")
		quit(1)
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	if not await _await_state("paused"):
		return
	if model.Position().pauses_left != -1 or model.Position().regrip != 0:
		push_error("Autoplay has no pause budget or manual regrip")
		quit(1)
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	if _page._state != "paused":
		push_error("Returning focus should wait for an explicit resume")
		quit(1)
		return
	toggle.button_pressed = false
	_key(KEY_ESCAPE)
	if not await _await_state("playing"):
		return
	if countdown.visible or not countdown.text.is_empty():
		push_error("Autoplay resumes immediately from focus pause")
		quit(1)
		return
	_edge(KEY_R, true, false, true)
	if not _page.get_node("QuickActions").visible:
		push_error("Ctrl+R should start a visible confirmation")
		quit(1)
		return
	if not await _await_state("loading"):
		return
	_edge(KEY_R, false, false, true)
	if not await _await_state("playing"):
		return
	if countdown.visible or not countdown.text.is_empty():
		push_error("Retry must clear the previous countdown on its first frame")
		quit(1)
		return
	_edge(KEY_QUOTELEFT, true, false, true)
	if not await _await_state("select"):
		return
	_edge(KEY_QUOTELEFT, false, false, true)
	_page._home()
	await process_frame
	print("Silent practice and lifecycle passed, raw input active = ", raw)
	quit()
