extends Control
## Registration marks around the scaled preview, outside the playable image.
var _canvas := Rect2()

func fit(bounds: Rect2) -> void:
	_canvas = bounds
	queue_redraw()

func _draw() -> void:
	if not _canvas.has_area():
		return
	var accent := get_theme_color("accent", "HudEditor")
	var frame := _canvas.grow(7)
	for x in [-1, 1]:
		for y in [-1, 1]:
			var corner := frame.get_center() + frame.size * Vector2(x, y) * 0.5
			draw_polyline([corner - Vector2(x * 14, 0), corner, corner - Vector2(0, y * 14)],
				Color(accent, 0.6), 1.6, true)
	for side in [-1, 1]:
		var edge := _canvas.get_center() + Vector2(0, side * frame.size.y / 2)
		_ticks(edge, Vector2.RIGHT, _canvas.size.x, side, 40, accent)
		edge = _canvas.get_center() + Vector2(side * frame.size.x / 2, 0)
		_ticks(edge, Vector2.DOWN, _canvas.size.y, side, 20, accent)

func _ticks(center: Vector2, axis: Vector2, span: float, side: int, count: int, tint: Color) -> void:
	var normal := Vector2(axis.y, axis.x) * side
	for i in range(1, count):
		var point := center + axis * span * (float(i) / count - 0.5)
		var major := i % 5 == 0
		var color := Color(tint, 0.8) if i * 2 == count else Color(1, 1, 1, 0.28 if major else 0.12)
		draw_line(point, point + normal * (7 if major else 3), color, 1.3, true)
