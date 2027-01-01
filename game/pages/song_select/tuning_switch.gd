extends "res://components/motion/switch_motion.gd"

const UI := preload("res://pages/song_select/palette.gd")
var _box := StyleBoxFlat.new()

func _ready() -> void:
	_box.set_corner_radius_all(4)
	_box.set_border_width_all(2)
	_box.skew = Vector2(0.18, 0)
	super()

func _draw() -> void:
	var center := Vector2(size.x - 26, size.y * 0.5)
	var tint := UI.MUTED.lerp(UI.PINK, _amount)
	_box.border_color = tint.lightened(0.25 * _heat)
	_box.bg_color = Color(_box.border_color, _amount)
	draw_style_box(_box, Rect2(center - Vector2(11, 11), Vector2(22, 22)))
	if _amount > 0.0:
		UI.icon(self, "check", center, roundi(13 + 6 * _amount), Color(UI.INK, _amount))
