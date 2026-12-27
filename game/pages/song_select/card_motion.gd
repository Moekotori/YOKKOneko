extends Node
## Animate explicit selections. Free browsing moves the whole list together.

const RESPONSE := 32.0
@onready var _card := get_parent() as Control
var _target := Vector2.ZERO
var _velocity := Vector2.ZERO
var _opacity := 1.0
var _delay := 0.0
var _distance := 0

func _ready() -> void:
	set_process(false)
	_card.visibility_changed.connect(_visibility)

func _visibility() -> void:
	if is_processing() and not _card.is_visible_in_tree():
		_finish()

func move_to(target: Vector2, opacity: float, animate: bool, fresh: bool, distance: int, initial: bool) -> void:
	var steps := absi(distance - _distance)
	_distance = distance
	if animate and not fresh and target == _target and opacity == _opacity and (is_processing() or _card.position == target):
		return
	# Crossing an expanded five-row song takes 463 px even for one adjacent step.
	var wrap := steps > 1 and absf(target.y - _target.y) > 420.0
	_target = target
	_opacity = opacity
	_delay = absi(distance) * 0.038 if initial else 0.0
	if not animate or not _card.is_visible_in_tree():
		_finish()
		return
	if fresh or wrap:
		var offset := Vector2(74, 0) if initial or distance == 0 else Vector2(0, signi(distance) * _card.size.y)
		_card.position = target + offset
		_card.modulate.a = 0.0
		_velocity = Vector2.ZERO
	set_process(true)

func _process(delta: float) -> void:
	if _delay > 0.0:
		_delay -= delta
		if _delay > 0.0:
			return
		delta = -_delay
	# Exact critically damped step, including frames that span several refreshes.
	var error := _card.position - _target
	var drift := (_velocity + RESPONSE * error) * delta
	var decay := exp(-RESPONSE * delta)
	_velocity = (_velocity - RESPONSE * drift) * decay
	var offset := (error + drift) * decay
	_card.position = _target + offset
	_card.modulate.a = lerpf(_opacity, _card.modulate.a, exp(-24.0 * delta))
	if offset.length_squared() < 0.0025 and _velocity.length_squared() < 4.0 and absf(_card.modulate.a - _opacity) < 0.002:
		_finish()

func _finish() -> void:
	set_process(false)
	_velocity = Vector2.ZERO
	_card.position = _target
	_card.modulate.a = _opacity
