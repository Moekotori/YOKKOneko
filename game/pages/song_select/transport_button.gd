extends "res://pages/song_select/action.gd"
## Only play/pause has a permanent disc. Keep the full rectangular hit area.

const SHEET := preload("res://pages/song_select/footer_transport.svg")
const ICONS := {"play": 0, "pause": 1, "prev": 2, "skip": 2, "shuffle": 3}

func _draw() -> void:
	var glow := 0.0 if disabled else amount
	var push := 2.0 if is_pressed() else 0.0
	var center := size * 0.5 + Vector2(0, push)
	var tint := Color("c0c2dc") if glyph == "shuffle" else Color("eeedff")
	if kind == "listen":
		var radius := 24.0 + 2.0 * glow - push
		if disabled:
			draw_circle(center, radius, Color("38354f"), true, -1, true)
			draw_circle(center, radius - 0.5, Color("ffffff2e"), false, 1.0, true)
			tint = Color("b5a8c8")
		else:
			var bounds := Rect2(center - Vector2.ONE * radius, Vector2.ONE * radius * 2)
			draw_circle(center, radius + 4, Color(UI.PINK, 0.16 + 0.1 * glow), true, -1, true)
			draw_texture_rect_region(SHEET, bounds, Rect2(0, 0, 192, 192), Color(1, 1 + glow * 0.24, 1 + glow * 0.1))
			tint = UI.INK
	elif disabled:
		tint.a = 0.38
	elif glow > 0:
		draw_circle(center, 22.0 + 2.0 * glow, Color(UI.PINK, 0.14 * glow), true, -1, true)
		tint = tint.lerp(UI.PINK, glow)
		if glyph in ["prev", "skip"]:
			center.x += glow * (-3.0 if glyph == "prev" else 3.0)
	var width := pixels + 2.0 * glow - push
	var box := Rect2(center - Vector2.ONE * width * 0.5, Vector2.ONE * width)
	if glyph == "prev":
		box.size.x = -width
	draw_texture_rect_region(SHEET, box, Rect2(192 + ICONS[glyph] * 96, 48, 96, 96), tint)
	if has_focus():
		draw_style_box(_focus, Rect2(Vector2.ZERO, size).grow(-2))
