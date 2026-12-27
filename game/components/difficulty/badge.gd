extends RefCounted

const Colors := preload("res://themes/difficulty_colors.gd")
const ATLAS := preload("res://components/difficulty/badge.svg")
const PLATE := Rect2(0, 0, 400, 144)
const STAR := Rect2(0, 144, 400, 144)

static func paint(node: Control, rect: Rect2, stars: float, caption: String, selected: bool) -> void:
	var ink := Colors.ink(stars) if selected else Colors.accent(stars)
	if selected:
		node.draw_texture_rect_region(ATLAS, rect, PLATE, Colors.fill(stars))
	node.draw_texture_rect_region(ATLAS, rect, STAR, ink)
	var font := node.get_theme_font("strong", "Song")
	var px := roundi((22 if caption.length() <= 4 else 20) * rect.size.y / 36.0)
	var baseline := rect.get_center().y + 0.35 * px
	node.draw_string(font, Vector2(rect.position.x + rect.size.x * 0.34, baseline),
		caption, HORIZONTAL_ALIGNMENT_CENTER, rect.size.x * 0.56, px, ink)
