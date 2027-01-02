extends SceneTree
## Complete each simulated audio operation explicitly to exercise input between ticks.

class Preview extends Node:
	@warning_ignore("unused_signal")
	signal PatternReady(index: int, lanes: Array, density: PackedByteArray)
	var busy := false
	var paused := false
	var seeks: Array[float] = []
	var toggles := 0
	func ExclusivePreview() -> bool: return false
	func Busy() -> bool: return busy
	func Paused() -> bool: return paused
	func Position() -> float: return 12.0
	func Duration() -> float: return 180.0
	func ErrorMessage() -> String: return ""
	func RequestPattern(_index: int, _duration: float) -> void: pass
	func Listen(_index: int) -> void:
		busy = true
		paused = false
	func Seek(fraction: float) -> void:
		if not busy:
			seeks.append(fraction)
			busy = true
	func Toggle() -> void:
		if not busy:
			toggles += 1
			paused = not paused
			busy = true

var _errors := 0
var _preview := Preview.new()
var _player: Control
var _wave: Control

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _finish() -> void:
	_preview.busy = false
	_player._tick()

func _mouse(fraction: float, down: bool, canceled := false, shift := false) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.position = _wave.size * Vector2(fraction, 0.5)
	event.pressed = down
	event.canceled = canceled
	event.shift_pressed = shift
	_wave._gui_input(event)

func _drag_to(fraction: float) -> void:
	var event := InputEventMouseMotion.new()
	event.button_mask = MOUSE_BUTTON_MASK_LEFT
	event.position = _wave.size * Vector2(fraction, 0.5)
	_wave._gui_input(event)

func _scrub_motion() -> void:
	var stamp: Label = _player.get_node("Stamp/Elapsed")
	var needle: Control = _wave.playhead
	var before := _preview.seeks.size()
	_mouse(0.75, true)
	_mouse(0.75, false)
	await create_timer(0.025).timeout
	var middle: float = _wave.progress
	_check(middle > 0.25 and middle < 0.75 and stamp.text == "2:15", "Click moves towards the new time while busy")
	_mouse(0.125, true)
	_mouse(0.125, false)
	_check(is_equal_approx(_wave.progress, middle), "Reverse a click from its current position")
	await create_timer(0.12).timeout
	_finish()
	_check(_wave.progress == 0.125 and _preview.busy and stamp.text == "0:22",
		"Completing the older seek must not flash its position")
	_finish()
	_mouse(0.75, true)
	_drag_to(0.5)
	_wave.mouse_exited.emit()
	_player._tick()
	_check(_wave.scrubbing() and needle.visible and is_equal_approx(needle.get_rect().get_center().x, _wave.size.x / 2)
		and stamp.text == "1:30", "Hold the dragged position across clock ticks and pointer exit")
	_drag_to(0.25)
	_check(_wave.progress == 0.25 and _preview.seeks.size() == before + 2, "Drag directly without seeking audio")
	_mouse(0.25, false)
	_check(_wave.progress == 0.25 and stamp.text == "0:45" and _preview.seeks.size() == before + 3,
		"Release keeps the target until the audio seek completes")
	_finish()
	_player.motion = false
	_mouse(0.75, true)
	_check(_wave.progress == 0.75, "Disabled motion follows the press immediately")
	_wave.notification(Node.NOTIFICATION_WM_WINDOW_FOCUS_OUT)
	_check(is_equal_approx(_wave.progress, 12.0 / 180.0) and stamp.text == "0:12",
		"Cancel restores the clock even while no frames are sampled")
	_player.motion = true

func _rail_input() -> void:
	var regions: Array[Vector2] = []
	_player.practice_region.connect(func(a: float, b: float) -> void: regions.append(Vector2(a, b)))
	_mouse(0.25, true)
	_player._progress(6, {"duration": 180.0, "press": [2], "release": [1], "low": []})
	_mouse(0.5, false)
	_check(_preview.seeks.back() == 0.5 and _preview.busy, "Loading chart data should preserve a drag")
	_finish()
	_mouse(0.25, true, false, true)
	_wave.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_mouse(0.75, false)
	_check(regions.is_empty(), "Losing focus cancels practice range selection")
	_mouse(0.75, true, false, true)
	_mouse(0.25, false)
	_check(regions == [Vector2(45.0, 135.0)], "A new drag selects only the intended practice range")
	var touch := InputEventScreenTouch.new()
	touch.index = 2
	touch.pressed = true
	touch.position = _wave.size * 0.25
	_wave._gui_input(touch)
	_wave.hide()
	_wave.show()
	touch.index = 3
	_wave._gui_input(touch)
	touch.pressed = false
	_wave._gui_input(touch)
	_check(_preview.busy and _preview.seeks.back() == 0.25, "A hidden rail releases its old touch")

func _switching() -> void:
	await create_timer(0.18).timeout
	var outgoing := _player.get_node("Outgoing")
	var listen := _player.get_node("Listen") as BaseButton
	var stamp := _player.get_node("Stamp") as Control
	var previous: Dictionary = _wave.data
	_player.prepare(8)
	_check(outgoing.visible and outgoing.mouse_filter == Control.MOUSE_FILTER_IGNORE
		and outgoing.data == previous and _wave.data.is_empty() and not listen.disabled,
		"The old graph fades without keeping its seek target or disabling playback")
	_space()
	await create_timer(0.08).timeout
	_check(outgoing.modulate.a > 0 and outgoing.modulate.a < 1 and stamp.modulate.a == 0
		and _wave.get_node("Guide").modulate.a > 0,
		"Fade old bars and conceal the clock reset")
	_player.select(8, -1, 180.0)
	_finish()
	_finish()
	_check(_preview.paused, "Pause during debounce follows the new song")
	_player._progress(8, previous)
	await create_timer(0.04).timeout
	_check(_wave.self_modulate.a > 0 and _wave.self_modulate.a < 1 and outgoing.visible,
		"Incoming bars overlap the outgoing graph")
	_player.prepare(9)
	_player.toggle()
	_player.prepare(10)
	_player.select(10, -1, 180.0)
	_finish()
	_player._progress(9, previous)
	_check(_wave.data.is_empty() and not _preview.paused, "A skipped chart cannot replace data or pause")
	_player._progress(10, previous)
	await create_timer(0.18).timeout
	_check(not outgoing.visible and outgoing.data.is_empty() and outgoing.peaks.is_empty()
		and _wave.self_modulate.a == 1.0 and stamp.modulate.a == 1.0
		and _wave.get_node("Guide").modulate.a == 0, "Only the final graph remains")
	_player.prepare(11)
	_player.motion = false
	_check(not outgoing.visible and _wave.self_modulate.a == 1 and stamp.modulate.a == 1,
		"Disabling motion finishes a pending transition")
	_player.motion = true

func _preview_strip() -> void:
	var keys := preload("res://pages/song_select/chart_preview.tscn").instantiate()
	root.add_child(keys)
	keys.has_audio = true
	_player.bind_timeline(keys)
	_player.playhead_changed.connect(keys.tick)
	_player.select(7, 0, 180.0)
	_finish()
	_player._progress(7, {"duration": 180.0, "press": PackedFloat32Array([2, 5]),
		"chords": PackedFloat32Array([0, 4]), "bpm": PackedFloat32Array([120, 150]),
		"release": PackedFloat32Array([0, 1]), "low": []})
	_wave = keys.get_node("Density")
	var field := keys.get_node("Lanes")
	var label := keys.get_node("Heading/Readout") as Label
	var regions: Array[Vector2] = []
	_player.practice_region.connect(func(a: float, b: float) -> void: regions.append(Vector2(a, b)))
	var before := _preview.seeks.size()
	_mouse(0.75, true)
	keys.tick(14.0)
	_check(_wave.visible and label.text.contains("150 BPM") and label.text.contains("5.0 NPS")
		and field._now == 135000 and _preview.seeks.size() == before, "Local preview without seeking on press")
	_wave.notification(Node.NOTIFICATION_WM_WINDOW_FOCUS_OUT)
	_mouse(0.5, false)
	_check(field._now == 14000 and _preview.seeks.size() == before, "Canceled preview returns to audio time")
	_mouse(0.25, true, false, true)
	_mouse(0.75, false)
	_check(regions == [Vector2(45, 135)] and _preview.seeks.size() == before, "Practice region shares the audio axis")
	_mouse(0.75, true)
	_mouse(0.25, false)
	_check(_preview.seeks.size() == before + 1 and _preview.seeks.back() == 0.25, "One seek on release")
	_player.suspend()
	_check(not _wave.visible and not label.visible, "Suspending the preview clears its density")

func _practice_restore() -> void:
	_player.select(10, 0, 180.0)
	_finish()
	_player.toggle()
	_finish()
	var pattern := func(_lanes: Array, _projection: RefCounted) -> void: pass
	var segment = _player.audition(10, pattern)
	segment.select(60.0, 70.0)
	segment.toggle()
	_check(_preview.busy and _preview.seeks.back() == 60.0 / 180.0, "Seek before resuming paused audio")
	segment.finish()
	_player.pattern_loaded.disconnect(pattern)
	_finish()
	_finish()
	_check(_preview.paused and _preview.seeks.back() == 12.0 / 180.0 and not _player._audition,
		"Closing mid-seek restores the paused song and discards the queued resume")

func _space() -> void:
	var event := InputEventKey.new()
	event.keycode = KEY_SPACE
	event.physical_keycode = KEY_SPACE
	event.unicode = 32
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var page := preload("res://pages/song_select/song_select.tscn").instantiate()
	root.add_child(page)
	_player = page.bars.player
	_wave = _player.get_node("Seek")
	_player.add_child(_preview)
	_player.bind(_preview)
	_player.select(1, 0, 30.0)
	_finish()
	var needle: Control = _wave.playhead
	_check(_player.get_node("Stamp/Elapsed").text == "0:12" and _player.get_node("Stamp/Total").text == "3:00",
		"Preview time replaces the initial duration with the audio clock")
	_check(needle.visible and needle.mouse_filter == Control.MOUSE_FILTER_IGNORE
		and is_equal_approx(needle.get_rect().get_center().x, _wave.size.x * 12.0 / 180.0),
		"The playhead tracks the sample without capturing pointer input")
	_mouse(0.5, true)
	_player.prepare(2)
	_player.select(2, 1, 180.0)
	_check(not needle.visible and _player.get_node("Stamp/Elapsed").text == "0:00",
		"A new song clears the playhead and elapsed time while loading")
	_finish()
	_mouse(0.75, false)
	_check(_preview.seeks.is_empty(), "An old drag must not seek the new song")
	_finish()
	_mouse(0.25, true)
	_mouse(0.25, false, true)
	_mouse(0.5, true)
	_wave.notification(Node.NOTIFICATION_WM_WINDOW_FOCUS_OUT)
	_mouse(0.5, false)
	_check(_preview.seeks.is_empty(), "Canceled or interrupted drags must not seek")
	_finish()
	_preview.seeks.clear()
	for fraction in [0.25, 0.50, 0.75]:
		_mouse(fraction, true)
		_mouse(fraction, false)
	_finish()
	_finish()
	_check(_preview.seeks == [0.25, 0.75], "Only the latest seek should follow a pending seek")
	_space()
	_check(_preview.paused, "Space pauses the current selection")
	_space()
	_finish()
	_finish()
	_check(_preview.toggles == 2 and not _preview.paused, "A quick second Space should resume")
	for down in [true, false]:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.position = _player.get_node("Stamp").get_global_rect().get_center()
		click.pressed = down
		root.push_input(click, true)
	_finish()
	_check(_preview.paused, "Clicking the playback time pauses without a separate icon")
	_player.select(3, 0, 180.0)
	_player.toggle()
	_player.toggle()
	_finish()
	_check(not _preview.paused, "Two toggles while loading cancel out")
	_player.select(4, 1, 180.0)
	_player.toggle()
	_player._seek(0.5)
	_finish()
	_finish()
	_finish()
	_check(_preview.paused and _preview.seeks == [0.25, 0.75, 0.5], "Pause and seek survive loading")
	_player.select(5, 0, 180.0)
	var previous := _preview.seeks.size()
	_player.toggle()
	_player._seek(0.25)
	_player.prepare(6)
	_player.select(6, 1, 180.0)
	_finish()
	_check(not _preview.paused and _preview.seeks.size() == previous, "Switching songs drops queued input")
	_rail_input()
	_finish()
	await _scrub_motion()
	await _switching()
	_preview_strip()
	_practice_restore()
	print("Preview control checks: ", _errors, " errors")
	quit(int(_errors != 0))
