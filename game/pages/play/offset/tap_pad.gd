extends Control
## Each audio cue briefly lights the blue ring. Pink is the user's press.
signal tapped

const UI := preload("res://pages/song_select/palette.gd")
var _count := 0
var _beat := -1
var _hits := 0
var _pulse := 0.0
var _touch := 0.0
var _motion := false
var _tick: Tween
var _flash: Tween

func reset(count: int, motion: bool) -> void:
	_count = count
	_beat = -1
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
		_tick.tween_method(_light, 1.0, 0.0, 0.38)
	queue_redraw()

func hit(index: int) -> void:
	_hits |= 1 << index
	if _flash:
		_flash.kill()
	if _motion:
		_flash = create_tween()
		_flash.tween_method(_glow, 1.0, 0.0, 0.21)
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
	var center := Vector2(size.x / 2, 202)
	var blue := Color("84caff")
	var pink := UI.PINK
	var ink := blue.lerp(pink, _touch * 0.8)
	for dir: int in [-1, 1]:
		for i in 18:
			var x := center.x + (173 + i * 12) * dir
			var height := 6.0 + (1.0 - i / 18.0) * (24 + 16 * sin(i * 2.25)) * (1 + _pulse)
			var color := Color(ink, (0.5 + _pulse * 0.5) * (1.0 - i / 23.0))
			draw_line(Vector2(x, center.y - height), Vector2(x, center.y + height), color, 5, true)
	draw_circle(center, 170 - _pulse * 32, Color(ink, 0.065 + _pulse * 0.1), true, -1, true)
	draw_circle(center, 143 + _touch * 9, Color(ink, 0.14), true, -1, true)
	draw_circle(center, 128, Color("121429"), true, -1, true)
	var radius := 116 + _pulse * 7 - _touch * 5
	draw_circle(center, radius, Color(ink, 0.14), true, -1, true)
	draw_circle(center, radius, ink, false, 4, true)
	if not _count:
		return
	var gap := 49.0
	for i in _count:
		var at := Vector2(center.x + (i - (_count - 1) * 0.5) * gap, 408)
		var color := pink if _hits & (1 << i) else (blue if i == _beat else Color("535876"))
		if i == _beat:
			draw_circle(at, 15, Color(color, 0.18), true, -1, true)
		draw_circle(at, 8 if i == _beat else 6, color, true, -1, true)
