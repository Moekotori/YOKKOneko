extends SceneTree
## Device-free interaction fixture. The real estimator and PCM timing have
## separate Core and native tests. --capture writes the illustrated UI states.

class PulseSource extends Node:
	signal Pulse(index: int)
	signal Tapped(index: int, offset: int)
	signal Completed(result: Dictionary, error: String)
	var CountIn := 4
	var Beats := 12
	var MinimumHits := 8
	var Bpm := 120
	var current := 0
	var taps := 0
	var keys: PackedInt32Array
	var offsets := [17, 19, 16, -97, 19, 18, 16, 18, 21, 17, 22, 18]

	func Begin(bindings: PackedInt32Array, _raw: bool) -> void:
		keys = bindings
		taps = 0

	func Tap() -> void:
		taps += 1
		Tapped.emit(current, offsets[current])

	func KeyPress(code: int) -> void:
		if code in keys:
			Tap()

	func Cancel(lost: bool) -> void:
		Completed.emit({}, "offset.interrupted" if lost else "")

var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, context: String) -> void:
	if not ok:
		push_error(context)
		errors += 1

func _key(code: Key) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.pressed = down
		root.push_input(event, true)

func _click(control: Control, touch := false) -> void:
	for down in [true, false]:
		var event: InputEvent = InputEventScreenTouch.new() if touch else InputEventMouseButton.new()
		if not touch:
			event.button_index = MOUSE_BUTTON_LEFT
		event.position = control.get_global_rect().get_center()
		event.pressed = down
		root.push_input(event, true)

func _capture(label: String) -> void:
	if DisplayServer.get_name() == "headless" or "--capture" not in OS.get_cmdline_user_args():
		return
	await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://offset-" + label + ".png")

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	var setup := preload("res://dev/song_select_preview.tscn").instantiate()
	var panel := setup.get_node("OffsetPanel")
	var meter := panel.get_node("%Measurement")
	var probe := PulseSource.new()
	meter.get_node("Probe").free()
	probe.name = "Probe"
	meter.add_child(probe)
	root.add_child(setup)
	setup.get_node("Select").configure({"gain": 0.0, "muted": true, "motion": false})
	await process_frame
	await process_frame
	var settings = setup.get_node("Offsets")._settings
	var identity: String = setup.get_node("Select").offset_chart().identity
	settings.write({"global": -3, "visual": 5, "song": -10}, identity)
	_key(KEY_F7)
	await process_frame
	await _capture("manual")
	_key(KEY_RIGHT)
	_click(panel.get_node("%Measure"))
	probe.Completed.emit({}, "offset.muted")
	_check(not meter.visible and panel.get_node("%How").text == "offset.muted" and panel._draft.song == -9,
			"Muted output explains what to change and keeps manual edits")
	_click(panel.get_node("%Measure"))
	_check(meter.visible and not panel.get_node("%Manual").visible, "Open without discarding the current draft")
	probe.Pulse.emit(0)
	_check(meter.get_node("%Action").text == "4", "Count-in follows audio pulses")
	for i in probe.Beats:
		probe.current = i
		probe.Pulse.emit(i + probe.CountIn)
		if i == 5:
			_click(meter.get_node("%TapPad"))
		elif i == 6:
			_click(meter.get_node("%TapPad"), true)
		else:
			_key(KEY_SPACE)
		if i == 6:
			await _capture("tapping")
	_check(probe.taps == 12, "One tap per key, touch or click")
	probe.Completed.emit({"offset": 18, "hits": 12, "kept": 11, "stable": true, "deviation": 1,
			"accepted": 0xff7}, "")
	await process_frame
	_check(meter.get_node("%Use").visible and settings.value("global") == -3, "Review before adoption")
	_check(meter.get_node("%Hint").text == "offset.behind" and meter.get_node("%Summary").text.contains("1"),
			"Positive estimate explains late taps and the excluded count")
	_key(KEY_SPACE)
	_check(meter.visible and panel._draft.global == -3, "One more beat cannot adopt the focused result")
	await _capture("result")
	_click(meter.get_node("%Use"))
	_check(panel._key == "global" and panel.get_node("%Total").text == "+9 ms" and
			settings.value("global") == -3, "Only the global draft is updated")
	_click(panel.get_node("%Measure"))
	_key(KEY_ESCAPE)
	_check(not meter.visible and panel.visible and panel._draft.global == 18, "Esc returns to the same draft")
	_click(panel.get_node("%Measure"))
	probe.Completed.emit({"offset": 0, "hits": 3, "kept": 3, "accepted": 7, "stable": false,
			"issue": "offset.too_few"}, "")
	_check(not meter.get_node("%Use").visible and meter.get_node("%Again").visible, "Insufficient data cannot be applied")
	_key(KEY_R)
	_check(meter.get_node("%TapPad").is_visible_in_tree(), "Retry without reopening the modal")
	probe.Pulse.emit(probe.CountIn + 2)
	_check(meter.get_node("%Counter").text.begins_with("00"), "Missed beats cannot inflate the recorded count")
	probe.Completed.emit({"offset": 0, "hits": 12, "kept": 12, "accepted": 4095, "stable": false,
			"issue": "offset.drift"}, "")
	_check(not meter.get_node("%Use").visible and meter.get_node("%Suggested").text == "offset.drift",
			"Timing drift blocks adoption even with twelve hits")
	_key(KEY_R)
	probe.current = 0
	probe.Tapped.emit(0, -6)
	probe.Completed.emit({"offset": -6, "hits": 12, "kept": 12, "accepted": 4095,
			"stable": true, "deviation": 4}, "")
	_check(meter.get_node("%Hint").text == "offset.ahead" and
			meter.get_node("%Summary").text == tr("offset.deviation") % 4, "No exclusion note for a clean run")
	_key(KEY_R)
	meter.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_check(not meter.get_node("%Use").visible and meter.get_node("%Back").visible, "Lost focus stops capture")
	_key(KEY_ESCAPE)
	_key(KEY_ENTER)
	_check(settings.value("global") == 18 and settings.value("song", identity) == -9 and
			settings.value("visual") == 5, "Apply preserves manual difficulty and visual edits")
	setup.queue_free()
	await process_frame
	print("Tap calibration UI: ", errors, " errors")
	quit(int(errors > 0))
