extends Control
## The bridge returns the actual timing boundaries and the grade under the pointer.
signal inspected(error: float)
const UI := preload("res://pages/song_select/palette.gd")
const COLORS := [Color("77f4de"), Color("84caff"), Color("ffcf7d"), Color("caacff"), Color("ff966e")]
const MISS := Color("ff7c9d")
var _rows: Array = []
var _limit := 200.0
var _offset := 0.0
var _plate := UI.panel(Color("0b0e2180"), 16, Color("d4daff14"))
var _pin := UI.panel(Color.WHITE, 3, Color.TRANSPARENT, 0, Color("ffffff50"), 5)

func display(data: Dictionary) -> void:
	_rows = data.rows
	_limit = ceilf(maxf(data.timeout, data.early_miss) * 1.12 / 10.0) * 10
	_offset = clampf(_offset, -_limit, _limit)
	inspected.emit(_offset)
	queue_redraw()

func reset() -> void:
	_offset = 0

func _ready() -> void:
	focus_entered.connect(queue_redraw)
	focus_exited.connect(queue_redraw)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion or event is InputEventScreenDrag or event is InputEventScreenTouch or (
			event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed):
		_offset = snappedf((event.position.x - size.x * 0.5) / (size.x * 0.5 - 24) * _limit, 0.1)
	elif event is InputEventKey and event.pressed and event.keycode in [KEY_LEFT, KEY_RIGHT, KEY_HOME]:
		if event.keycode == KEY_HOME:
			_offset = 0
		else:
			_offset += (-1 if event.keycode == KEY_LEFT else 1) * (0.1 if event.shift_pressed else 1.0)
	else:
		return
	_offset = clampf(_offset, -_limit, _limit)
	inspected.emit(_offset)
	queue_redraw()
	accept_event()

func _draw() -> void:
	var w := size.x - 48
	var center := size.x * 0.5
	var unit := w * 0.5 / _limit
	var font := get_theme_font("body", "Song")
	var tone := UI.LIGHT if has_focus() else UI.MUTED
	draw_style_box(_plate, Rect2(Vector2.ZERO, size))
	var strip := Rect2(24, 43, w, 20)
	draw_rect(strip, Color(MISS, 0.36))
	for i in range(_rows.size() - 1, -1, -1):
		var row: Dictionary = _rows[i]
		var left: float = row.active_early * unit
		var right: float = row.active_late * unit
		draw_rect(Rect2(center - left, strip.position.y, left + right, strip.size.y), COLORS[i])
		draw_rect(Rect2(center - left, strip.position.y, 1.25, strip.size.y), Color("0e102566"))
		if right > 0:
			draw_rect(Rect2(center + right, strip.position.y, 1.25, strip.size.y), Color("0e102566"))
	for i in range(-10, 11):
		var x := center + unit * _limit * i / 10.0
		var height := 11 if i % 5 == 0 else 5
		draw_line(Vector2(x, 71), Vector2(x, 71 + height), Color(tone, 0.75 if i % 5 == 0 else 0.4), 1.25)
	draw_line(Vector2(center, 33), Vector2(center, 82), Color("f5f5ffbc"), 1.5)
	draw_string(font, Vector2(24, 28), tr("judge.early"), HORIZONTAL_ALIGNMENT_LEFT, 200, 18, tone)
	draw_string(font, Vector2(size.x - 224, 28), tr("judge.late"), HORIZONTAL_ALIGNMENT_RIGHT, 200, 18, tone)
	draw_string(font, Vector2(center - 80, 27), "0 ms", HORIZONTAL_ALIGNMENT_CENTER, 160, 17, tone)
	draw_string(font, Vector2(24, 103), "−%d" % int(_limit), HORIZONTAL_ALIGNMENT_LEFT, 120, 17, tone)
	draw_string(font, Vector2(size.x - 144, 103), "+%d" % int(_limit), HORIZONTAL_ALIGNMENT_RIGHT, 120, 17, tone)
	draw_string(font, Vector2(center - 225, 103), tr("judge.probe"), HORIZONTAL_ALIGNMENT_CENTER, 450, 17, tone)
	var target := center + _offset * unit
	draw_style_box(_pin, Rect2(target - 2.5, 35, 5, 36))
	draw_circle(Vector2(target, 35), 5, Color.WHITE, true, -1, true)
