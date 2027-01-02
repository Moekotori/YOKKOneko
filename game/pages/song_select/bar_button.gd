extends "res://pages/song_select/action.gd"
## Shared typography, feedback and glyphs for the two song selection bars.

const ICONS := preload("res://pages/song_select/header_tabs.svg")
const TILES := [
	"library", "favourites", "recent", "trophy", "folder", "download",
	"clock", "star", "volume", "mute", "expand", "shrink",
	"skin", "sliders", "gear", "library_on", "favourites_on", "recent_on",
	"back", "mods", "speed", "timing", "practice", "forward",
	"artwork",
]
const CELL := 96
const COLUMNS := 6
const TYPE := preload("res://pages/song_select/bar_type.tres")
const BASE := Color("161619")
const PAPER := Color("fafafc")
const DIVIDER := Color("ffffff21")
const GAP := 8.0
const IDLE := Color("a3a4aa")
const TOOL := Color("b5b6bc")
const ACCENT := Color("66d9e9")

func _init() -> void:
	_over.set_corner_radius_all(7)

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
	if hover > 0.0 and size.x > 12 and size.y > 6:
		var strength := 0.12 if is_pressed() else 0.065
		_over.bg_color = Color(ACCENT, strength * hover)
		var height := minf(size.y - 6, 46)
		draw_style_box(_over, Rect2(4, center.y - height * 0.5, size.x - 8, height))
	center.y += 1.5 if is_pressed() else 0.0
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
		draw_string(TYPE, start, _label(), HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, ink)
