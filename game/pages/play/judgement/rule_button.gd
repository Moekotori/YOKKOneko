extends "res://pages/song_select/action.gd"
## Compact tabs, segmented choices and footer commands share keyboard and pointer feedback.
const TYPE := preload("res://pages/song_select/bar_type.tres")
const MUTED := Color("abadb4")
var _face := UI.panel(Color.TRANSPARENT, 5)
var _key := UI.panel(Color("101113"), 4, Color("53555a"))
@onready var _selection := Response.new(self) if kind == "tab" else null

func select_tab(selected: bool, animate: bool) -> void:
	active = selected
	_selection.move(float(selected), 0.17, animate)

func _draw() -> void:
	var primary := kind == "apply"
	var hover := 0.0 if disabled else maxf(amount, float(has_focus(true)))
	var center := size * 0.5 + Vector2.DOWN * pressure
	var ink := MUTED.lerp(Color.WHITE, hover)
	if primary:
		draw_rect(Rect2(Vector2.ZERO, size), Color("f2f2f3").lerp(Color("d7d7da"), hover))
		ink = Color("17181b")
	elif _selection:
		ink = MUTED.lerp(Color.WHITE, lerpf(0.55 * hover, 1.0, _selection.amount))
		if has_focus(true):
			_face.bg_color = Color(1, 1, 1, 0.06)
			draw_style_box(_face, Rect2(Vector2.ZERO, size).grow(-5))
	elif kind == "choice" and active:
		ink = Color.WHITE
		_face.bg_color = Color("3b3b40").lerp(Color("47474c"), hover)
		draw_style_box(_face, Rect2(Vector2.ZERO, size).grow(-4))
	elif hover > 0:
		_face.bg_color = Color(1, 1, 1, hover * 0.06)
		draw_style_box(_face, Rect2(Vector2.ZERO, size).grow(-5))
	if disabled:
		ink.a = 0.48
	var label := tr(caption) if caption else ""
	var width := TYPE.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x
	var icon_width := pixels + (9 if label else 0) if glyph else 0
	var x := center.x - (width + icon_width) * 0.5
	if kind == "cancel":
		var at := Vector2(x - 31, center.y - 13)
		draw_style_box(_key, Rect2(at, Vector2(50, 26)))
		draw_string(TYPE, at + Vector2(0, 18), "ESC", HORIZONTAL_ALIGNMENT_CENTER, 50, 14, ink)
		x += 31
	if glyph:
		UI.icon(self, glyph, Vector2(x + pixels * 0.5, center.y), pixels, ink)
		x += icon_width
	var baseline := roundf(center.y + (TYPE.get_ascent(font_size) - TYPE.get_descent(font_size)) * 0.5)
	draw_string(TYPE, Vector2(roundf(x), baseline), label, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, ink)
