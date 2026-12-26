extends CheckButton
## Use the native checkbox hit area, keyboard and accessibility semantics.
@onready var _motion: CheckButton = get_node_or_null("%Motion")
var motion_enabled := true:
	get: return _motion.button_pressed if _motion else motion_enabled
var _amount := 0.0
var _held := false
var _heat := 0.0:
	set(value):
		_heat = value
		queue_redraw()
var _slide: Tween
var _highlight: Tween
var _track := StyleBoxFlat.new()
var _thumb := StyleBoxFlat.new()

func _ready() -> void:
	_track.set_corner_radius_all(15)
	_thumb.set_corner_radius_all(11)
	_thumb.bg_color = Color.WHITE
	_thumb.shadow_color = Color(0.05, 0.16, 0.4, 0.16)
	_thumb.shadow_size = 2
	_thumb.shadow_offset = Vector2(0, 1)
	toggled.connect(_animate)
	for trigger in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		trigger.connect(_feedback)
	button_down.connect(_hold.bind(true))
	button_up.connect(_hold.bind(false))
	visibility_changed.connect(_settle)
	if _motion:
		_motion.toggled.connect(_motion_changed)
	sync(button_pressed)

func _motion_changed(enabled: bool) -> void:
	if not enabled:
		_settle()

func _settle() -> void:
	_held = false
	if _slide:
		_slide.kill()
	if _highlight:
		_highlight.kill()
	_render(float(button_pressed))
	_heat = float(is_visible_in_tree() and (is_hovered() or has_focus(true)))

func _hold(down: bool) -> void:
	_held = down
	_feedback()

func _feedback() -> void:
	if not is_visible_in_tree():
		return
	if _highlight:
		_highlight.kill()
	var strength := 1.0 if is_hovered() or has_focus(true) else 0.0
	if not motion_enabled:
		_heat = strength
		return
	if _held:
		strength = 1.6
	if is_equal_approx(strength, _heat):
		return
	_highlight = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_highlight.tween_property(self, "_heat", strength, 0.13)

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
	if not motion_enabled or not is_visible_in_tree():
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
	_track.bg_color = tint.lerp(get_theme_color("hover"), 0.24 * _heat)
	_track.draw(get_canvas_item(), Rect2(center - Vector2(27, 15), Vector2(54, 30)))
	# Keep the outside edge fixed under the finger while the thumb stretches.
	var travel := 4.0 * _amount * (1.0 - _amount)
	var extension := 4.0 * travel + 1.8 * _heat
	var x := center.x + (2.0 * _amount - 1.0) * (12.0 - extension)
	var half := 11.0 + extension
	_thumb.draw(get_canvas_item(), Rect2(x - half, center.y - 11, half * 2.0, 22))
