extends Sprite2D
## Pivot at the box rim. Only the tail follows the drag.
var _wag: Tween

func pull(displacement: float) -> void:
	reset()
	rotation = clampf(displacement / 125.0, -0.69, 0.42)

func flick() -> void:
	var start := rotation
	reset()
	rotation = start
	_wag = create_tween().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	for angle in [-0.48, 0.25, -0.33, 0.13, -0.09, 0.0]:
		_wag.tween_property(self, "rotation", angle, 0.115)

func reset() -> void:
	if _wag:
		_wag.kill()
		_wag = null
	rotation = 0.0
