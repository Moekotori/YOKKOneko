extends Control
## The two endpoints preview locally while dragging. Only the release starts a search.
signal preview(low: float, high: float)
signal changed(low: float, high: float)

const UI := preload("res://pages/song_select/palette.gd")
const PAD := 16.0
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
var _initial := Vector2.ZERO
var _colors := Gradient.new()

func _ready() -> void:
	_colors.offsets = PackedFloat32Array([0, 0.25, 0.48, 0.68, 1])
	_colors.colors = PackedColorArray([UI.level(1), UI.level(3), UI.level(4.5), UI.level(6), UI.level(8)])
	for event in [focus_entered, focus_exited, mouse_entered, mouse_exited]:
		event.connect(queue_redraw)
	visibility_changed.connect(func() -> void: _pointer = IDLE)

func present(game: String, low: float, high: float) -> void:
	_bms = game == "Bms"
	_low = low
	_high = high
	var scale_end := 40.0 if game in ["Quaver", "Etterna"] else (15.0 if _bms else 10.0)
	_end = maxf(scale_end, ceilf(maxf(low, high)))
	_pointer = IDLE
	queue_redraw()

func ceiling() -> int:
	return int(_end)

func _x(value: float) -> float:
	return PAD + (size.x - 2 * PAD) * clampf(value / _end, 0, 1)

func _value(x: float) -> float:
	return (x - PAD) * _end / (size.x - 2 * PAD)

func _upper() -> float:
	return _end if _high < 0 else _high

func _draw() -> void:
	var y := roundf(size.y * 0.5)
	var start := _x(_low)
	var finish := _x(_upper())
	draw_line(Vector2(PAD, y), Vector2(size.x - PAD, y), Color("444152"), 6.0, true)
	# The gradient stays anchored to the scale as either edge moves.
	for i in _colors.get_point_count() - 1:
		var a := maxf(start, _x(_colors.get_offset(i) * _end))
		var b := minf(finish, _x(_colors.get_offset(i + 1) * _end))
		if b <= a:
			continue
		var ca := _colors.sample(_value(a) / _end)
		var cb := _colors.sample(_value(b) / _end)
		draw_polygon(PackedVector2Array([Vector2(a, y - 3), Vector2(b, y - 3),
			Vector2(b, y + 3), Vector2(a, y + 3)]), PackedColorArray([ca, cb, cb, ca]))
	var steps := 15 if _bms else 10
	for i in range(1, steps):
		draw_circle(Vector2(_x(i * _end / steps), y), 1.6, Color("19172399"), true, -1, true)
	var hot := not disabled and Rect2(Vector2.ZERO, size).has_point(get_local_mouse_position())
	for i: int in [1 - _handle, _handle]:
		var center := Vector2(start if i == 0 else finish, y)
		var active := (_pointer != IDLE or has_focus()) and (i == _handle or (_pointer != IDLE and _panning))
		var color := _colors.sample(_value(center.x) / _end)
		if active or hot:
			draw_circle(center, 18 if active else 15, Color(color, 0.25 if active else 0.13), true, -1, true)
		draw_circle(center, 11.5, Color("1a1925"), true, -1, true)
		draw_circle(center, 10.0, Color.WHITE, true, -1, true)
		draw_circle(center, 5.0, color, true, -1, true)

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
		_panning = _low >= 0 and _high >= 0 and x > a + HIT and x < b - HIT
		_initial = Vector2(_low, _high)
		_anchor = _value(x)
		if not _panning and minf(absf(x - a), absf(x - b)) > HIT:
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
	var raw := _value(x)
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
