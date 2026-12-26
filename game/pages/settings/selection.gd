extends Panel
## Slide between tab bounds. A new selection picks up both edges in flight.
var _slide: Tween
var _target := Vector2(-1, 0)

func move_to(left: float, width: float, animate: bool) -> void:
	var bounds := Vector2(left + 5.0, maxf(0.0, width - 10.0))
	if _target.is_equal_approx(bounds):
		return
	var first := _target.x < 0.0
	_target = bounds
	if _slide:
		_slide.kill()
	var distance := absf(position.x - bounds.x)
	if first or not animate or distance < 1.0:
		settle()
		return
	var travel := 0.17 + 0.085 * minf(distance / 410.0, 1.0)
	_slide = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_slide.tween_property(self, "position:x", bounds.x, travel)
	_slide.tween_property(self, "size:x", bounds.y + 20.0, travel * 0.35)
	_slide.tween_property(self, "size:x", bounds.y, travel * 0.65).from(bounds.y + 20.0).set_delay(travel * 0.35)

func settle() -> void:
	if _slide:
		_slide.kill()
	if _target.x >= 0.0:
		position.x = _target.x
		size.x = _target.y
