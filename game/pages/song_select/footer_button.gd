extends "res://pages/song_select/action.gd"
## Shared sloping hit boundaries and illustrated song settings.

const Icon := preload("res://pages/song_select/footer_icon.gd")
const GAP := 10.0
@export var face: Texture2D
var _code_width := 0.0

func show_codes(codes: Label) -> void:
	active = not codes.text.is_empty()
	set_caption("" if active else "keys.mods")
	_code_width = codes.get_theme_font("font").get_string_size(codes.text,
		HORIZONTAL_ALIGNMENT_LEFT, -1, codes.get_theme_font_size("font_size")).x
	codes.position.x = position.x + _label_x(_code_width)

func _label_x(width: float) -> float:
	return roundf((size.x - size.y * SLOPE + pixels + GAP - width) * 0.5)

func _has_point(point: Vector2) -> bool:
	if point.y < 0 or point.y >= size.y:
		return false
	# The sloping dividers are shared hit boundaries, including the overhang below the arrow.
	var x := point.x + point.y * SLOPE
	match kind:
		"tool": return x >= 0 and x < size.x
		"back": return point.x >= 0 and x < size.x
		"start": return x >= size.y * SLOPE and point.x < size.x
	return point.x >= 0 and point.x < size.x

func _draw() -> void:
	var glow := 0.0 if disabled else amount
	var push := 2.0 if is_pressed() else 0.0
	if kind == "back":
		if not face:
			super._draw()
			return
		_draw_face_art(glow)
		Icon.paint(self, glyph, Vector2(size.x * 0.42 - glow * 7, size.y * 0.5 + push), pixels, glow)
	else:
		_draw_setting(glow, push)
	if has_focus():
		draw_style_box(_focus, Rect2(Vector2.ZERO, size).grow(-2))

func _draw_face_art(glow: float) -> void:
	var light := 0.9 if is_pressed() else 1.0 + 0.12 * glow
	draw_texture_rect(face, Rect2(Vector2.ZERO, size), false, Color(light, light, light))

func _draw_setting(glow: float, push: float) -> void:
	if glow > 0 or active:
		var slant := Vector2(-size.y * SLOPE, size.y)
		var edge := Vector2(size.x, 0)
		var highlight := 1.0 if active else glow
		var top := Color(UI.PINK, 0.04 * highlight)
		var bottom := Color(UI.PINK, 0.17 * highlight + 0.06 * glow)
		draw_polygon(PackedVector2Array([Vector2.ZERO, edge, edge + slant, slant]),
			PackedColorArray([top, top, bottom, bottom]))
		var mark := Vector2(size.x * (0.44 if active else 0.26 * glow), 0)
		var base := slant + edge * 0.5 - Vector2(0, 2)
		draw_line(base - mark, base + mark, Color(UI.PINK, 1.0 if active else 0.6 * glow), 4)
	var font := get_theme_font("strong", "Song")
	var label := tr(caption) if caption else ""
	var width := font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x if caption else _code_width
	var x := _label_x(width)
	var icon_size := pixels + glow * 3.0 - push
	var center := Vector2(x - GAP - pixels * 0.5, size.y * 0.5 + push - glow * 2.0)
	Icon.paint(self, glyph, center, icon_size, 0.0 if is_pressed() else glow)
	if caption:
		draw_string(font, Vector2(x, size.y * 0.5 + font_size * 0.34 + push), label,
			HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, UI.PINK if active else Color("eeeefa").lerp(Color.WHITE, glow))
