extends Panel
## The header mark, active tab and mascot respond to selection and audio cues.

const UI := preload("res://pages/song_select/palette.gd")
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
	for i in 2:
		var mark := Vector2(502 + 11 * i, 76)
		draw_colored_polygon(PackedVector2Array([mark + Vector2(-2, -13), mark + Vector2(18, 0),
				mark + Vector2(-2, 13), mark + Vector2(6, 0)]), Color("84caff") if i == 0 else UI.PINK)
	draw_line(Vector2(493, 648), Vector2(1300, 648), Color("c4ccff29"), 1.0)
	if not %Manual.visible:
		return
	var tabs: Rect2 = %Tabs.get_rect()
	var center := Vector2(tabs.position.x + tabs.size.x * (_tab + 0.5) / _count, tabs.end.y)
	draw_line(Vector2(tabs.position.x, tabs.end.y), tabs.end, Color("c4ccff29"), 1.0)
	draw_colored_polygon(PackedVector2Array([center + Vector2(-63, -3), center + Vector2(46, -3),
			center + Vector2(42, 3), center + Vector2(-67, 3)]), UI.PINK)
	draw_colored_polygon(PackedVector2Array([center + Vector2(46, -3), center + Vector2(67, -3),
			center + Vector2(63, 3), center + Vector2(42, 3)]), Color("84caff"))
