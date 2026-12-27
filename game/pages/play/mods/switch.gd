extends CheckButton
## The compact option switches use the drawer's on and off colours.
var _track := StyleBoxFlat.new()

func _ready() -> void:
	theme = preload("res://pages/settings/drawer.tres")
	custom_minimum_size = Vector2(68, 48)
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	_track.set_corner_radius_all(13)
	_track.set_border_width_all(2)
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
	draw_style_box(_track, Rect2(center - Vector2(24, 13), Vector2(48, 26)))
	var offset := Vector2(11 if button_pressed else -11, 0)
	draw_circle(center + offset, 7, Color.WHITE if button_pressed else tint, true, -1, true)
