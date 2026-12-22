extends CheckButton
## Use the native checkbox hit area, keyboard and accessibility semantics.
var _amount := 0.0
var _slide: Tween
var _track := StyleBoxFlat.new()
var _thumb := StyleBoxFlat.new()

func _ready() -> void:
	_track.set_corner_radius_all(5)
	_track.set_border_width_all(2)
	_track.skew = Vector2(0.22, 0)
	_thumb.skew = _track.skew
	_thumb.set_corner_radius_all(2)
	toggled.connect(_animate)
	mouse_entered.connect(queue_redraw)
	mouse_exited.connect(queue_redraw)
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
	_slide = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN_OUT)
	_slide.tween_method(_render, _amount, float(enabled), 0.17)

func _render(amount: float) -> void:
	_amount = amount
	queue_redraw()

func _draw() -> void:
	var center := Vector2(size.x - 27, size.y * 0.5)
	var tint := get_theme_color("off").lerp(get_theme_color("on"), _amount)
	if is_hovered():
		tint = tint.lerp(get_theme_color("hover"), 0.65)
	_track.border_color = tint
	_track.bg_color = get_theme_color("well").lerp(tint, _amount)
	_track.draw(get_canvas_item(), Rect2(center - Vector2(25, 11), Vector2(50, 22)))
	var travel := 4.0 * _amount * (1.0 - _amount)
	var width := 9.0 + travel * 12.0
	var x := center.x + lerpf(-15.0, 15.0, _amount)
	_thumb.bg_color = tint.lerp(Color.WHITE, _amount)
	_thumb.draw(get_canvas_item(), Rect2(x - width * 0.5, center.y - 6, width, 12))
