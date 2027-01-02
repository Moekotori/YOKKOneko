extends "res://pages/song_select/action.gd"
## Reuse the player's play/pause symbols and motion on a neutral disc.
const TRANSPORT := preload("res://pages/song_select/footer_transport.svg")

func _draw() -> void:
	var center := size * 0.5
	var radius := 19.0 + amount * 1.5 - pressure * 1.5
	var disc := Color("efeff1").lerp(Color.WHITE, amount)
	draw_circle(center, radius, Color("39393d") if disabled else disc, true, -1, true)
	var bounds := Rect2(center - Vector2.ONE * pixels * 0.5, Vector2.ONE * pixels)
	var symbol := Rect2(288 if glyph == "pause" else 192, 48, 96, 96)
	draw_texture_rect_region(TRANSPORT, bounds, symbol, Color("909095") if disabled else Color("19191b"))
	if has_focus(true):
		draw_circle(center, radius + 3, Color.WHITE, false, 1, true)
