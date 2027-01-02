extends Control
## Faceted spine stretches with the available replay tools.
const LETTERS := preload("res://themes/fonts/bold.tres")
var reveal := 1.0:
	set(value):
		reveal = value
		queue_redraw()
var mode := "REPLAY":
	set(value):
		if value != mode:
			mode = value
			queue_redraw()

func _draw() -> void:
	var w := size.x
	var h := size.y
	var mid := w * 0.5
	var seam := h * 0.58 + (1.0 - reveal) * 36.0
	var blue := Color("008bea")
	var aqua := Color("24e3ec")
	var deep := Color("1752dc")
	draw_polygon(PackedVector2Array([Vector2(0, 7), Vector2(2, 2), Vector2(7, 0),
			Vector2(w, 0), Vector2(w, seam - 12), Vector2(mid, seam), Vector2(0, seam - 12)]),
			PackedColorArray([blue, blue, blue, blue, aqua, aqua, aqua]))
	draw_polygon(PackedVector2Array([Vector2(0, seam - 12), Vector2(mid, seam), Vector2(w, seam - 12),
			Vector2(w, h), Vector2(7, h), Vector2(2, h - 2), Vector2(0, h - 7)]),
			PackedColorArray([aqua, aqua, aqua, deep, deep, deep, deep]))
	draw_colored_polygon(PackedVector2Array([Vector2(0, seam - 12), Vector2(mid, seam),
			Vector2(mid, h - 44), Vector2(0, h - 32)]), Color("0056dd63"))
	draw_colored_polygon(PackedVector2Array([Vector2(w, seam - 12), Vector2(mid, seam),
			Vector2(mid, h - 44), Vector2(w, h - 32)]), Color("fbffff32"))
	draw_colored_polygon(PackedVector2Array([Vector2(w, seam - 12), Vector2(0, seam - 36),
			Vector2(0, seam - 80), Vector2(w, seam - 56)]), Color("ffffff16"))
	var hub := Vector2(mid, (seam + h - 44) * 0.5)
	var ink := Color("ffffffdb")
	draw_arc(hub, 13, -PI * 0.5, PI * 1.27, 48, ink, 2.2, true)
	draw_colored_polygon(PackedVector2Array([hub + Vector2(-5, -13), hub + Vector2(2, -18),
			hub + Vector2(2, -8)]), ink)
	draw_colored_polygon(PackedVector2Array([hub + Vector2(-3, -6), hub + Vector2(6, 0),
			hub + Vector2(-3, 6)]), ink)
	for i in [-1, 0, 1]:
		draw_circle(Vector2(mid + i * 7, 18), 1.35, Color.WHITE, true, -1, true)
		draw_line(Vector2(mid - 5 + i * 5, h - 14), Vector2(mid + i * 5, h - 23), Color.WHITE, 2, true)
	draw_set_transform(Vector2(mid, 28 + 14 * (1.0 - reveal)), PI * 0.5)
	var spacing := minf(15, (seam - 42) / mode.length())
	for i in mode.length():
		draw_string(LETTERS, Vector2(i * spacing, 4), mode[i], HORIZONTAL_ALIGNMENT_CENTER,
				spacing, 12, Color.WHITE)
