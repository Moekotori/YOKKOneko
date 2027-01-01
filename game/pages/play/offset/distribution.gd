extends Control
## Each dot is a tap, on one symmetric early/late axis. Faded dots were not
## included. A dashed line marks the median of a stable measurement.

const Ruler := preload("res://pages/play/offset/ruler.gd")
var _samples: Dictionary
var _result: Dictionary

func display(samples: Dictionary, result: Dictionary) -> void:
	_samples = samples.duplicate()
	_result = result
	queue_redraw()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		queue_redraw()

func _draw() -> void:
	if _samples.is_empty():
		return
	var bound := 60
	for value: int in _samples.values():
		bound = maxi(bound, ceili((absi(value) + 5) / 30.0) * 30)
	var px := (size.x * 0.5 - 44.0) / bound
	var center := size.x * 0.5
	var axis := 177.0
	var ticks := Color("5d6184")
	var font := get_theme_default_font()
	var caption := get_theme_color("font_color", "Caption")
	draw_line(Vector2(44, axis), Vector2(size.x - 44, axis), ticks, 3, true)
	for i in range(-3, 4):
		var ms := roundi(bound * i / 3.0)
		var x := center + ms * px
		draw_line(Vector2(x, 35), Vector2(x, axis + 6), ticks if i == 0 else Color("343852"), 2, true)
		draw_string(font, Vector2(x - 42, axis + 33), str(ms) if ms <= 0 else "+%d" % ms,
				HORIZONTAL_ALIGNMENT_CENTER, 84, 18, caption)
	var occupied: Array[Vector2] = []
	for i: int in _samples:
		var ms: int = _samples[i]
		var at := Vector2(center + ms * px, axis - 12)
		for last in occupied:
			if absf(last.x - at.x) < 17:
				at.y = minf(at.y, last.y - 13)
		occupied.append(at)
		var tone := Ruler.tone(ms)
		if (_result.accepted & (1 << i)) == 0:
			tone = Color("767b95")
		draw_circle(at, 8, Color("121429"), true, -1, true)
		draw_circle(at, 6, tone, true, -1, true)
	if _result.stable:
		var x: float = center + _result.offset * px
		draw_dashed_line(Vector2(x, 8), Vector2(x, axis), Color(Ruler.NEUTRAL, 0.6), 2, 6.0)
		draw_colored_polygon(PackedVector2Array([Vector2(x - 8, 0), Vector2(x + 8, 0), Vector2(x, 11)]), Ruler.NEUTRAL)
	draw_string(font, Vector2(32, 252), tr("offset.early"), HORIZONTAL_ALIGNMENT_LEFT, 225, 19, Ruler.EARLY)
	draw_string(font, Vector2(size.x - 257, 252), tr("offset.late"), HORIZONTAL_ALIGNMENT_RIGHT, 225, 19, Ruler.LATE)
