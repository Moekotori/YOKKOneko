extends "res://pages/song_select/action.gd"
## Shared hit boundaries, illustrated song settings and compact preview controls.

const ICONS := preload("res://pages/song_select/footer_icons.svg")
const TILES := {"mods": 0, "speed": 1, "timing": 2}
const GAP := 10.0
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
	if kind == "back":
		super._draw()
		return
	var glow := 0.0 if disabled else amount
	var push := 2.0 if is_pressed() else 0.0
	if kind == "tool":
		_draw_setting(glow, push)
	else:
		var tint := UI.PINK if kind == "listen" else UI.LIGHT
		if glyph == "shuffle":
			tint = UI.MUTED
		var center := size * 0.5 + Vector2(1 if glyph == "play" else 0, push)
		UI.icon(self, glyph, center, pixels + 3.0 * glow, Color(tint, 0.38) if disabled else tint.lerp(Color.WHITE, glow))
	if has_focus():
		draw_style_box(_focus, Rect2(Vector2.ZERO, size).grow(-2))

func _draw_setting(glow: float, push: float) -> void:
	if glow > 0 or active:
		var slant := Vector2(-size.y * SLOPE, size.y)
		var edge := Vector2(size.x, 0)
		draw_colored_polygon(PackedVector2Array([Vector2.ZERO, edge, edge + slant, slant]),
			Color(UI.PINK if active else Color.WHITE, 0.08 * glow + (0.08 if active else 0.0)))
	var font := get_theme_font("strong", "Song")
	var label := tr(caption) if caption else ""
	var width := font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x if caption else _code_width
	var x := _label_x(width)
	var icon_size := pixels + glow * 4.0
	var center := Vector2(x - GAP - pixels * 0.5, size.y * 0.5 + push - glow * 3.0)
	draw_set_transform(center, -0.10 * glow)
	if glyph == "skin":
		UI.icon(self, glyph, Vector2.ZERO, icon_size, Color("ff90b8").lerp(Color.WHITE, glow))
	else:
		var rect := Rect2(-icon_size / 2, -icon_size / 2, icon_size, icon_size)
		draw_texture_rect_region(ICONS, rect, Rect2(TILES[glyph] * 128, 0, 128, 128))
	draw_set_transform(Vector2.ZERO)
	if caption:
		draw_string(font, Vector2(x, size.y * 0.5 + font_size * 0.34 + push), label,
			HORIZONTAL_ALIGNMENT_LEFT, -1, font_size, UI.PINK if active else Color("eeeefa").lerp(Color.WHITE, glow))
