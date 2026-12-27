extends "res://pages/song_select/action.gd"
## Draw shelf tabs, the open collection and the two chart settings.

const TABS := preload("res://pages/song_select/header_tabs.svg")
const TILES := {"library": 0, "favourites": 1, "recent": 2, "collections": 3}
const GAP := 10.0

func _has_point(point: Vector2) -> bool:
	if kind == "tab":
		point.x += (point.y - size.y * 0.5) * SLOPE
	return Rect2(Vector2.ZERO, size).has_point(point)

func _draw() -> void:
	var hover := 0.0 if disabled else amount
	var center := size * 0.5
	var y := center.y + (2.0 if is_pressed() else 0.0)
	var color := UI.MUTED.lerp(Color.WHITE, hover)
	if kind == "tab":
		var tile := Rect2(TILES[glyph] * 96, 96 if active else 0, 96, 96)
		var extent := Vector2.ONE * (pixels + 2 * hover)
		draw_texture_rect_region(TABS, Rect2(Vector2(center.x, y) - extent * 0.5, extent), tile,
				UI.PINK if active else color)
		return
	if hover > 0:
		draw_style_box(_over, Rect2(Vector2.ZERO, size).grow(-5))
	if kind == "breadcrumb":
		UI.icon(self, "back", Vector2(22 - 3 * hover, y), 21, UI.PINK)
		return
	var label := tr(caption)
	var font := get_theme_font("body", "Song")
	var width := font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x
	var group := width + pixels + (GAP if label else 0.0)
	var x := roundf(center.x - group * 0.5)
	var icon := Vector2(x + pixels * 0.5, y)
	UI.icon(self, glyph, icon, pixels + 2 * hover, active_color if active else color)
	if label:
		var ink := Color("c9ccdf").lerp(Color.WHITE, hover)
		if active:
			ink = active_color.lerp(Color.WHITE, 0.22 + 0.24 * hover)
		draw_string(font, Vector2(x + pixels + GAP, y + font_size * 0.35), label,
			HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, ink)
