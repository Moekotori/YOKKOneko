extends Control
## Physical measurements keep their own units. The outline normalises each
## spoke against a fixed reference, so switching songs remains meaningful.

const NAMES := ["ln.ratio", "ln.held", "ln.overlap", "ln.length", "ln.density", "ln.release"]
const MINT := Color("77f1d5")
var _values := PackedFloat32Array()
var _labels := PackedStringArray()
@onready var _shape_in := preload("res://components/motion/reveal.gd").new(self, queue_redraw)

func present(data: Dictionary) -> void:
	_values = PackedFloat32Array([data.ratio, float(data.held) / data.lanes, data.overlap,
		minf(data.p90 / 2000.0, 1.0), minf(data.tails / 16.0, 1.0), float(data.chord) / data.lanes])
	_labels = PackedStringArray(["%.1f%%" % (data.ratio * 100), "%dK" % data.held, "%.1f%%" % (data.overlap * 100),
		"%.2f s" % (data.p90 / 1000.0), "%d/s" % data.tails, "%dK" % data.chord])
	_shape_in.play(0.32, 0.28)
	queue_redraw()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		queue_redraw()

func _draw() -> void:
	if _values.is_empty():
		return
	var font := get_theme_font("body", "Song")
	var center := size * 0.5
	var r := minf(110, minf(size.x * 0.26, size.y * 0.28))
	var shape := PackedVector2Array()
	var color := Color("c0cafe2a")
	for layer in range(1, 5):
		var ring := PackedVector2Array()
		for i in 7:
			ring.append(center + Vector2.UP.rotated(i * TAU / 6.0) * r * layer / 4.0)
		draw_polyline(ring, color, 1.5, true)
	for i in 6:
		var axis := Vector2.UP.rotated(i * TAU / 6.0)
		draw_line(center, center + axis * r, color, 1.4, true)
		shape.append(center + axis * r * _values[i] * _shape_in.amount)
		var at := center + axis * (r + 45.0) - Vector2(62, 0)
		draw_string(font, at, tr(NAMES[i]), HORIZONTAL_ALIGNMENT_CENTER, 124, 17, Color("b7b6ca"))
		draw_string(font, at + Vector2(0, 26), _labels[i], HORIZONTAL_ALIGNMENT_CENTER, 124, 21, Color.WHITE)
	if not Geometry2D.triangulate_polygon(shape).is_empty():
		draw_colored_polygon(shape, Color("77f1d53e"))
	shape.append(shape[0])
	draw_polyline(shape, MINT, 2.5, true)
	for at in shape:
		draw_circle(at, 4, MINT, true, -1, true)
