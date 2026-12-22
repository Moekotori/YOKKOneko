extends Control
## A visual call and response. Only the order matters, never the timing of a tap.
signal cue(side: int)
signal won

enum Phase { OFF, INVITE, SHOW, COPY, RESULT }
const LEFT := Vector2(98, 190)
const RIGHT := Vector2(402, 190)
const NAVY := Color("212653")
const MINT := Color("5ce5f3")
const PINK := Color("ff97b7")
const GOLD := Color("ffda59")
const FINAL_LENGTH := 5
const ARROW := [Vector2(-10,-3), Vector2(1,-3), Vector2(1,-10), Vector2(12,0),
	Vector2(1,10), Vector2(1,3), Vector2(-10,3)]

@export var card: StyleBoxFlat
var motion := true
var phase := Phase.OFF
var _pattern: Array[int] = []
var _arrow_points := PackedVector2Array(ARROW)
var _count := 0
var _lights := Vector2.ZERO
var _pulse: Tween
var _entry: Tween
var _wrong := false
var _sequence: Tween
var _tempo := 0.0
var _beat: Callable

func set_music(bpm: float, beat: Callable) -> void:
	_tempo = bpm
	_beat = beat

func place_card(on_box: bool) -> void:
	$Header.position.y = 446 if on_box else 0
	queue_redraw()

func ear_at(point: Vector2) -> int:
	if point.y >= 80 and point.y < 310 and absf(point.x - 250) > 116 and absf(point.x - 250) <= 185:
		return -1 if point.x < 250 else 1
	if point.distance_to(LEFT) <= 74:
		return -1
	if point.distance_to(RIGHT) <= 74:
		return 1
	return 0

func invite() -> void:
	phase = Phase.INVITE
	$Header.hide()
	_appear()
	queue_redraw()
	_schedule(2.5, cancel)

func _appear() -> void:
	if _entry:
		_entry.kill()
	show()
	modulate.a = 1
	scale = Vector2.ONE
	if motion:
		pivot_offset = Vector2(250, 190)
		_entry = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_entry.tween_property(self, "modulate:a", 1.0, 0.11).from(0.0)
		_entry.tween_property(self, "scale", Vector2.ONE, 0.18).from(Vector2.ONE * 0.94)

func cancel() -> void:
	if _entry:
		_entry.kill()
	if _pulse:
		_pulse.kill()
	_lights = Vector2.ZERO
	if _sequence:
		_sequence.kill()
	phase = Phase.OFF
	hide()

func start() -> void:
	_pattern.clear()
	for i in 3:
		_append_note()
	$Header.show()
	_appear()
	_show_pattern()

func _append_note() -> void:
	var side := -1 if randi_range(0, 1) == 0 else 1
	if _pattern.size() >= 2 and _pattern[-1] == _pattern[-2]:
		side = -_pattern[-1]
	_pattern.append(side)

func _show_pattern() -> void:
	phase = Phase.SHOW
	_wrong = false
	_count = 0
	_dim()
	$Header/Prompt.text = "mascot.watch"
	$Header/Round.text = "%d / 3" % (_pattern.size() - 2)
	queue_redraw()
	# Align the first flash to the preview when available. The toy also works in silence.
	var spacing := 0.56
	var delay := 0.46
	if _tempo > 0 and _beat.is_valid():
		spacing = 60.0 / _tempo
		delay = (1.0 - fposmod(_beat.call(), 1.0)) * spacing
		if delay < 0.28:
			delay += spacing
	if _sequence:
		_sequence.kill()
	_sequence = create_tween()
	_sequence.tween_interval(delay)
	for side in _pattern:
		_sequence.tween_callback(_flash.bind(side))
		_sequence.tween_interval(spacing * 0.68)
		_sequence.tween_callback(_dim)
		_sequence.tween_interval(spacing * 0.32)
	_sequence.tween_callback(_copy)

func _flash(side: int) -> void:
	_light(Vector2(1, 0) if side == -1 else Vector2(0, 1))
	_count += 1
	cue.emit(side)
	queue_redraw()

func _dim() -> void:
	_light(Vector2.ZERO)

func _light(target: Vector2) -> void:
	if _pulse:
		_pulse.kill()
	if motion:
		_pulse = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_pulse.tween_method(_set_lights, _lights, target, 0.105 if target == Vector2.ZERO else 0.065)
	else:
		_set_lights(target)

func _set_lights(value: Vector2) -> void:
	_lights = value
	queue_redraw()

func _copy() -> void:
	phase = Phase.COPY
	$Header/Prompt.text = "mascot.copy" if OS.has_feature("mobile") else "mascot.copy_keys"
	_count = 0
	queue_redraw()
	_schedule(8.0, cancel)

func answer(side: int) -> void:
	if phase != Phase.COPY:
		return
	_wrong = side != _pattern[_count]
	_flash(side)
	if _wrong or _count == _pattern.size():
		phase = Phase.RESULT
		$Header/Prompt.text = "mascot.retry" if _wrong else "mascot.perfect"
		_schedule(1.1 if _wrong else 0.62, _next)
	else:
		_schedule(0.20, _dim)
		_sequence.tween_interval(8.0)
		_sequence.tween_callback(cancel)

func _next() -> void:
	if not _wrong:
		if _pattern.size() == FINAL_LENGTH:
			cancel()
			won.emit()
			return
		_append_note()
	_show_pattern()

func _schedule(seconds: float, action: Callable) -> void:
	if _sequence:
		_sequence.kill()
	_sequence = create_tween()
	_sequence.tween_interval(seconds)
	_sequence.tween_callback(action)

func _draw() -> void:
	if phase == Phase.OFF:
		return
	if phase == Phase.INVITE:
		for side in [-1, 1]:
			_arrow(Vector2(250 + side * 206, 190), side, 18)
		return
	var dy: float = $Header.position.y
	draw_style_box(card, Rect2(86, dy - 110, 328, 94))
	draw_line(Vector2(329, dy - 96), Vector2(329, dy - 76), Color("dbe7f6"), 2)
	for i in _pattern.size():
		var center := Vector2(250 + (i - (_pattern.size() - 1) * 0.5) * 50, dy - 45)
		if _wrong and i == _count - 1:
			draw_circle(center, 17, Color("ec4974"), true, -1, true)
			for slope in [-1, 1]:
				var line := Vector2(6, slope * 6)
				draw_line(center - line, center + line, Color.WHITE, 4, true)
		elif i < _count:
			_arrow(center, _pattern[i], 17)
		else:
			draw_circle(center, 14, Color("dce8f6"), true, -1, true)
			draw_circle(center, 5, Color.WHITE, true, -1, true)
	_arrow(LEFT, -1, 32, _lights.x)
	_arrow(RIGHT, 1, 32, _lights.y)

func _arrow(center: Vector2, side: int, radius: float, glow := 0.0) -> void:
	var ink := MINT if side == -1 else PINK
	if glow > 0:
		if motion:
			radius += 2.5 * glow
		draw_circle(center, radius + 18 * glow, Color(1, 0.92, 0.54, 0.47 * glow), true, -1, true)
		draw_circle(center, radius + 10 * glow, GOLD, true, -1, true)
	if radius > 20:
		draw_circle(center, radius + 4, Color.WHITE, true, -1, true)
	draw_circle(center, radius, NAVY, true, -1, true)
	draw_circle(center, radius * 0.86, ink.lerp(Color.WHITE, glow), true, -1, true)
	draw_set_transform(center, 0, Vector2(side, 1) * radius / 20)
	draw_colored_polygon(_arrow_points, NAVY)
	draw_set_transform(Vector2.ZERO)
