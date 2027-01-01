extends Panel
## Slide between tab bounds. A new selection picks up both edges in flight.
@onready var _mark := preload("res://components/tab_motion.gd").new(self, Vector2.ZERO)

func _ready() -> void:
	_mark.moved.connect(_place)

func _place(bounds: Vector2) -> void:
	position.x = bounds.x
	size.x = bounds.y

func move_to(left: float, width: float, animate: bool) -> void:
	_mark.move_to(Vector2(left + 5.0, maxf(0.0, width - 10.0)), animate)

func settle() -> void:
	_mark.settle()
