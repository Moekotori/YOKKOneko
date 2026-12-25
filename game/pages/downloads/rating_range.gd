extends Control

signal preview(low: float, high: float)
signal changed(low: float, high: float)
const UI := preload("res://pages/song_select/palette.gd")
const PAD := 15.0
const TRACK_Y := 19.0
var disabled := false
var _bms := false
var _low := -1.0
var _high := -1.0
var _end := 10.0
var _handle := 0
var _dragging := false

func _ready() -> void:
	focus_entered.connect(queue_redraw)
	focus_exited.connect(queue_redraw)
	visibility_changed.connect(func() -> void: _dragging = false)

func present(bms: bool, low: float, high: float) -> void:
	_bms = bms
	_low = low
	_high = high
	_end = maxf(15.0 if bms else 10.0, ceilf(maxf(low, high)))
	_dragging = false
	queue_redraw()

func _x(value: float) -> float:
	return PAD + (size.x - 2 * PAD) * clampf(value / _end, 0, 1)

func _upper() -> float:
	return _end if _high < 0 else _high

func _draw() -> void:
	var start := _x(_low)
	var finish := _x(_upper())
	var y := TRACK_Y
	draw_line(Vector2(PAD, y), Vector2(size.x - PAD, y), Color("393e5b"), 7.0, true)
	var divisions := 5
	for i in divisions:
		var a := maxf(start, _x(i * _end / divisions))
		var b := minf(finish, _x((i + 1) * _end / divisions))
		if a < b:
			draw_line(Vector2(a, y), Vector2(b, y), UI.level(1.4 + 1.5 * i), 7.0, true)
	var font := get_theme_font("body", "Song")
	for i in divisions + 1:
		var v := i * _end / divisions
		var px := _x(v)
		draw_circle(Vector2(px, y), 2.0, Color("12142b9c"), true, -1, true)
		var label := String.num(v, 1).trim_suffix(".0") + ("+" if i == divisions else "")
		draw_string(font, Vector2(px - 24, 51), label, HORIZONTAL_ALIGNMENT_CENTER, 48, 16, UI.MUTED)
	for i in 2:
		var center := Vector2(start if i == 0 else finish, y)
		var active := (_dragging or has_focus()) and _handle == i
		var color := Color("82daf3") if _bms else UI.PINK
		draw_circle(center, 15.0 if active else 12.0, Color(color, 0.27 if active else 0.12), true, -1, true)
		draw_circle(center, 10.0, Color.WHITE, true, -1, true)
		draw_circle(center, 5.0, color if active else Color("222442"), true, -1, true)

func _gui_input(event: InputEvent) -> void:
	if disabled:
		return
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if event.pressed:
			grab_focus()
			var mid := (_x(_low) + _x(_upper())) * 0.5
			_handle = 0 if event.position.x < mid else 1
			_dragging = true
			if absf(event.position.x - _x(_low if _handle == 0 else _upper())) > 11:
				_move(event.position.x)
		elif _dragging:
			_dragging = false
			changed.emit(_low, _high)
		queue_redraw()
		accept_event()
	elif event is InputEventMouseMotion and _dragging:
		_move(event.position.x)
		accept_event()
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
		accept_event()

func _move(x: float) -> void:
	var raw := (x - PAD) / (size.x - 2 * PAD) * _end
	if is_equal_approx(maxf(0, _low), _upper()):
		_handle = 0 if raw < _upper() else 1
	_set_value(snappedf(raw, 1.0 if _bms else 0.1))

func _set_value(value: float) -> void:
	var step := 1.0 if _bms else 0.1
	if _handle == 0:
		_low = -1.0 if value <= 0 else minf(value, _upper())
	else:
		_high = -1.0 if value >= _end else maxf(value, maxf(step, _low))
	preview.emit(_low, _high)
	queue_redraw()
