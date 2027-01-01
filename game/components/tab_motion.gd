extends RefCounted
## Track the two edges of a selection mark. The leading edge arrives first.
signal moved(bounds: Vector2)
var bounds := Vector2.ZERO
var _owner: Control
var _from: Vector2
var _target: Vector2
var _stretch := 0.0
var _slide: Tween

func _init(owner: Control, initial: Vector2) -> void:
	_owner = owner
	bounds = initial
	_target = initial
	owner.hidden.connect(settle)

func move_to(next: Vector2, animate: bool) -> void:
	# Deferred container layout can report the same bounds during a live slide.
	if _target.is_equal_approx(next):
		return
	_target = next
	_from = bounds
	var distance := absf(next.x + next.y * 0.5 - _from.x - _from.y * 0.5)
	if not animate or not _owner.is_visible_in_tree() or distance < 1.0 or bounds.y <= 0.0:
		settle()
		return
	if _slide:
		_slide.kill()
	_stretch = minf(distance * 0.19, minf(22.0, next.y * 0.22))
	var duration := 0.165 + 0.085 * minf(distance / 360.0, 1.0)
	_slide = _owner.create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_slide.tween_method(_place, 0.0, 1.0, duration)

func _place(t: float) -> void:
	var extra := 4.0 * t * (1.0 - t) * _stretch
	bounds = _from.lerp(_target, t) + Vector2(-extra * 0.5, extra)
	moved.emit(bounds)

func settle() -> void:
	if _slide:
		_slide.kill()
		_slide = null
	bounds = _target
	moved.emit(bounds)
