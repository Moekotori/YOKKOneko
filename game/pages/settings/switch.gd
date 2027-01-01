extends "res://components/motion/switch_motion.gd"
## Sliding thumb for the full-size settings track.
var _track := StyleBoxFlat.new()
var _thumb := StyleBoxFlat.new()

func _ready() -> void:
	_track.set_corner_radius_all(15)
	_thumb.set_corner_radius_all(11)
	_thumb.bg_color = Color.WHITE
	_thumb.shadow_color = Color(0.05, 0.16, 0.4, 0.16)
	_thumb.shadow_size = 2
	_thumb.shadow_offset = Vector2(0, 1)
	super()

func _draw() -> void:
	var center := Vector2(size.x - 27, size.y * 0.5)
	var tint := get_theme_color("off").lerp(get_theme_color("on"), _amount)
	_track.bg_color = tint.lerp(get_theme_color("hover"), 0.24 * _heat)
	_track.draw(get_canvas_item(), Rect2(center - Vector2(27, 15), Vector2(54, 30)))
	# Keep the outside edge fixed under the finger while the thumb stretches.
	var travel := 4.0 * _amount * (1.0 - _amount)
	var extension := 4.0 * travel + 1.8 * _heat
	var x := center.x + (2.0 * _amount - 1.0) * (12.0 - extension)
	var half := 11.0 + extension
	_thumb.draw(get_canvas_item(), Rect2(x - half, center.y - 11, half * 2.0, 22))
