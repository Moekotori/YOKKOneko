extends BaseButton
## Return to an enabled Mod's settings, including while the board is filtered.
const UI := preload("res://pages/song_select/palette.gd")
var stamp: Texture2D
var code: String
var accent := UI.PINK
var current: bool
var _plate := UI.panel(Color.TRANSPARENT, 10)

func _ready() -> void:
	custom_minimum_size = Vector2(80, 42)
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	if stamp:
		auto_translate_mode = AUTO_TRANSLATE_MODE_DISABLED
	accessibility_name = tooltip_text
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(queue_redraw)

func _draw() -> void:
	var over := has_focus(true) or is_hovered()
	if current or over:
		_plate.bg_color = Color(accent, 0.26 if over else 0.14)
		draw_style_box(_plate, Rect2(Vector2.ZERO, size))
	if current or has_focus(true):
		draw_line(Vector2(10, size.y - 1), Vector2(size.x - 10, size.y - 1), Color.WHITE if has_focus(true) else accent, 2)
	if stamp:
		draw_texture_rect(stamp, Rect2(5, 5, 32, 32), false, accent)
	else:
		UI.icon(self, "piano", Vector2(21, 21), 28, accent)
	draw_string(get_theme_font("strong", "Song"), Vector2(36, 28), code, HORIZONTAL_ALIGNMENT_CENTER, 38, 19,
		accent if current else UI.LIGHT)
