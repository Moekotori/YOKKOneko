extends BaseButton
## A small, unframed command with a full-height hit target.

const UI := preload("res://pages/song_select/palette.gd")
const FONT_SIZE := 26
const TEXT_X := 46.0
const PADDING := 8.0
const KEY_SIZE := 20
const KEY_GAP := 20.0

@export var caption := ""
@export var glyph := ""
var key := "":
	set(value):
		key = "" if OS.has_feature("mobile") else value
		accessibility_description = key
		update_minimum_size()
		queue_redraw()

@onready var _feedback := preload("res://components/motion/control_feedback.gd").new(self)

func _ready() -> void:
	accessibility_name = caption
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited, button_up, button_down]:
		event.connect(queue_redraw)
	if toggle_mode:
		toggled.connect(queue_redraw.unbind(1))

func _notification(what: int) -> void:
	if what in [NOTIFICATION_TRANSLATION_CHANGED, NOTIFICATION_THEME_CHANGED] and is_node_ready():
		update_minimum_size()
		queue_redraw()

func _get_minimum_size() -> Vector2:
	var font := get_theme_font("strong", "Song")
	var width := font.get_string_size(tr(caption), HORIZONTAL_ALIGNMENT_LEFT, -1, FONT_SIZE).x
	if key:
		width += KEY_GAP + get_theme_font("body", "Song").get_string_size(
			key, HORIZONTAL_ALIGNMENT_LEFT, -1, KEY_SIZE).x
	return Vector2(TEXT_X + width + PADDING, 62)

func _draw() -> void:
	var font := get_theme_font("strong", "Song")
	var tone := Color("fffaf1d8")
	if button_pressed:
		tone = Color("ffaaa4")
	elif has_focus(true) or is_hovered():
		tone = Color("fffaf1")
	var y := size.y * 0.5
	var baseline := (font.get_ascent(FONT_SIZE) - font.get_descent(FONT_SIZE)) * 0.5
	UI.icon(self, glyph, Vector2(20, y), 31, tone)
	draw_string(font, Vector2(TEXT_X, y + baseline), tr(caption),
		HORIZONTAL_ALIGNMENT_LEFT, -1, FONT_SIZE, tone)
	if key:
		var x := TEXT_X + font.get_string_size(tr(caption), HORIZONTAL_ALIGNMENT_LEFT, -1, FONT_SIZE).x
		draw_string(get_theme_font("body", "Song"), Vector2(x + KEY_GAP, y + 7), key,
			HORIZONTAL_ALIGNMENT_LEFT, -1, KEY_SIZE, Color(tone, 0.72))
	if has_focus(true):
		draw_line(Vector2(TEXT_X, y + 21), Vector2(get_minimum_size().x - PADDING, y + 21), tone, 2)
