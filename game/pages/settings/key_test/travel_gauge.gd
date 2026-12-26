extends Control

var _depth := -1
var _actuation := -1
var _peak := -1

func set_actuation(value: int) -> void:
	_actuation = value
	queue_redraw()

func display(depth: int, actuation: int, peak: int) -> void:
	_depth = depth
	_actuation = actuation
	_peak = peak
	queue_redraw()

func _draw() -> void:
	var x := 25.0
	var y := roundf(size.y * 0.5) - 16.0
	var scale_mm := (size.x - x * 2) / 350.0
	var font := get_theme_default_font()
	draw_line(Vector2(x, y), Vector2(size.x - x, y), Color("d2e1ff"), 30)
	if _depth > 0:
		draw_line(Vector2(x, y), Vector2(x + _depth * scale_mm, y), Color("335fef"), 30)
	for i in 36:
		var px := x + i * 10 * scale_mm
		var major := i % 5 == 0
		draw_line(Vector2(px, y + 17), Vector2(px, y + (30 if major else 23)), Color("849dcc"), 2)
		if major:
			draw_string(font, Vector2(px - 25, y + 52), "%.1f" % (i * 0.1),
				HORIZONTAL_ALIGNMENT_CENTER, 50, 17, Color("435f96"))
	if _peak >= 0:
		var peak_x := x + _peak * scale_mm
		draw_line(Vector2(peak_x, y - 20), Vector2(peak_x, y + 15), Color("008b76"), 4)
	if _actuation > 0:
		var at := x + _actuation * scale_mm
		draw_line(Vector2(at, y - 21), Vector2(at, y + 15), Color("ee437d"), 4)
		draw_circle(Vector2(at, y - 22), 6, Color("ee437d"))
