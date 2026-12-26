extends CheckButton
## Use the same slanted handle and colors as the settings drawer.
var _track := StyleBoxFlat.new()
var _thumb := StyleBoxFlat.new()

func _ready() -> void:
	theme = preload("res://pages/settings/drawer.tres")
	custom_minimum_size = Vector2(68, 48)
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_track.set_corner_radius_all(5)
	_track.set_border_width_all(2)
	_track.skew = Vector2(0.22, 0)
	_thumb.set_corner_radius_all(2)
	_thumb.skew = _track.skew
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(queue_redraw)

func _draw() -> void:
	var center := size / 2
	if not text.is_empty():
		center.x = size.x - get_theme_icon("checked").get_width() * 0.5
	var tint := get_theme_color("on" if button_pressed else "off")
	if is_hovered() or has_focus(true):
		tint = tint.lerp(get_theme_color("hover"), 0.65)
	_track.border_color = tint
	_track.bg_color = tint if button_pressed else get_theme_color("well")
	draw_style_box(_track, Rect2(center - Vector2(25, 11), Vector2(50, 22)))
	_thumb.bg_color = Color.WHITE if button_pressed else tint
	var offset := Vector2(15 if button_pressed else -15, 0)
	draw_style_box(_thumb, Rect2(center + offset - Vector2(4.5, 6), Vector2(9, 12)))
