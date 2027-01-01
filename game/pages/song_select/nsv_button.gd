extends "res://pages/song_select/footer_button.gd"
## The footer follows this button's right edge throughout the reveal.

const GOLD := Color("ffda85")
const WIDTH := 138.0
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
	size.x = width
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
	var edge := Vector2(size.x, 0)
	var slant := Vector2(-size.y * SLOPE, size.y)
	draw_colored_polygon(PackedVector2Array([Vector2.ZERO, edge, edge + slant, slant]),
		Color(GOLD, fade * (0.08 * amount + 0.13 * _blend)))
	var center := (edge + slant) * 0.5
	center.y += (2.0 if is_pressed() else 0.0) - 2.0 * amount + 9.0 * (1.0 - t)
	draw_set_transform(center, 0, Vector2.ONE * (0.78 + 0.22 * t))
	var gold := Color(GOLD.lerp(Color.WHITE, amount * 0.35), fade)
	var y := -9.0 * _blend
	var h := 10.0 * (1.0 - _blend)
	# The SV pulse straightens into a level arrow when scroll is locked.
	draw_polyline(PackedVector2Array([Vector2(-46, y), Vector2(-40, y),
		Vector2(-35, y - h), Vector2(-28, y + h), Vector2(-23, y), Vector2(-14, y)]), gold, 3, true)
	draw_polyline(PackedVector2Array([Vector2(-20, y - 6), Vector2(-14, y), Vector2(-20, y + 6)]), gold, 3, true)
	var font := get_theme_font("strong", "Song")
	draw_string(font, Vector2(-5, y + 8), "NSV", HORIZONTAL_ALIGNMENT_LEFT, -1, 23,
		Color(UI.LIGHT.lerp(GOLD, _blend).lerp(Color.WHITE, amount * 0.35), fade))
	if _blend > 0:
		draw_string(font, Vector2(-62, y + 31), tr("select.nsv_unranked"),
			HORIZONTAL_ALIGNMENT_CENTER, 124, 14, Color(GOLD, fade * _blend))
