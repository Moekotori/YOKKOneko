extends Control
## The bridge returns the actual timing boundaries and the grade under the pointer.
signal inspected(error: float)
const UI := preload("res://pages/song_select/palette.gd")
const COLORS := [Color("80e9bb"), Color("e3e4eb"), Color("ffcf7d"), Color("caacff"), Color("ff966e")]
const MISS := Color("ff7c9d")
var limit := 200.0
var _rows: Array = []
var _offset := 0.0
var _plate := UI.panel(Color("171719"), 6)
var _block := UI.panel(Color.WHITE, 2)
var _pin := UI.panel(Color.WHITE, 2, Color.TRANSPARENT, 0, Color("00000090"), 4)
var _grade := ""

static func ms(value: float) -> String:
	return String.num(value, 4).trim_suffix(".0")

func show_grade(grade: String, color: Color) -> void:
	_grade = grade
	var sign_text := "+" if _offset > 0 else ""
	$Readout.text = "%s%.1f ms   ·   %s" % [sign_text, _offset, grade]
	$Readout.add_theme_color_override("font_color", color)

func display(data: Dictionary) -> void:
	_rows = data.rows
	limit = ceilf(maxf(data.timeout, data.early_miss) * 1.12 / 10.0) * 10
	_offset = clampf(_offset, -limit, limit)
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
		_offset = snappedf((event.position.x - size.x * 0.5) / (size.x * 0.5 - 24) * limit, 0.1)
	elif event is InputEventKey and event.pressed and event.keycode in [KEY_LEFT, KEY_RIGHT, KEY_HOME]:
		if event.keycode == KEY_HOME:
			_offset = 0
		else:
			_offset += (-1 if event.keycode == KEY_LEFT else 1) * (0.1 if event.shift_pressed else 1.0)
	else:
		return
	_offset = clampf(_offset, -limit, limit)
	inspected.emit(_offset)
	queue_redraw()
	accept_event()

func _draw() -> void:
	var w := size.x - 48
	var center := size.x * 0.5
	var unit := w * 0.5 / limit
	var font := preload("res://pages/song_select/bar_type.tres")
	var tone := Color("e2e4e6") if has_focus() else Color("a8abb2")
	draw_style_box(_plate, Rect2(Vector2.ZERO, size))
	var mid := size.y * 0.45
	var fast := 0.0
	var late := 0.0
	for i in _rows.size():
		var row: Dictionary = _rows[i]
		var left: float = row.active_early * unit
		var right: float = row.active_late * unit
		var active: bool = _grade == row.grade
		var height := 26.0 if active else 19.0
		var tint := Color(COLORS[i], 1.0 if active else 0.85)
		if i == 0:
			_segment(center - left, center + right, mid, height, tint)
		else:
			_segment(center - left, center - fast, mid, height, tint)
			_segment(center + late, center + right, mid, height, tint)
		fast = maxf(left, fast)
		late = maxf(right, late)
	_segment(24, center - fast, mid, 12, Color(MISS, 0.36))
	_segment(center + late, size.x - 24, mid, 12, Color(MISS, 0.36))
	for i in range(-20, 21):
		var x := center + w * i / 40.0
		var height := 10 if i % 5 == 0 else 5
		draw_line(Vector2(x, mid + 22), Vector2(x, mid + 22 + height), Color(tone, 0.72 if i % 5 == 0 else 0.3), 1.25)
	draw_string(font, Vector2(24, 29), tr("judge.early"), HORIZONTAL_ALIGNMENT_LEFT, 140, 18, tone)
	draw_string(font, Vector2(size.x - 164, 29), tr("judge.late"), HORIZONTAL_ALIGNMENT_RIGHT, 140, 18, tone)
	var baseline := size.y - 15
	draw_string(font, Vector2(24, baseline), "−%d" % int(limit), HORIZONTAL_ALIGNMENT_LEFT, 120, 17, tone)
	draw_string(font, Vector2(size.x - 144, baseline), "+%d" % int(limit), HORIZONTAL_ALIGNMENT_RIGHT, 120, 17, tone)
	draw_string(font, Vector2(center - 225, baseline), tr("judge.probe"), HORIZONTAL_ALIGNMENT_CENTER, 450, 16, tone)
	draw_line(Vector2(center, mid - 16), Vector2(center, mid + 32), Color("ffffff94"), 1.5)
	var target := center + _offset * unit
	draw_style_box(_pin, Rect2(target - 2, mid - 17, 4, 36))
	draw_circle(Vector2(target, mid - 17), 4.5, Color.WHITE, true, -1, true)

func _segment(start: float, end: float, mid: float, height: float, tint: Color) -> void:
	if end <= start:
		return
	var gap := minf(1.5, (end - start) * 0.1)
	_block.bg_color = tint
	draw_style_box(_block, Rect2(start + gap, mid - height / 2, end - start - 2 * gap, height))
