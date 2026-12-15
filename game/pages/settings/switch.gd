extends CheckButton
## Preserve native keyboard, touch and accessibility behaviour. Only the
## thumb and its track are custom, redrawn while the value is changing.
var _amount := 0.0
var _slide: Tween

func _ready() -> void:
	toggled.connect(_animate)
	sync(button_pressed)

func sync(enabled: bool) -> void:
	if button_pressed == enabled and _slide and _slide.is_running():
		return
	set_pressed_no_signal(enabled)
	if _slide:
		_slide.kill()
	_render(float(enabled))

func _animate(enabled: bool) -> void:
	if _slide:
		_slide.kill()
	if not %Motion.button_pressed:
		_render(float(enabled))
		return
	_slide = create_tween().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
	_slide.tween_method(_render, _amount, float(enabled), 0.19)

func _render(amount: float) -> void:
	_amount = amount
	queue_redraw()

func _draw() -> void:
	var left := Vector2(size.x - 74, size.y * 0.5)
	var right := left + Vector2(32, 0)
	var tint := Color("#454e6d").lerp(Color("#ff8abb"), _amount)
	draw_line(left, right, tint, 36, true)
	draw_circle(left, 18, tint, true, -1, true)
	draw_circle(right, 18, tint, true, -1, true)
	var center := left.lerp(right, _amount)
	draw_circle(center + Vector2(0,2), 13, Color("#11172a42"), true, -1, true)
	draw_circle(center, 13, Color.WHITE, true, -1, true)
	var ink := Color(0.72,0.13,0.42,_amount)
	draw_line(center + Vector2(-6,0), center + Vector2(-1,5), ink, 3, true)
	draw_line(center + Vector2(-2,5), center + Vector2(6,-4), ink, 3, true)
