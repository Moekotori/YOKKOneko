extends "res://components/motion/switch_motion.gd"
## Compact track for a full-width, keyboard-accessible display row.
const UI := preload("res://pages/song_select/palette.gd")
var active: bool:
	get: return button_pressed

var _track := UI.panel(Color.TRANSPARENT, 11)

func _draw() -> void:
	var center := Vector2(size.x - 20, size.y * 0.5)
	_track.bg_color = Color("454b68").lerp(UI.PINK, _amount).lightened(0.12 * _heat)
	draw_style_box(_track, Rect2(center - Vector2(20, 11), Vector2(40, 22)))
	var knob := center + Vector2(18.0 * _amount - 9.0, 0)
	draw_circle(knob, 8 + _heat * 0.65, UI.LIGHT.lerp(Color.WHITE, _amount), true, -1, true)
