extends "res://pages/song_select/bar_button.gd"
## The footer follows this button's right edge throughout the reveal.

const GOLD := Color("ffda85")
const WIDTH := 116.0
var _available := false
var _reveal: Tween
var _switch: Tween
var _blend := 0.0

func _ready() -> void:
	super._ready()
	hidden.connect(settle)

func present(available: bool) -> void:
	if _available == available:
		return
	_available = available
	if not motion or not get_parent().is_visible_in_tree():
		settle()
		return
	if _reveal:
		_reveal.kill()
	if available:
		show()
	else:
		_disable_hit()
	var target := WIDTH if available else 0.0
	var duration := (0.27 if available else 0.20) * sqrt(absf(target - size.x) / WIDTH)
	_reveal = create_tween()
	if available:
		_reveal.set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	else:
		_reveal.set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	_reveal.tween_method(_expand, size.x, target, duration)

func set_enabled_state(value: bool) -> void:
	if active == value:
		return
	active = value
	tooltip_text = "select.nsv_off" if active else "select.nsv_on"
	accessibility_name = tooltip_text
	if _switch:
		_switch.kill()
	if not motion or not is_visible_in_tree() or not _available:
		_mix(float(active))
		return
	_switch = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_switch.tween_method(_mix, _blend, float(active), 0.16)

func settle() -> void:
	if _reveal:
		_reveal.kill()
	if _switch:
		_switch.kill()
	_expand(WIDTH if _available else 0.0)
	_mix(float(active))

func _mix(value: float) -> void:
	_blend = value
	queue_redraw()

func _disable_hit() -> void:
	disabled = true
	mouse_filter = MOUSE_FILTER_IGNORE

func _expand(width: float) -> void:
	offset_right = offset_left + width
	if _available and width >= WIDTH * 0.72:
		disabled = false
		mouse_filter = MOUSE_FILTER_STOP
	else:
		_disable_hit()
	visible = _available or width > 0
	queue_redraw()

func _draw() -> void:
	var t := size.x / WIDTH
	var fade := smoothstep(0.52, 0.98, t)
	if fade <= 0:
		return
	var center := size * 0.5
	center.y += (1.5 if is_pressed() else 0.0) + 6.0 * (1.0 - t)
	draw_set_transform(center, 0, Vector2.ONE * (0.8 + 0.2 * t))
	var ink := Color(TOOL.lerp(GOLD, _blend).lerp(Color.WHITE, amount), fade)
	var y := -9.0 * _blend
	var h := 6.0 * (1.0 - _blend)
	# The pulse levels out when scroll is locked.
	draw_polyline(PackedVector2Array([Vector2(-33, y), Vector2(-29, y),
		Vector2(-25, y - h), Vector2(-20, y + h), Vector2(-16, y), Vector2(-11, y)]), ink, 1.8, true)
	draw_string(TYPE, Vector2(-3, y + 6), "NSV", HORIZONTAL_ALIGNMENT_LEFT, -1, 18, ink)
	if _blend > 0:
		draw_string(TYPE, Vector2(-56, y + 26), tr("select.nsv_unranked"),
			HORIZONTAL_ALIGNMENT_CENTER, 112, 14, Color(GOLD, fade * _blend))
