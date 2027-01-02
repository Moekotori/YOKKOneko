extends "res://components/motion/switch_motion.gd"
## Keep the whole analysis row clickable, including the timing key.
const UI := preload("res://pages/song_select/palette.gd")
@export var glyph := "piano"
var _track := UI.panel(Color.TRANSPARENT, 11)

func _draw() -> void:
	var y := size.y * 0.5
	var accent := Color("32d9f4")
	UI.icon(self, glyph, Vector2(16, y), 23, Color("9ba4b4").lerp(accent, _amount))
	_track.bg_color = Color("444955").lerp(accent, _amount).lightened(0.13 * _heat)
	var origin := Vector2(size.x - 49, y - 11)
	draw_style_box(_track, Rect2(origin, Vector2(42, 22)))
	var knob := origin + Vector2(11 + 20 * _amount, 11)
	draw_circle(knob, 8 + 0.6 * _heat, Color("dadfe7").lerp(Color.WHITE, _amount), true, -1, true)
