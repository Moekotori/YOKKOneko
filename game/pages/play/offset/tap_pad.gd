extends Control
## The ring advances on audio pulses. A filled segment acknowledges a press,
## without giving early/late cues that might bias the next tap.
signal tapped

const Ruler := preload("res://pages/play/offset/ruler.gd")
var _count_in := 0
var _count := 0
var _beat := -1
var _hits := 0
var _pulse := 0.0
var _touch := 0.0
var _motion := false
var _tick: Tween
var _flash: Tween

func reset(lead: int, count: int, motion: bool) -> void:
	if _tick:
		_tick.kill()
	if _flash:
		_flash.kill()
	_count_in = lead
	_count = count
	_beat = -lead - 1
	_hits = 0
	_motion = motion
	_pulse = 0
	_touch = 0
	queue_redraw()

func beat(index: int) -> void:
	_beat = index
	if _tick:
		_tick.kill()
	if _motion:
		_tick = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_tick.tween_method(_light, 1.0, 0.0, 0.28)
	queue_redraw()

func hit(index: int) -> void:
	_hits |= 1 << index
	if _flash:
		_flash.kill()
	if _motion:
		_flash = create_tween()
		_flash.tween_method(_glow, 1.0, 0.0, 0.18)
	queue_redraw()

func _light(amount: float) -> void:
	_pulse = amount
	queue_redraw()

func _glow(amount: float) -> void:
	_touch = amount
	queue_redraw()

func _gui_input(event: InputEvent) -> void:
	if (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT) or event is InputEventScreenTouch:
		if event.pressed and not event.canceled:
			tapped.emit()
		accept_event()

func _draw() -> void:
	if not _count:
		return
	var center := size * 0.5
	var ink := Ruler.EARLY if _beat < 0 else Ruler.ACCENT
	var muted := get_theme_color("font_color", "Caption")
	var active := ink.lerp(Ruler.NEUTRAL, _touch * 0.65)
	# Side ticks share the fine adjustment ruler's scale motif.
	for side: int in [-1, 1]:
		for i in 17:
			var x := center.x + side * (205 + i * 12)
			var half := (13.0 if i % 4 == 0 else 5.0) * (1.0 + _pulse * 0.55)
			var color := Color(muted.lerp(ink, _pulse), (0.5 + 0.4 * _pulse) * (1.0 - i / 21.0))
			draw_line(Vector2(x, center.y - half), Vector2(x, center.y + half), color, 2.0, true)
	draw_circle(center, 145, Color(active, 0.075 + _pulse * 0.09 + _touch * 0.09), true, -1, true)
	draw_circle(center, 145, Color(active, 0.5 + 0.5 * _pulse), false, 2.0 + _touch * 4.0, true)
	var segments := _count_in if _beat < 0 else _count
	var current := _count_in + _beat if _beat < 0 else _beat
	var step := TAU / segments
	for i in segments:
		var angle := -PI * 0.5 + step * i
		var filled := i <= current if _beat < 0 else bool(_hits & (1 << i))
		var color := ink if filled else Color(muted, 0.22)
		if i == current:
			color = active if filled else Ruler.NEUTRAL
			draw_circle(center + Vector2.from_angle(angle + step * 0.5) * 184, 4.0, active, true, -1, true)
		draw_arc(center, 166, angle + 0.024, angle + step - 0.024, 48, color, 9.0, true)
