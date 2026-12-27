extends Control
## A small printed record replaces missing artwork. No textures or per-frame work.
const LABELS := ["d78097", "88b1df", "b296e3", "e9ad76", "66c3b9", "e488bb"]
var _ink := Color.WHITE
var _caption := ""

func present(title: String, tag: String) -> void:
	_ink = Color(LABELS[title.hash() % LABELS.size()])
	_caption = tag if tag else title.strip_edges().left(1).to_upper()
	queue_redraw()

func _draw() -> void:
	if _caption.is_empty() or size.x < 1 or size.y < 1:
		return
	var center := (size * 0.5).round()
	var r := minf(size.y * 0.455, size.x * 0.45)
	draw_circle(center + Vector2(1, 3), r + 1, Color("0a08144d"), true, -1, true)
	draw_circle(center, r, Color("161420"), true, -1, true)
	draw_circle(center, r, Color(_ink, 0.4), false, 1, true)
	for i in 5:
		var groove := r * (0.58 + i * 0.085)
		draw_circle(center, groove, Color(_ink, 0.18), false, 1.0, true)
		for angle in [-1.3, PI - 1.3]:
			draw_arc(center, groove, angle, angle + 0.74, 16, Color(_ink, 0.27), 1.6, true)
	draw_circle(center, r * 0.48, _ink, true, -1, true)
	var font := get_theme_font("strong", "Song")
	var pixels := roundi(r * 0.56)
	var width := r * 0.86
	var measured := font.get_string_size(_caption, HORIZONTAL_ALIGNMENT_LEFT, -1, pixels).x
	if measured > width:
		pixels = maxi(1, floori(pixels * width / measured))
	var baseline := (font.get_ascent(pixels) - font.get_descent(pixels)) * 0.5
	draw_string(font, center + Vector2(-width * 0.5, baseline), _caption, HORIZONTAL_ALIGNMENT_CENTER,
		width, pixels, Color("20182a"))
