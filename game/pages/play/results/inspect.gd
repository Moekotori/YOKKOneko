extends BaseButton
## Invisible at rest. The edge marks the clickable part of the score sheet.
const Hover := preload("res://pages/play/results/hover.gd")
@onready var _motion := Hover.new(self)
var _wash := StyleBoxFlat.new()

func _ready() -> void:
	_wash.set_corner_radius_all(10)

func _draw() -> void:
	var amount := maxf(_motion.amount, _motion.pressure)
	if disabled or amount <= 0.0:
		return
	_wash.bg_color = Color(Hover.ACCENT, amount * 0.045 + _motion.pressure * 0.05)
	draw_style_box(_wash, Rect2(Vector2.ZERO, size))
	var height := size.y * (0.1 + 0.38 * amount)
	draw_rect(Rect2(0, (size.y - height) * 0.5, 3, height), Color(Hover.ACCENT, amount * 0.85))
