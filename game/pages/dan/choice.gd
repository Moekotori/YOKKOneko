extends Button
## Toggles in the native slanted filter style. The bridge owns their final state.

const UI := preload("res://pages/song_select/palette.gd")
const Filter := preload("res://pages/song_select/filter_button.gd")

func _ready() -> void:
	focus_mode = FOCUS_NONE
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	toggle_mode = true
	add_theme_font_size_override("font_size", 20)
	add_theme_font_override("font", get_theme_font("strong", "Song"))
	add_theme_color_override("font_pressed_color", UI.INK)
	add_theme_color_override("font_hover_pressed_color", UI.INK)
	add_theme_color_override("font_color", UI.LIGHT)
	add_theme_stylebox_override("normal", Filter.face(Filter.LABEL))
	add_theme_stylebox_override("hover", Filter.face(Color("515571")))
	add_theme_stylebox_override("pressed", Filter.face(UI.PINK))
	add_theme_stylebox_override("hover_pressed", Filter.face(Color("ffa9c4")))

static func primary(button: Button) -> void:
	button.toggle_mode = false
	button.add_theme_font_override("font", button.get_theme_font("strong", "Song"))
	for color: String in ["font_color", "font_hover_color", "font_pressed_color"]:
		button.add_theme_color_override(color, UI.INK)
	button.add_theme_stylebox_override("normal", Filter.face(UI.PINK))
	button.add_theme_stylebox_override("hover", Filter.face(Color("ffacca")))
	button.add_theme_stylebox_override("pressed", Filter.face(Color("eb709c")))
	button.add_theme_stylebox_override("disabled", Filter.face(Filter.LABEL))
	button.add_theme_color_override("font_disabled_color", UI.LIGHT)

func _has_point(point: Vector2) -> bool:
	point.x += (point.y - size.y * 0.5) * Filter.SLOPE
	return Rect2(Vector2.ZERO, size).has_point(point)
