extends Control

var values := PackedFloat64Array()
var ink: Color

func _ready() -> void:
	size_flags_horizontal = SIZE_EXPAND_FILL
	mouse_filter = MOUSE_FILTER_IGNORE

func _draw() -> void:
	if values.is_empty() or size.x < 26:
		return
	var width := maxf(12, size.x - 92)
	var low := values[0]
	var high := low
	for v in values:
		low = minf(low, v)
		high = maxf(high, v)
	var mid := (low + high) * 0.5
	var points := PackedVector2Array()
	for i in values.size():
		var u := float(i) / maxi(1, values.size() - 1)
		var v := (values[i] - mid) / maxf(0.05, high - low)
		points.append(Vector2(3 + u * width, size.y * (0.5 - v * 0.72)))
	if points.size() > 1:
		draw_polyline(points, ink, 2.5, true)
		if size.x >= 136:
			draw_string(get_theme_default_font(), Vector2(width + 10, size.y * 0.5 + 7), "%+.2f" % (values[-1] - values[0]),
				HORIZONTAL_ALIGNMENT_RIGHT, 78, 19, ink)
	draw_circle(points[-1], 4.0, ink, true, -1, true)
