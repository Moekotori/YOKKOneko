extends RefCounted
## Pointer emphasis for a result action and any other area that invokes it.
const Motion := preload("res://components/motion/preference.gd")
const ACCENT := Color("97d9e4")
var amount := 0.0:
	set(value):
		amount = value
		_button.queue_redraw()
var _button: BaseButton
var _source: BaseButton
var _fade: Tween
var _setting: Motion.Setting

func _init(button: BaseButton) -> void:
	_button = button
	watch(button)
	button.hidden.connect(_reset)
	button.tree_exiting.connect(_reset)
	button.button_down.connect(button.queue_redraw)
	button.button_up.connect(button.queue_redraw)

func watch(area: BaseButton) -> void:
	area.mouse_entered.connect(_enter.bind(area))
	area.mouse_exited.connect(_leave.bind(area))
	area.hidden.connect(_leave.bind(area))

func _enter(area: BaseButton) -> void:
	if area.disabled or _button.disabled or not _button.is_visible_in_tree():
		return
	_source = area
	_move(1.0)

func _leave(area: BaseButton) -> void:
	if _source == area:
		_source = null
		_move(0.0)

func _move(goal: float) -> void:
	_stop()
	var setting := Motion.of(_button)
	if not setting.enabled or not _button.is_visible_in_tree() or is_equal_approx(amount, goal):
		amount = goal
		return
	_setting = setting
	_setting.stopped.connect(_settle)
	_fade = _button.create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_fade.tween_property(self, "amount", goal, 0.13 if goal else 0.16)
	_fade.finished.connect(_stop)

func _stop() -> void:
	if _fade:
		_fade.kill()
		_fade = null
		_setting.stopped.disconnect(_settle)
		_setting = null

func _settle() -> void:
	_stop()
	amount = 1.0 if _source else 0.0

func _reset() -> void:
	_source = null
	_settle()
