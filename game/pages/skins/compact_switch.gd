extends "res://components/motion/switch_motion.gd"
## The visible switch is small, but the entire settings row remains clickable.
var _track := StyleBoxFlat.new()

func _ready() -> void:
	_track.set_corner_radius_all(11)
	super()

func _draw() -> void:
	var center := Vector2(size.x - 20, size.y * 0.5)
	var tint := get_theme_color("off").lerp(get_theme_color("on"), _amount)
	_track.bg_color = tint.lerp(get_theme_color("hover"), _heat * 0.23)
	_track.draw(get_canvas_item(), Rect2(center - Vector2(20, 11), Vector2(40, 22)))
	var thumb := center + Vector2(18 * _amount - 9, 0)
	draw_circle(thumb, 7.8 + _heat * 0.7, Color.WHITE, true, -1, true)
