extends Control
## The two endpoints preview locally while dragging. Only the release starts a search.
signal preview(low: float, high: float)
signal changed(low: float, high: float)

const Style := preload("res://pages/downloads/style.gd")
const Track := preload("res://pages/downloads/rating_track.gd")
const PAD := Track.PAD
const HIT := 21.0
const IDLE := -2
const MOUSE := -1
var disabled := false
var _bms := false
var _low := -1.0
var _high := -1.0
var _end := 10.0
var _handle := 0
var _pointer := IDLE
var _panning := false
var _anchor := 0.0
var _grab_offset := 0.0
var _initial := Vector2.ZERO
var _track := Track.new()

func _ready() -> void:
	for event in [focus_entered, focus_exited, mouse_entered, mouse_exited]:
		event.connect(queue_redraw)
	visibility_changed.connect(func() -> void: _pointer = IDLE)
	_track.set_scale(_end)

func present(game: String, low: float, high: float) -> void:
	_bms = game in ["Bms", "Pms"]
	_low = low
	_high = high
	var scale_end := 40.0 if game in ["Quaver", "Etterna"] else (15.0 if _bms else 10.0)
	if game == "Pms":
		scale_end = 50.0
	_end = maxf(scale_end, ceilf(maxf(low, high)))
	_track.set_scale(Style.color_scale(game, _end))
	_pointer = IDLE
	queue_redraw()

func ceiling() -> int:
	return int(_end)

func label_color(value: float) -> Color:
	return Style.TEXT if value < 0 else _track.label_color(value / _end)

func _x(value: float) -> float:
	return PAD + (size.x - 2 * PAD) * clampf(value / _end, 0, 1)

func _value(x: float) -> float:
	return (x - PAD) * _end / (size.x - 2 * PAD)

func _upper() -> float:
	return _end if _high < 0 else _high

func _draw() -> void:
	var hot := not disabled and Rect2(Vector2.ZERO, size).has_point(get_local_mouse_position())
	var active := -1
	if not disabled and (_pointer != IDLE or has_focus(true)):
		active = 2 if _panning and _pointer != IDLE else _handle
	_track.paint(self, _x(_low), _x(_upper()), 15 if _bms and _end == 15 else 10, active, hot)

func _gui_input(event: InputEvent) -> void:
	if disabled:
		return
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_press(event.position.x, MOUSE, event.pressed, event.canceled)
	elif event is InputEventScreenTouch:
		_press(event.position.x, event.index, event.pressed, event.canceled)
	elif event is InputEventMouseMotion and _pointer == MOUSE:
		_move(event.position.x)
	elif event is InputEventScreenDrag and _pointer == event.index:
		_move(event.position.x)
	elif event is InputEventKey and event.pressed:
		match event.keycode:
			KEY_UP, KEY_DOWN, KEY_SPACE:
				_handle = 1 - _handle
				queue_redraw()
			KEY_LEFT, KEY_RIGHT:
				var step := 1.0 if _bms or event.shift_pressed else 0.1
				var current := maxf(_low, 0) if _handle == 0 else _upper()
				_set_value(current + step * (1 if event.keycode == KEY_RIGHT else -1))
				changed.emit(_low, _high)
			_:
				return
	else:
		return
	accept_event()

func _press(x: float, pointer: int, pressed: bool, canceled: bool) -> void:
	if pressed and _pointer == IDLE:
		grab_focus()
		_pointer = pointer
		var a := _x(_low)
		var b := _x(_upper())
		_handle = 0 if x < (a + b) * 0.5 else 1
		var edge := minf(HIT, (b - a) * 0.25)
		_panning = _low >= 0 and _high >= 0 and b - a >= 16 and x > a + edge and x < b - edge
		_initial = Vector2(_low, _high)
		_anchor = _value(x)
		_grab_offset = 0.0
		if not _panning:
			var offset := x - (a if _handle == 0 else b)
			if absf(offset) <= HIT:
				_grab_offset = offset
			else:
				_move(x)
	elif not pressed and _pointer == pointer:
		_pointer = IDLE
		if canceled or _initial.is_equal_approx(Vector2(_low, _high)):
			_low = _initial.x
			_high = _initial.y
			preview.emit(_low, _high)
		else:
			changed.emit(_low, _high)
	queue_redraw()

func _move(x: float) -> void:
	var raw := _value(x - _grab_offset)
	var step := 1.0 if _bms else 0.1
	if _panning:
		var shift := clampf(snappedf(raw - _anchor, step), -_initial.x, _end - _initial.y)
		_low = _initial.x + shift
		_high = _initial.y + shift
	else:
		if is_equal_approx(maxf(0, _low), _upper()):
			_handle = 0 if raw < _upper() else 1
		_set_value(snappedf(raw, step))
	preview.emit(_low, _high)
	queue_redraw()

func _set_value(value: float) -> void:
	var step := 1.0 if _bms else 0.1
	if _handle == 0:
		_low = -1.0 if value <= 0 else minf(value, _upper())
	else:
		_high = -1.0 if value >= _end else maxf(value, maxf(step, _low))
