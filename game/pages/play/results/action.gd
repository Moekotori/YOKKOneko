extends "res://components/formatted_button.gd"
## The left margin reserves the icon and gap beside the translated label.

const UI := preload("res://pages/song_select/palette.gd")
const Hover := preload("res://pages/play/results/hover.gd")
@onready var _motion := Hover.new(self)
@onready var _idle_ink := get_theme_color("font_color")
@export_enum("back", "layout", "chart", "retry", "play", "sliders", "scatter", "trophy", "download", "clock", "loop", "pulse") var symbol := "back"

func _ready() -> void:
	# Tint the native caption and glyph together, without changing theme while animating.
	for key in [&"font_color", &"font_hover_color", &"font_pressed_color", &"font_focus_color", &"font_hover_pressed_color"]:
		add_theme_color_override(key, Color.WHITE)

func link_area(area: BaseButton) -> void:
	_motion.watch(area)

func _draw() -> void:
	var style := get_theme_stylebox("normal")
	var width := get_theme_font("font").get_string_size(tr(text),
			HORIZONTAL_ALIGNMENT_LEFT, -1, get_theme_font_size("font_size")).x
	var reserved := style.content_margin_left - style.content_margin_right
	var icon_size := reserved - get_theme_constant("h_separation")
	var left := style.content_margin_right
	if alignment == HORIZONTAL_ALIGNMENT_CENTER:
		left = maxf(left, (size.x - width - reserved) * 0.5)
	var center := Vector2(left + icon_size * 0.5, size.y * 0.5)
	var press := 0.0 if disabled else _motion.pressure
	center.y += 1.6 * press
	var tint := _idle_ink.lerp(Color.WHITE, 1.0 if has_focus(true) else _motion.amount)
	self_modulate = Color.WHITE if disabled else tint.lerp(Hover.ACCENT, press)
	var color := get_theme_color("font_disabled_color") if disabled else Color.WHITE
	if not disabled and _motion.amount > 0:
		var strength := _motion.amount
		color = color.lerp(Hover.ACCENT, strength)
		if not has_focus():
			var inset := 6.0 if theme_type_variation == &"Inline" else 12.0
			var span := minf(width + reserved, size.x - left) * (0.35 + 0.65 * strength)
			draw_rect(Rect2(left, size.y - inset - 2, span, 2), Color(Hover.ACCENT, strength * 0.86))
	if symbol == "scatter":
		for point in [Vector2(-8, 4), Vector2(-4, -4), Vector2(0, 1), Vector2(4, 6), Vector2(8, -6)]:
			draw_circle(center + point, 1.8, color, true, -1, true)
	elif symbol == "loop":
		for direction in [1, -1]:
			draw_set_transform(center, 0, Vector2.ONE * direction)
			draw_arc(Vector2.ZERO, 8, -PI, -0.4, 20, color, 1.7, true)
			draw_polyline(PackedVector2Array([Vector2(3,-4), Vector2(7.5,-2.5), Vector2(9,-7)]), color, 1.7, true)
		draw_set_transform(Vector2.ZERO)
	elif symbol == "layout":
		for corner in [Vector2(-1, -1), Vector2(1, -1), Vector2(-1, 1), Vector2(1, 1)]:
			draw_rect(Rect2(center + corner * 4.8 - Vector2(3, 3), Vector2(6, 6)), color, false, 1.55, true)
	elif symbol == "retry":
		draw_set_transform(center, 0.0 if disabled else -0.32 * _motion.amount + 0.18 * press)
		center = Vector2.ZERO
		draw_arc(center, 7.8, -2.48, 3.04, 36, color, 1.85, true)
		var start := center + Vector2(-7, -4)
		draw_polyline(PackedVector2Array([start + Vector2(0, -6), start, start + Vector2(6, 0)]), color, 1.85, true)
		draw_set_transform(Vector2.ZERO)
	else:
		UI.icon(self, symbol, center, icon_size, color)
