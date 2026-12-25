extends BaseButton
## A shortcut back to the active Mod's group and controls.
const UI := preload("res://pages/song_select/palette.gd")
var stamp: Texture2D
var code: String
var current: bool
var _plate := UI.panel(Color("ff82aa20"), 11, Color("ff82aa80"))
var _hover := UI.panel(Color("ffffff15"), 11)

func _ready() -> void:
	custom_minimum_size = Vector2(87, 40)
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	tooltip_text = "mods." + code
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(queue_redraw)

func _draw() -> void:
	if current or has_focus(true) or is_hovered():
		draw_style_box(_plate if current else _hover, Rect2(Vector2.ZERO, size))
	draw_texture_rect(stamp, Rect2(6, 3, 34, 34), false)
	draw_string(get_theme_font("grade", "Song"), Vector2(39, 27), code, HORIZONTAL_ALIGNMENT_CENTER, 43, 19,
		UI.PINK if current else UI.LIGHT)
