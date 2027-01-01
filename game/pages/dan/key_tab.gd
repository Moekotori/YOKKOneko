extends "res://pages/song_select/action.gd"
## The diagonal highlight and its pointer boundary use the same slope.

var _cap := UI.panel(Color.WHITE, 1)

func _has_point(point: Vector2) -> bool:
	point.x += (point.y - size.y * 0.5) * SLOPE
	return Rect2(Vector2.ZERO, size).has_point(point)

func _draw() -> void:
	var hover := 0.0 if disabled else amount
	var center := size * 0.5
	if hover > 0.0:
		var dx := Vector2(center.y * SLOPE, 0)
		draw_colored_polygon(PackedVector2Array([dx, Vector2(size.x, 0) + dx,
			size - dx, Vector2(0, size.y) - dx]), Color(1, 1, 1, 0.065 * hover))
	var ink := UI.PINK if button_pressed else UI.MUTED.lerp(Color.WHITE, hover)
	if disabled:
		ink.a = 0.45
	var font := get_theme_font("strong", "Song")
	var label := tr(caption)
	var width := font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x
	var x := roundf(center.x - (width + pixels + 10) * 0.5)
	var y := center.y - hover * 1.5
	var icon := Vector2(x + pixels * 0.5, y)
	if glyph in ["four", "seven"]:
		_keyboard(icon, ink)
	else:
		UI.icon(self, glyph, icon, pixels, ink)
	draw_string(font, Vector2(x + pixels + 10, y + font_size * 0.34), label,
		HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, ink)

func _keyboard(center: Vector2, ink: Color) -> void:
	var seven := glyph == "seven"
	_cap.bg_color = ink
	for i in 4:
		var x := center.x - 14.0 + i * 7
		draw_style_box(_cap, Rect2(x, center.y + (1 if seven else -7), 5, 8 if seven else 15))
	if seven:
		for i in 3:
			draw_style_box(_cap, Rect2(center.x - 10 + i * 7, center.y - 9, 5, 8))
