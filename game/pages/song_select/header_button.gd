extends "res://pages/song_select/action.gd"
## Header controls share the same quiet ink and light up on focus or hover.

const TABS := preload("res://pages/song_select/header_tabs.svg")
const TILES := {"library": 0, "favourites": 1, "recent": 2, "collections": 3}
const TYPE := preload("res://themes/fonts/semibold.tres")
const GAP := 8.0
const IDLE := Color("a3a4aa")
const TOOL := Color("b5b6bc")
const ACCENT := Color("66d9e9")

func label_width() -> float:
	return ceilf(TYPE.get_string_size(_label(), HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x)

func _label() -> String:
	return tr(caption).to_upper() if kind == "tab" else tr(caption)

func _draw() -> void:
	var hover := 0.0 if disabled else amount
	var center := size * 0.5
	center.y += 1.5 if is_pressed() else 0.0
	if kind == "brand":
		draw_set_transform(center + Vector2(1, 6 - hover * 5), 0.16 - hover * 0.16)
		draw_texture_rect(NEKO, Rect2(-30, -25, 60, 50), false)
		return
	if kind == "breadcrumb":
		UI.icon(self, "back", Vector2(22 - 3 * hover, center.y), 20, TOOL.lerp(Color.WHITE, hover))
		return
	var ink := IDLE if kind == "tab" else TOOL
	if active:
		ink = Color.WHITE if kind == "tab" else active_color
	ink = ink.lerp(Color.WHITE, hover)
	var width := label_width() if caption else 0.0
	var room := size.x - pixels - GAP - 8
	var show_label := width > 0 and room >= width
	var icon := center
	if show_label:
		icon.x = roundf(center.x - (width + GAP) * 0.5)
	if TILES.has(glyph):
		var tile := Rect2(TILES[glyph] * 96, 0, 96, 96)
		var extent := Vector2.ONE * pixels
		draw_texture_rect_region(TABS, Rect2(icon - extent * 0.5, extent), tile, ink)
	else:
		UI.icon(self, glyph, icon, pixels, ink)
	if show_label:
		var baseline := roundf(center.y + (TYPE.get_ascent(font_size) - TYPE.get_descent(font_size)) * 0.5)
		var start := Vector2(icon.x + pixels * 0.5 + GAP, baseline)
		var text_ink := TOOL.lerp(Color.WHITE, hover) if glyph == "star" else ink
		draw_string(TYPE, start, _label(), HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, text_ink)
