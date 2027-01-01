extends BaseButton
## Text stays inside a fixed target throughout the entrance and focus changes.

const UNDERLINE := preload("res://pages/play/pause/stroke.svg")
const INK := Color("ff9c9a")
const PAPER := Color("fffbf5")
const SECONDARY := Color("eaebf0ce")

@export var caption := "":
	set(value):
		caption = value
		accessibility_name = value
		if is_node_ready():
			_measure()
		queue_redraw()
@export var key := "":
	set(value):
		key = value
		accessibility_description = value
		queue_redraw()
var motion := true
var reveal := 1.0:
	set(value):
		reveal = clampf(value, 0.0, 1.0)
		modulate.a = reveal
		queue_redraw()
var _weight := 0.0:
	set(value):
		_weight = value
		queue_redraw()
var _tween: Tween
var _target_width := 0.0

func _ready() -> void:
	mouse_default_cursor_shape = CURSOR_POINTING_HAND
	button_down.connect(queue_redraw)
	button_up.connect(queue_redraw)
	_measure()

func _notification(what: int) -> void:
	if what in [NOTIFICATION_TRANSLATION_CHANGED, NOTIFICATION_THEME_CHANGED] and is_node_ready():
		_measure()
		queue_redraw()

func _measure() -> void:
	var font := get_theme_font("strong", "Song")
	var width := font.get_string_size(tr(caption), HORIZONTAL_ALIGNMENT_LEFT, -1, 49).x
	_target_width = maxf(326, width + 120)

func _has_point(point: Vector2) -> bool:
	return Rect2(0, 0, minf(size.x, _target_width), size.y).has_point(point)

func _gui_input(event: InputEvent) -> void:
	# Opening over a stationary cursor must leave Continue as the default.
	if event is InputEventMouseMotion and not event.relative.is_zero_approx():
		if not has_focus() and not (get_viewport().gui_get_focus_owner() is LineEdit):
			grab_focus()

func highlight(active: bool, instant := false) -> void:
	var target := 1.0 if active else 0.0
	if _tween:
		_tween.kill()
	if instant or not motion or not is_visible_in_tree() or is_equal_approx(target, _weight):
		_weight = target
	else:
		_tween = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_tween.tween_property(self, "_weight", target, 0.14 if active else 0.10)

func _draw() -> void:
	var font := get_theme_font("strong", "Song")
	var label := tr(caption)
	var px := 44 + roundi(_weight * 5.0)
	var width := font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	var mid := size.y * 0.5
	var x := 48.0 + 12.0 * _weight - 54.0 * (1.0 - reveal)
	var baseline := (font.get_ascent(px) - font.get_descent(px)) * 0.5
	draw_set_transform(Vector2(x, mid + (2.0 if is_pressed() else 0.0)))
	var tint := SECONDARY.lerp(PAPER, _weight)
	draw_string(font, Vector2(0, baseline), label, HORIZONTAL_ALIGNMENT_LEFT, -1, px, tint)
	if _weight <= 0.001:
		return
	var paint := Color(INK, _weight)
	draw_texture_rect(UNDERLINE, Rect2(-7, 29, (width + 20) * _weight, 13), false, paint)
	draw_colored_polygon(PackedVector2Array([Vector2(-41,-13), Vector2(-21,0), Vector2(-42,13)]), paint)
	if key and not OS.has_feature("mobile"):
		draw_set_transform(Vector2(x + width + 32, mid))
		draw_string(get_theme_font("body", "Song"), Vector2(0, 8), key,
			HORIZONTAL_ALIGNMENT_LEFT, -1, 22, Color(PAPER, 0.72 * _weight))
