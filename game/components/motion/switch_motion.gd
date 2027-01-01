extends CheckButton
## Shared track travel and hover feedback. Drawing stays with each switch style.
const Motion := preload("res://components/motion/preference.gd")
var motion_enabled := true:
	set(value):
		motion_enabled = value
		if not value and is_node_ready():
			_settle()
var _setting: Motion.Setting
var _amount := 0.0
var _held := false
var _heat := 0.0:
	set(value):
		_heat = value
		queue_redraw()
var _slide: Tween
var _highlight: Tween

func _ready() -> void:
	toggled.connect(_animate)
	for trigger in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		trigger.connect(_feedback)
	button_down.connect(_hold.bind(true))
	button_up.connect(_hold.bind(false))
	visibility_changed.connect(_settle)
	tree_exiting.connect(_settle)
	sync(button_pressed)

func _can_animate() -> bool:
	if not motion_enabled or not is_visible_in_tree():
		return false
	if not _setting:
		_setting = Motion.of(self)
		_setting.stopped.connect(_settle)
	return _setting.enabled

func _settle() -> void:
	if _setting:
		_setting.stopped.disconnect(_settle)
		_setting = null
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
	if not _can_animate():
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
	if not _can_animate():
		_render(float(enabled))
		return
	_slide = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_IN_OUT)
	_slide.tween_method(_render, _amount, float(enabled), 0.17)

func _render(amount: float) -> void:
	_amount = amount
	queue_redraw()
