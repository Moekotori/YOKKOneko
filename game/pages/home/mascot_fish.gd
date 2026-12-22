extends Sprite2D
## Visual following only. Feeding always checks the actual release point.
var _goal := Vector2.ZERO
var _turn := 1.0
var _facing := 1.0
var _size := 0.5
var _angle := 0.0

func _ready() -> void:
	set_process(false)

func track(point: Vector2, mouth: Vector2, close: bool, animate: bool) -> void:
	_goal = point.clamp(Vector2(-30, -60), Vector2(530, 490))
	var distance := point.x - mouth.x
	# Keep the current heading while hovering over the mouth.
	if absf(distance) > 18:
		_facing = signf(distance)
	_size = 0.4 if close else 0.5
	_angle = clampf(-distance * 0.0014, -0.30, 0.30)
	if not visible or not animate:
		position = _goal
		_turn = _facing
		flip_h = _turn < 0
		scale = Vector2.ONE * (0.18 if animate else _size)
		rotation = _angle if animate else 0.0
		modulate.a = 1
		show()
	set_process(animate)

func _process(delta: float) -> void:
	position = position.lerp(_goal, 1.0 - exp(-85.0 * delta))
	var t := 1.0 - exp(-21.0 * delta)
	_turn = lerpf(_turn, _facing, t)
	rotation = lerpf(rotation, _angle, t)
	flip_h = _turn < 0
	var height := lerpf(scale.y, _size, t)
	scale = Vector2(maxf(0.12, absf(_turn)) * height, height)
	if position.is_equal_approx(_goal) and is_equal_approx(height, _size) and is_equal_approx(_turn, _facing) and is_equal_approx(rotation, _angle):
		set_process(false)

func finish(tween: Tween, mouth: Vector2, fed: bool) -> void:
	set_process(false)
	var end := mouth if fed else position + Vector2(-_facing * 65, -32)
	var duration := 0.16 if fed else 0.22
	tween.parallel().tween_property(self, "position", end, duration)
	tween.parallel().tween_property(self, "scale", Vector2.ZERO if fed else scale * 0.65, duration)
	tween.parallel().tween_property(self, "modulate:a", 0.0, duration * 0.6).set_delay(duration * 0.4)
	tween.parallel().tween_callback(hide).set_delay(duration)

func cancel() -> void:
	set_process(false)
	hide()
