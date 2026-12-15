extends Button

func _ready() -> void:
	custom_minimum_size = Vector2(72, 48)
	toggle_mode = true
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	theme_type_variation = &"Tab"

func _draw() -> void:
	var active := button_pressed
	var middle := size / 2
	var fill := Color("65e9d1") if active else Color("43516c")
	if is_hovered():
		fill = fill.lightened(0.15)
	draw_line(middle - Vector2(15, 0), middle + Vector2(15, 0), fill, 36)
	for sign_x in [-1, 1]:
		draw_circle(middle + Vector2(15 * sign_x, 0), 18, fill, true, -1, true)
	draw_circle(middle + Vector2(15 if active else -15, 0), 13,
		Color("13253a") if active else Color("e0e7f7"), true, -1, true)
