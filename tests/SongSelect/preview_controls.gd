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

func _run() -> void:
	var bars := preload("res://pages/song_select/bars.tscn").instantiate()
	root.add_child(bars)
	_player = bars.get_node("Footer/Player")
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
	_player.prepare(2, 4)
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
	_player.toggle()
	_player.toggle()
	_finish()
	_finish()
	_check(_preview.toggles == 2 and not _preview.paused, "A quick second toggle should resume")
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
	_player.prepare(6, 7)
	_player.select(6, 1, 180.0)
	_finish()
	_check(not _preview.paused and _preview.seeks.size() == previous, "Switching songs drops queued input")
	_rail_input()
	_preview_strip()
	print("Preview control checks: ", _errors, " errors")
	quit(int(_errors != 0))
