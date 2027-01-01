extends Control
## The same record sleeve carries a different symbol for each recovery action.
const Style := preload("res://pages/downloads/style.gd")
const NEKO := preload("res://pages/song_select/neko.svg")
var _glyph := "search"
var _sleeve := Style.UI.panel(Color("353146"), 11, Color("827997"), 2)

func present(glyph: String) -> void:
	_glyph = glyph
	queue_redraw()

func _draw() -> void:
	var ink := Style.WARNING if _glyph == "pulse" else Style.ACCENT
	var center := size * 0.5
	draw_set_transform(center)
	draw_line(Vector2(-83, 62), Vector2(83, 62), Color("8279976b"), 2, true)
	Style.UI.icon(self, "spark", Vector2(-85, -25), 18, Color(ink, 0.69))
	Style.UI.icon(self, "spark", Vector2(66, -58), 12, Style.SECONDARY)
	Style.UI.icon(self, "note", Vector2(89, 7), 19, Style.DIM)
	var disc := Vector2(21, -13)
	draw_circle(disc, 47, Color("201e30"), true, -1, true)
	draw_circle(disc, 47, Color("827997"), false, 2, true)
	for ring in 5:
		var radius := 24 + ring * 4
		draw_circle(disc, radius, Color("4b465f"), false, 1, true)
		draw_arc(disc, radius, -1.46, -0.66, 18, Color("9f94b6"), 1.5, true)
	draw_circle(disc, 18, Color(ink, 0.8), true, -1, true)
	draw_circle(disc, 4, Style.BASE, true, -1, true)
	draw_set_transform(center + Vector2(-23, -25), -0.14)
	draw_texture_rect(NEKO, Rect2(-42, -35, 84, 70), false)
	draw_set_transform(center)
	draw_style_box(_sleeve, Rect2(-68, -1, 136, 63))
	Style.UI.icon(self, _glyph, Vector2(0, 31), 33, Style.TEXT)
	for x in [-43, -5]:
		draw_circle(Vector2(x, 2), 8, Style.ACCENT, true, -1, true)
		draw_arc(Vector2(x, 2), 8, 0, PI, 16, Color("c55c89"), 1.5, true)
