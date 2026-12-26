extends "res://pages/song_select/action.gd"
## A compact primary action, aligned with the title baseline on the artwork.
const Style := preload("res://pages/downloads/style.gd")
var _surface := UI.panel(Style.ACCENT, 9)
var _outline := UI.panel(Color.TRANSPARENT, 12, Color.WHITE, 2)

func _draw() -> void:
	var face := Style.ACCENT.lightened(0.16 * amount)
	if disabled:
		face = Color("79606e")
	elif is_pressed():
		face = face.darkened(0.14)
	_surface.bg_color = face
	var center := size * 0.5
	if has_focus(true):
		draw_style_box(_outline, Rect2(Vector2.ZERO, size).grow(4))
	draw_style_box(_surface, Rect2(Vector2.ZERO, size))
	var font := get_theme_font("strong", "Song")
	var label := tr(caption)
	var width := font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x
	var x := center.x - (width + pixels + 13) * 0.5
	var ink := Color("2b1c2a")
	UI.icon(self, glyph, Vector2(x + pixels * 0.5, center.y), pixels, ink)
	draw_string(font, Vector2(x + pixels + 13, center.y + font_size * 0.34), label,
		HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, ink)
