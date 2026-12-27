extends Button

const UI := preload("res://pages/song_select/palette.gd")
@export var glyph := "":
	set(value):
		glyph = value
		queue_redraw()

func _draw() -> void:
	var center := size * 0.5
	var ink := UI.LIGHT if not is_hovered() else Color.WHITE
	if glyph in ["previous", "next"]:
		var side := 1.0 if glyph == "next" else -1.0
		draw_set_transform(center, 0, Vector2(side, 1))
		draw_colored_polygon(PackedVector2Array([Vector2(-9, -10), Vector2(5, 0), Vector2(-9, 10)]), ink)
		draw_line(Vector2(8, -10), Vector2(8, 10), ink, 3, true)
	elif glyph == "fold":
		draw_polyline(PackedVector2Array([center + Vector2(-8,-4), center + Vector2(0,4),
			center + Vector2(8,-4)]), ink, 3, true)
	else:
		UI.icon(self, glyph, center, 24, UI.PINK if glyph == "play" else ink)
