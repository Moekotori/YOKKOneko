extends PanelContainer
## Follow the menu selection with the same two chevrons as the home page.
const CURSOR := preload("res://assets/home/cursor.svg")
@onready var _title: Label = $Fields/Title
var _fade: Tween
var _target := -1.0
var _strength := 0.0:
	set(value):
		_strength = value
		queue_redraw()

func _ready() -> void:
	_title.minimum_size_changed.connect(queue_redraw)

func emphasize(active: bool, highlighted: bool, animate: bool) -> void:
	var target := 1.0 if active else (0.54 if highlighted else 0.0)
	if animate and visible and target == _target:
		return
	_target = target
	if _fade:
		_fade.kill()
	if not animate or not visible or is_equal_approx(_strength, target):
		_strength = target
		return
	_fade = create_tween().set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	_fade.tween_property(self, "_strength", target, 0.31 if active else 0.20)

func _draw() -> void:
	if not is_instance_valid(_title):
		return
	var mid: float = $Fields.position.y + _title.size.y * 0.5
	var left: float = $Fields.position.x
	var start := left + _title.get_minimum_size().x + 18.0
	var end: float = left + $Fields.size.x
	draw_line(Vector2(start, mid), Vector2(end, mid), get_theme_color("rule"), 1.0, true)
	if is_zero_approx(_strength):
		return
	var extent := Vector2(30, 25) * lerpf(0.84, 1.0, _strength)
	var center := Vector2(left - 27.0 + 6.0 * _strength, mid)
	var tint := Color(Color.WHITE, _strength)
	draw_texture_rect(CURSOR, Rect2(center - extent * 0.5, extent), false, tint)
