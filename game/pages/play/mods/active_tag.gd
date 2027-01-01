extends BaseButton
## Return to an enabled Mod's settings, including while the board is filtered.
const UI := preload("res://pages/song_select/palette.gd")
var stamp: Texture2D
var code: String
var accent := UI.PINK
var current: bool
@onready var _entry := preload("res://components/motion/reveal.gd").new(self)
var _plate := UI.panel(Color.TRANSPARENT, 8)

@onready var _feedback := preload("res://components/motion/control_feedback.gd").new(self)

func _ready() -> void:
	custom_minimum_size = Vector2(80, 42)
	_plate.skew = Vector2(0.21, 0)
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	if stamp:
		auto_translate_mode = AUTO_TRANSLATE_MODE_DISABLED
	accessibility_name = tooltip_text
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(queue_redraw)

func enter() -> void:
	_entry.play(0.08, 0.17)

func _draw() -> void:
	var over := has_focus(true) or is_hovered()
	var ink := Color("18192b") if current or over else accent
	_plate.bg_color = accent.lightened(0.18) if over else (accent if current else Color(accent, 0.16))
	draw_style_box(_plate, Rect2(Vector2.ZERO, size))
	if has_focus(true):
		draw_line(Vector2(6, size.y - 1), Vector2(size.x - 10, size.y - 1), Color.WHITE, 3)
	if stamp:
		draw_texture_rect(stamp, Rect2(6, 5, 32, 32), false, ink)
	else:
		UI.icon(self, "piano", Vector2(22, 21), 28, ink)
	draw_string(get_theme_font("strong", "Song"), Vector2(36, 28), code, HORIZONTAL_ALIGNMENT_CENTER, 38, 19, ink)
