extends BaseButton
## Pause actions keep their text and key label when a skin supplies a button image.

const UI := preload("res://pages/song_select/palette.gd")
const JERSEY := preload("res://pages/play/pause/jersey.svg")
const SLOPE := 0.38
const TRAVEL := 26.0

@export var caption := ""
@export var glyph := ""
@export var primary := false
@export var ribbon := false
@export var quiet := false
@export var key := ""
var artwork: Texture2D
var motion := true
var _tween: Tween
var _over := 0.0:
	set(value):
		_over = value
		queue_redraw()
var _box := UI.panel(Color.TRANSPARENT, 9)
var _keycap := UI.panel(Color.TRANSPARENT, 8, Color.WHITE)
var _ring := UI.panel(Color.TRANSPARENT, 9, Color("ffc1d7"), 3)

func _ready() -> void:
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	accessibility_name = caption
	mouse_entered.connect(_highlight.bind(true))
	mouse_exited.connect(_highlight.bind(false))
	visibility_changed.connect(_highlight.bind(false))
	for event in [button_down, button_up, focus_entered, focus_exited]:
		event.connect(queue_redraw)

func _has_point(point: Vector2) -> bool:
	if not Rect2(Vector2.ZERO, size).has_point(point):
		return false
	var cut := 0.0 if primary else 29.0
	return not ribbon or point.x >= cut + (size.y - point.y) * SLOPE - _over * TRAVEL

func _highlight(hover: bool) -> void:
	if _tween:
		_tween.kill()
	var target := 1.0 if hover else 0.0
	if motion and is_visible_in_tree() and not is_equal_approx(target, _over):
		_tween = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_tween.tween_property(self, "_over", target, 0.13)
	else:
		_over = target

func _draw() -> void:
	var glow := _over if not disabled else 0.0
	var ink := UI.INK if primary else (UI.MUTED if quiet else UI.LIGHT).lerp(Color.WHITE, glow)
	var center := size.y * 0.5
	var px := 21 if quiet else (40 if primary else 31)
	var icon_size := 28.0 if quiet else (54.0 if primary else 40.0)
	var shift := glow * TRAVEL if ribbon else 0.0
	var left := (90.0 if primary else 83.0) - shift if ribbon else (14.0 if quiet else 38.0)
	var right := size.x - (94.0 if ribbon else 20.0)
	if is_pressed():
		draw_set_transform(Vector2(0, 3))
	if ribbon:
		_draw_ribbon(shift, glow)
	else:
		_box.bg_color = UI.PINK.lightened(glow * 0.14) if primary else Color(0.7,0.7,1,0.12 * glow)
		draw_style_box(_box, Rect2(Vector2.ZERO, size))
		if has_focus(true):
			draw_style_box(_ring, Rect2(Vector2.ZERO, size).grow(3))
	var origin := Vector2(left + icon_size * 0.5, center)
	_draw_glyph(origin, icon_size, ink)
	left += icon_size + (12 if quiet else 26)
	var font := get_theme_font("strong", "Song")
	if key:
		var available := right - left - font.get_string_size(tr(caption), HORIZONTAL_ALIGNMENT_LEFT, -1, px).x - 40
		var key_size := 23 if ribbon else 20
		while key_size > 11 and font.get_string_size(key, HORIZONTAL_ALIGNMENT_LEFT, -1, key_size).x > available:
			key_size -= 1
		var width := clampf(font.get_string_size(key, HORIZONTAL_ALIGNMENT_LEFT, -1, key_size).x + 32, 46, available + 24)
		_keycap.bg_color = Color(ink, 0.06)
		_keycap.border_color = Color(ink, 0.50)
		_keycap.set_border_width_all(2)
		draw_style_box(_keycap, Rect2(right - width, center - 22, width, 44))
		draw_string(font, Vector2(right - width, center + key_size * 0.34), key,
			HORIZONTAL_ALIGNMENT_CENTER, width, key_size, ink)
		right -= width + 10
	draw_string(font, Vector2(left, center + px * 0.34), tr(caption),
		HORIZONTAL_ALIGNMENT_LEFT, right - left, px, ink)

func _draw_ribbon(shift: float, glow: float) -> void:
	var start := 31 - shift
	var slant := size.y * SLOPE
	var edge := Vector2(start + slant, 0)
	var foot := Vector2(start, size.y)
	var end := size.x + maxf(0, get_viewport_rect().end.x - get_global_rect().end.x)
	var fill := Color("19182de8").lerp(Color("342840fa"), glow)
	if primary:
		fill = UI.PINK.lightened(glow * 0.15)
	var corners := PackedVector2Array([edge, Vector2(end, 0), Vector2(end, size.y), foot])
	draw_colored_polygon(corners, fill)
	if primary:
		_stripe(foot.x - 15, 13, Color("ffbfda"))
		_stripe(foot.x - 30, 5, UI.PINK)
		for i in 3:
			_stripe(end - 240 + 98 * i - slant + shift, 55, Color("ffffff1c"))
	else:
		_stripe(foot.x, 4.0 + 4 * glow, Color("d4daf77f").lerp(UI.PINK, glow))
		draw_line(edge, Vector2(end, 0), Color("d4daf734"), 1.0, true)
	if has_focus(true):
		draw_polyline(PackedVector2Array([corners[1], edge, foot, corners[2]]), Color.WHITE, 3, true)

func _stripe(x: float, width: float, tint: Color) -> void:
	var start := Vector2(x - width / 2, size.y)
	var top := Vector2(start.x + size.y * SLOPE, 0)
	var span := Vector2(width, 0)
	draw_colored_polygon(PackedVector2Array([start, top, top + span, start + span]), tint)

func _draw_glyph(origin: Vector2, icon_size: float, ink: Color) -> void:
	if artwork:
		var extent := artwork.get_size() * minf((icon_size + 20) / artwork.get_width(), (size.y - 14) / artwork.get_height())
		draw_texture_rect(artwork, Rect2(origin - extent * 0.5, extent), false)
	elif glyph == "skin":
		draw_texture_rect(JERSEY, Rect2(origin - Vector2.ONE * icon_size * 0.5, Vector2.ONE * icon_size), false, ink)
	elif glyph == "retry":
		var radius := icon_size * 0.36
		draw_arc(origin, radius, -2.8, 2.68, 36, ink, 4.0, true)
		draw_polyline(PackedVector2Array([origin + Vector2(-radius,-radius), origin + Vector2(-radius,-3),
			origin + Vector2(-2,-3)]), ink, 4.0, true)
	else:
		UI.icon(self, glyph, origin, icon_size, ink)
