extends Panel
## The header mark, active tab and mascot respond to selection and audio cues.

var _tab := 0.0
var _count := 3
var _slide: Tween
var _bounce: Tween

func _ready() -> void:
	%Manual.visibility_changed.connect(queue_redraw)

func select(index: int, count: int, animate: bool) -> void:
	_count = count
	if _slide:
		_slide.kill()
	if animate:
		_slide = create_tween().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_slide.tween_method(_move, _tab, float(index), 0.19)
	else:
		_move(index)

func _move(value: float) -> void:
	_tab = value
	queue_redraw()

func pulse(beat: int) -> void:
	if _bounce:
		_bounce.kill()
	_bounce = create_tween().set_parallel().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_bounce.tween_property(%Cat, "position:y", 62.0, 0.31).from(72.0)
	_bounce.tween_property(%Cat, "rotation", 0.0, 0.37).from(0.042 if beat % 2 else -0.042)

func _draw() -> void:
	var center := Vector2(502, 76)
	for i in 2:
		var x := center + Vector2(11 * i, 0)
		draw_colored_polygon(PackedVector2Array([x + Vector2(-2, -13), x + Vector2(18, 0),
				x + Vector2(-2, 13), x + Vector2(6, 0)]), Color("18baf6") if i == 0 else Color("ff4280"))
	if not %Manual.visible:
		return
	draw_line(Vector2(493, 242), Vector2(1300, 242), Color("e6eef9"), 2.0, true)
	draw_line(Vector2(493, 648), Vector2(1300, 648), Color("e6eef9"), 2.0, true)
	var x := 491 + 810.0 * (_tab + 0.5) / _count
	draw_colored_polygon(PackedVector2Array([Vector2(x - 63, 239), Vector2(x + 46, 239),
			Vector2(x + 42, 245), Vector2(x - 67, 245)]), Color("2859df"))
	draw_colored_polygon(PackedVector2Array([Vector2(x + 46, 239), Vector2(x + 67, 239),
			Vector2(x + 63, 245), Vector2(x + 42, 245)]), Color("ff4280"))
