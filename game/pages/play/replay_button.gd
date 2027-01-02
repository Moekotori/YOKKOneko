extends Button

const UI := preload("res://pages/song_select/palette.gd")
const Response := preload("res://components/motion/response.gd")
@onready var _hover := Response.new(self)
@export var glyph := "":
	set(value):
		glyph = value
		queue_redraw()

func _ready() -> void:
	mouse_entered.connect(_hover.move.bind(1.0, 0.12))
	mouse_exited.connect(_hover.move.bind(0.0, 0.16))

func _draw() -> void:
	var center := size * 0.5
	var ink := Color("c7ccd7").lerp(Color("68ebff"), _hover.amount)
	match glyph:
		"previous", "next":
			draw_set_transform(center, 0, Vector2(-1 if glyph == "previous" else 1, 1))
			UI.icon(self, "skip", Vector2(2 * _hover.amount, 0), 21, ink)
			draw_line(Vector2(-center.x, -10), Vector2(-center.x, 10), Color("ffffff24"), 1)
		"speed":
			UI.icon(self, glyph, Vector2(16, center.y), 23 + _hover.amount)
		"mini":
			UI.icon(self, "up", Vector2(size.x - 23, center.y - 2 * _hover.amount), 23, ink)
			draw_line(Vector2(2, 6), Vector2(2, size.y - 6), Color("31d8f7"), 4)
		_:
			UI.icon(self, glyph, center + Vector2.DOWN * (2 * _hover.amount if glyph == "down" else 0), 25, ink)
