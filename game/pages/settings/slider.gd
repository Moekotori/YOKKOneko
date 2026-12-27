extends HSlider
## Keep the native grip and range. Only the ruler and the previous reading
## animate, so the percentage and the game always follow the hand.
@export var inline_value := false
var suffix := "%"
var baseline: float:
	set(percent):
		baseline = round(percent)
		queue_redraw()

@onready var _motion: CheckButton = get_node_or_null("%Motion")
var _over := false
var _dragging := false
var dragging: bool:
	get: return _dragging
var _ruler := 0.0
var _compare := 0.0
var _start := 0.0
var _fade: Tween

func _ready() -> void:
	mouse_entered.connect(_hover.bind(true))
	mouse_exited.connect(_hover.bind(false))
	focus_entered.connect(_update)
	focus_exited.connect(_update)
	drag_started.connect(_begin)
	drag_ended.connect(_end)
	visibility_changed.connect(_update)
	if _motion:
		bind_motion(_motion)

func bind_motion(toggle: CheckButton) -> void:
	_motion = toggle
	if not _motion.toggled.is_connected(_motion_changed):
		_motion.toggled.connect(_motion_changed)

func _motion_changed(_enabled: bool) -> void:
	_update()

func _hover(over: bool) -> void:
	_over = over
	_update()

func _begin() -> void:
	_dragging = true
	_start = value
	_update()

func _end(_changed: bool) -> void:
	_dragging = false
	_update()

func _update() -> void:
	if _fade:
		_fade.kill()
	if not is_visible_in_tree():
		_over = false
		_dragging = false
		_set_detail(Vector2.ZERO)
		return
	var detail := Vector2(float(_over or _dragging or has_focus(true)), float(_dragging))
	var current := Vector2(_ruler, _compare)
	if not is_instance_valid(_motion) or not _motion.button_pressed or current == detail:
		_set_detail(detail)
		return
	_fade = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_fade.tween_method(_set_detail, current, detail, 0.16 if _dragging else 0.21)

func _set_detail(detail: Vector2) -> void:
	_ruler = detail.x
	_compare = detail.y
	queue_redraw()

func _draw() -> void:
	if max_value <= min_value:
		return
	var grip := get_theme_icon("grabber").get_width()
	var span := size.x - grip
	var origin := grip * 0.5
	if is_layout_rtl():
		origin = size.x - origin
		span = -span
	var y := size.y * 0.5
	var at := inverse_lerp(min_value, max_value, baseline)
	if absf((at - ratio) * span) > grip * 0.5 + 3:
		var x := roundf(origin + at * span)
		draw_line(Vector2(x, y - 6), Vector2(x, y + 6), get_theme_color("reference"), 3)
	if _ruler > 0.0:
		var tick := get_theme_color("graduation")
		var played := get_theme_color("passed")
		for mark in range(ceili(min_value / 5.0) * 5, int(max_value) + 1, 5):
			var percent := inverse_lerp(min_value, max_value, mark)
			var x := roundf(origin + span * percent)
			var colour := played if mark <= value else tick
			var major := mark % 10 == 0
			colour.a *= _ruler * (1.0 if major else 0.6)
			var length := (7.0 if major else 4.0) * _ruler
			draw_line(Vector2(x, y + 12.0), Vector2(x, y + 12.0 + length), colour, 2)
	if _compare > 0.0 and value != _start:
		_draw_start()

func _draw_start() -> void:
	var font := get_theme_font("font", "Caption")
	var pixels := get_theme_font_size("font_size", "Caption")
	var colour := get_theme_color("font_color", "Caption")
	colour.a *= _compare
	var x := size.x - (10.0 if inline_value else 70.0) - (1.0 - _compare) * 8.0
	var y := 6.0 if inline_value else -14.0
	var baseline_y := y + (font.get_ascent(pixels) - font.get_descent(pixels)) * 0.5
	draw_string(font, Vector2(x - 64, baseline_y), str(roundi(_start)) + suffix, HORIZONTAL_ALIGNMENT_RIGHT, 54, pixels, colour)
	draw_line(Vector2(x, y), Vector2(x + 11, y), colour, 2)
	draw_polyline(PackedVector2Array([Vector2(x + 6, y - 5), Vector2(x + 11, y),
		Vector2(x + 6, y + 5)]), colour, 2, true)
