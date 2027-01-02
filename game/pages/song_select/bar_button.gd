extends "res://pages/song_select/action.gd"
## Shared typography, feedback and glyphs for the two song selection bars.

const ICONS := preload("res://pages/song_select/header_tabs.svg")
const TILES := [
	"library", "favourites", "recent", "trophy", "folder", "download",
	"clock", "star", "volume", "mute", "expand", "shrink",
	"skin", "sliders", "gear", "library_on", "favourites_on", "recent_on",
	"back", "mods", "speed", "timing", "practice", "forward",
]
const CELL := 96
const COLUMNS := 6
const TYPE := preload("res://themes/fonts/semibold.tres")
const BASE := Color("161619")
const PAPER := Color("fafafc")
const DIVIDER := Color("ffffff21")
const GAP := 8.0
const IDLE := Color("a3a4aa")
const TOOL := Color("b5b6bc")
const ACCENT := Color("66d9e9")

func label_width() -> float:
	return ceilf(TYPE.get_string_size(_label(), HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x)

func _label() -> String:
	return tr(caption).to_upper() if kind == "tab" else tr(caption)

func _get_tooltip(_position: Vector2) -> String:
	return "" if disabled else tooltip_text

func _draw_icon(key: String, center: Vector2, ink: Color) -> void:
	var index := TILES.find(key)
	var tile := Rect2(index % COLUMNS * CELL, floori(float(index) / COLUMNS) * CELL, CELL, CELL)
	var extent := Vector2.ONE * pixels
	draw_texture_rect_region(ICONS, Rect2(center - extent * 0.5, extent), tile, ink)

func _draw() -> void:
	var hover := 0.0 if disabled else amount
	var center := size * 0.5
	center.y += 1.5 if is_pressed() else 0.0
	if kind == "brand":
		draw_set_transform(center + Vector2(1, 6 - hover * 5), 0.16 - hover * 0.16)
		draw_texture_rect(NEKO, Rect2(-30, -25, 60, 50), false)
		return
	if kind == "breadcrumb":
		_draw_icon("back", Vector2(22 - 3 * hover, center.y), TOOL.lerp(Color.WHITE, hover))
		return
	var ink := IDLE if kind == "tab" else TOOL
	if active:
		ink = active_color if kind == "metric" else Color.WHITE
		if kind == "tool":
			draw_rect(Rect2(18, 0, size.x - 36, 2), Color("ffffffcc"))
	ink = ink.lerp(Color.WHITE, hover)
	var width := label_width() if caption else 0.0
	var room := size.x - pixels - GAP - 8
	var show_label := width > 0 and room >= width
	var icon := center
	if show_label:
		icon.x = roundf(center.x - (width + GAP) * 0.5)
	_draw_icon(glyph + "_on" if active and kind == "tab" else glyph, icon, ink)
	if show_label:
		var baseline := roundf(center.y + (TYPE.get_ascent(font_size) - TYPE.get_descent(font_size)) * 0.5)
		var start := Vector2(icon.x + pixels * 0.5 + GAP, baseline)
		var text_ink := TOOL.lerp(Color.WHITE, hover) if glyph == "star" else ink
		draw_string(TYPE, start, _label(), HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, text_ink)
