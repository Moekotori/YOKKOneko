extends Control
## Paint only the edited span. The draft and grid can accept the next edit immediately.
@onready var _pulse := preload("res://components/motion/reveal.gd").new(self, queue_redraw)
var _bounds: Rect2
var _color: Color

func confirm(bounds: Rect2, color: Color) -> void:
	_pulse.finish()
	_bounds = bounds
	_color = color
	_pulse.play(0.0, 0.21)

func clear() -> void:
	_pulse.finish()

func _draw() -> void:
	if _pulse.amount < 1.0:
		var rim := _bounds.grow(1.0 + 7.0 * _pulse.amount)
		draw_rect(rim, Color(_color, 0.86 * (1.0 - _pulse.amount)), false, 2.0, true)
