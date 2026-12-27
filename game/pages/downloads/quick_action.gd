extends "res://pages/song_select/action.gd"
## Maintain contrast over light artwork. This entire control fades with hover or focus.
func _draw() -> void:
	var center := size * 0.5
	var radius := minf(size.x, size.y) * 0.45
	draw_circle(center, radius, Color("151321e8"), true, -1, true)
	if has_focus(true):
		draw_circle(center, radius + 2, Color.WHITE, false, 2, true)
	var color := active_color if active or is_hovered() else Color.WHITE
	if disabled and not active:
		color.a = 0.45
	UI.icon(self, glyph, center, pixels + amount * 1.5, color)
