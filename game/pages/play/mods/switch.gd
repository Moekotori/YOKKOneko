extends "res://components/motion/switch_motion.gd"
## The compact option switches use the drawer's on and off colours.
var _track := StyleBoxFlat.new()

func _ready() -> void:
	theme = preload("res://pages/settings/drawer.tres")
	custom_minimum_size = Vector2(68, 48)
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_track.set_corner_radius_all(13)
	_track.set_border_width_all(2)
	super()

func _draw() -> void:
	var center := size / 2
	if not text.is_empty():
		center.x = size.x - get_theme_icon("checked").get_width() * 0.5
	var tint := get_theme_color("off").lerp(get_theme_color("on"), _amount)
	tint = tint.lerp(get_theme_color("hover"), minf(0.85, 0.65 * _heat))
	_track.border_color = tint
	_track.bg_color = get_theme_color("well").lerp(tint, _amount)
	draw_style_box(_track, Rect2(center - Vector2(24, 13), Vector2(48, 26)))
	var offset := Vector2(lerpf(-11, 11, _amount), 0)
	draw_circle(center + offset, 7 + _heat, tint.lerp(Color.WHITE, _amount), true, -1, true)
