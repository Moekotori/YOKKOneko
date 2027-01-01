extends Control
## Local artwork for the rule header. Clip the grooves to the sidebar.
const CAT := preload("res://pages/song_select/neko.svg")

func _draw() -> void:
	draw_set_transform(Vector2(size.x - 64, 41), 0, Vector2(0.8, 0.8))
	var hub := Vector2.ZERO
	draw_circle(hub + Vector2(0, 6), 105, Color("0c0b2444"), true, -1, true)
	draw_circle(hub, 103, Color("1a1732"), true, -1, true)
	draw_circle(hub, 103, Color("ce9dff66"), false, 1.5, true)
	for r in range(53, 101, 5):
		draw_circle(hub, r, Color("988bef30"), false, 1.4, true)
	for angle: float in [2.52, 5.66]:
		for i in 9:
			var radius := 55.0 + 5 * i
			draw_arc(hub, radius, angle, angle + 0.42, 18, Color("cca3ff42"), 4, true)
			draw_arc(hub, radius, angle + 0.51, angle + 0.59, 8, Color("ffbadd57"), 4, true)
	draw_circle(hub, 48, Color("f78db2"), true, -1, true)
	draw_circle(hub, 41, Color("33203e"), true, -1, true)
	draw_texture_rect(CAT, Rect2(hub - Vector2(29, 25), Vector2(58, 48)), false)
	_star(hub + Vector2(-119, 5), 11, Color("ffb9d5"))
	_star(hub + Vector2(-135, 23), 5, Color("d4b8ff"))
	_star(hub + Vector2(-81, 74), 8, Color("8af3df"))
	_star(hub + Vector2(44, 98), 5, Color("dbcbff"))

func _star(at: Vector2, radius: float, color: Color) -> void:
	var points := PackedVector2Array()
	for i in 8:
		points.append(at + Vector2.from_angle(i * PI / 4) * radius * (1 if i % 2 == 0 else 0.34))
	draw_colored_polygon(points, color)
