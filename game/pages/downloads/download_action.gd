extends "res://pages/song_select/action.gd"
## A compact primary action, aligned with the title baseline on the artwork.
const Style := preload("res://pages/downloads/style.gd")
var _surface := UI.panel(Style.ACCENT, 12)
var _outline := UI.panel(Color.TRANSPARENT, 12, Color.WHITE, 2)

func _draw() -> void:
	var face := Style.ACCENT.lightened(0.16 * amount)
	if disabled:
		face = Color("373144ee")
	elif is_pressed():
		face = face.darkened(0.14)
	_surface.bg_color = face
	var center := size * 0.5
	if has_focus(true):
		draw_style_box(_outline, Rect2(Vector2.ZERO, size).grow(4))
	draw_style_box(_surface, Rect2(Vector2.ZERO, size))
	if not disabled:
		var sheen := Rect2(Vector2(14, 0.5), Vector2(size.x - 28, 1.5))
		draw_rect(sheen, Color(1, 0.93, 1, 0.32))
	var font := get_theme_font("strong", "Song")
	var label := tr(caption)
	var px := font_size
	var width := font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	var available := size.x - pixels - 45.0
	if width > available:
		px = maxi(16, floori(font_size * available / width))
		width = font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	var x := center.x - (width + pixels + 13) * 0.5
	var ink := Color("301429") if not disabled else (Style.MINT if active else Style.SECONDARY)
	UI.icon(self, glyph, Vector2(x + pixels * 0.5, center.y), pixels, ink)
	draw_string(font, Vector2(x + pixels + 13, center.y + px * 0.34), label,
		HORIZONTAL_ALIGNMENT_LEFT, -1, px, ink)
