extends Node2D
## Exchange one resting paw for an open pad hinged just behind the box rim.
const OPEN := Vector2.ONE / 3.0
var _action: Tween
var _waiting := false

func offer(world_point: Vector2, motion: bool) -> bool:
	var point := to_local(world_point)
	var left := point.x < 226
	var rest: Sprite2D = $Left if left else $Right
	if point.distance_to(rest.position) > 24:
		return false
	cancel()
	_waiting = true
	rest.hide()
	var side := -1.0 if left else 1.0
	$Pad.position = Vector2(167, 307) if left else Vector2(299, 315)
	$Pad.rotation = side * 0.46
	$Pad.scale = OPEN
	$Pad.show()
	_action = create_tween()
	if motion:
		_action.set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
		_action.tween_property($Pad, "position", $Pad.position, 0.24).from(rest.position)
		_action.parallel().tween_property($Pad, "scale", OPEN, 0.23).from(OPEN * 0.25)
		_action.parallel().tween_property($Pad, "rotation", $Pad.rotation, 0.22).from(0.0)
	_action.tween_interval(2.5)
	_action.tween_callback(func(): _waiting = false)
	if motion:
		_action.set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
		_action.tween_property($Pad, "position", rest.position, 0.14)
		_action.parallel().tween_property($Pad, "scale", OPEN * 0.25, 0.14)
	_action.tween_callback(_rest)
	return true

func meet(world_point: Vector2, motion: bool) -> bool:
	if not _waiting or to_local(world_point).distance_to($Pad.transform * $Pad.offset) > 55:
		return false
	_action.kill()
	_waiting = false
	if motion:
		_action = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_action.tween_property($Pad, "scale", OPEN * 1.16, 0.09)
		_action.tween_property($Pad, "scale", OPEN * 0.3, 0.2).set_ease(Tween.EASE_IN)
		_action.tween_callback(_rest)
	else:
		_rest()
	return true

func cancel() -> void:
	if _action:
		_action.kill()
		_action = null
	_rest()

func _rest() -> void:
	_waiting = false
	$Pad.hide()
	$Left.show()
	$Right.show()
