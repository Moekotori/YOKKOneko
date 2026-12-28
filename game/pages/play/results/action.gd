extends Button
## Keep the symbol and translated label together. The button theme reserves
## the icon and its gap on the left, including for two-line retry shortcuts.

const UI := preload("res://pages/song_select/palette.gd")
@export_enum("back", "layout", "chart", "retry", "play", "sliders") var symbol := "back"

func _draw() -> void:
	var style := get_theme_stylebox("normal")
	var width := get_theme_font("font").get_multiline_string_size(tr(text),
			HORIZONTAL_ALIGNMENT_LEFT, -1, get_theme_font_size("font_size")).x
	var reserved := style.content_margin_left - style.content_margin_right
	var icon_size := reserved - get_theme_constant("h_separation")
	var left := maxf(style.content_margin_right, (size.x - width - reserved) * 0.5)
	var center := Vector2(left + icon_size * 0.5, size.y * 0.5)
	var color := get_theme_color("font_color")
	if symbol == "layout":
		for corner in [Vector2(-1, -1), Vector2(1, -1), Vector2(-1, 1), Vector2(1, 1)]:
			draw_rect(Rect2(center + corner * 6 - Vector2(3.6, 3.6), Vector2(7.2, 7.2)), color, false, 2, true)
	elif symbol == "retry":
		draw_arc(center, 9.5, -2.48, 3.04, 36, color, 2.4, true)
		var start := center + Vector2(-8.5, -5)
		draw_polyline(PackedVector2Array([start + Vector2(0, -7), start, start + Vector2(7, 0)]), color, 2.4, true)
	else:
		UI.icon(self, symbol, center, icon_size, color)
