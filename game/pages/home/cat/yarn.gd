extends Node2D
## A rally has no timing score. The next target stays still once the arc ends.
signal caught(side: int)
signal completed
signal expired

const STAMP := Vector2(272, 432)
const SPOTS := [Vector2(83, 314), Vector2(414, 215), Vector2(108, 126),
	Vector2(402, 297), Vector2(228, 109)]
var _count := 0
var _flight: Tween
var _start: Vector2
var _turn := 0.0
var _ready_to_catch := false

func _ready() -> void:
	$Timeout.timeout.connect(_on_timeout)

func start(motion: bool) -> void:
	cancel()
	show()
	$Ball.position = STAMP
	$Ball.rotation = 0.0
	_launch(motion)

func contains(point: Vector2) -> bool:
	return visible and point.distance_to($Ball.position) <= 54

func catch_at(point: Vector2, motion: bool) -> bool:
	if not contains(point):
		return false
	if not _ready_to_catch:
		return true
	_count += 1
	if _count == SPOTS.size():
		cancel()
		completed.emit()
	else:
		caught.emit(-1 if point.x < 250 else 1)
		_launch(motion)
	return true

func _launch(motion: bool) -> void:
	$Timeout.start()
	_start = $Ball.position
	_turn = $Ball.rotation
	if _flight:
		_flight.kill()
	_ready_to_catch = not motion
	if motion:
		_flight = create_tween()
		_flight.tween_method(_arc, 0.0, 1.0, 0.48)
	else:
		$Ball.position = SPOTS[_count]
	queue_redraw()

func _arc(t: float) -> void:
	var target: Vector2 = SPOTS[_count]
	var height := minf(120.0, minf(_start.y, target.y) - 48.0)
	$Ball.position = _start.lerp(target, t) + Vector2.UP * (4.0 * t * (1.0 - t) * height)
	$Ball.rotation = _turn + signf(target.x - _start.x) * t * TAU
	_ready_to_catch = t >= 0.42

func _on_timeout() -> void:
	cancel()
	expired.emit()

func cancel() -> void:
	if _flight:
		_flight.kill()
		_flight = null
	$Timeout.stop()
	_count = 0
	hide()

func _draw() -> void:
	for i in SPOTS.size():
		var p := Vector2(143 + i * 24, 335 + i * 1.6)
		draw_circle(p, 9, Color("292049"), true, -1, true)
		draw_circle(p, 6.6, Color("ffda6c") if i < _count else Color("fff8ed"), true, -1, true)
		if i < _count:
			draw_circle(p + Vector2(-2,-2), 2, Color.WHITE, true, -1, true)
