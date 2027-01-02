extends "res://pages/song_select/bar_button.gd"
## Use the selection bar's typography and feedback with Dan-specific key icons.

var _cap := UI.panel(Color.WHITE, 1)

func _draw_icon(_key: String, center: Vector2, ink: Color) -> void:
	if disabled:
		ink.a = 0.45
	if glyph in ["four", "seven"]:
		_keyboard(center, ink)
	elif glyph == "disc":
		super._draw_icon("library", center, ink)
	else:
		UI.icon(self, glyph, center, pixels, ink)

func _keyboard(center: Vector2, ink: Color) -> void:
	var seven := glyph == "seven"
	_cap.bg_color = ink
	for i in 4:
		var x := center.x - 11.0 + i * 6
		draw_style_box(_cap, Rect2(x, center.y + (1 if seven else -7), 4, 7 if seven else 14))
	if seven:
		for i in 3:
			draw_style_box(_cap, Rect2(center.x - 8 + i * 6, center.y - 8, 4, 7))
