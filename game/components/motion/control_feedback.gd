extends RefCounted
## Tint only the control's own ink. Native hit testing, values and children stay intact.
const Motion := preload("res://components/motion/preference.gd")
const HOT := Color(1.12, 1.11, 1.13)
const DOWN := Color(0.80, 0.81, 0.87)
var target: Control
var _rest: Color
var _setting: Motion.Setting
var _tween: Tween
var _held := false
var _over := false

func _init(control: Control, down := false) -> void:
	target = control
	control.mouse_entered.connect(_hover.bind(true))
	control.mouse_exited.connect(_hover.bind(false))
	control.focus_entered.connect(_refresh)
	control.focus_exited.connect(_refresh)
	if control is BaseButton:
		control.button_down.connect(_press.bind(true))
		control.button_up.connect(_press.bind(false))
	elif control is Slider:
		control.drag_started.connect(_press.bind(true))
		control.drag_ended.connect(_press.bind(false).unbind(1))
	control.hidden.connect(_reset)
	control.tree_exiting.connect(_reset)
	_over = control.get_viewport().gui_get_hovered_control() == control
	_press(down)

func _hover(inside: bool) -> void:
	_over = inside
	_refresh()

func _press(down: bool) -> void:
	# A tap can start and end before the first draw. Preserve a short release in that case.
	if _held and not down and _setting and target.self_modulate.r >= _rest.r:
		target.self_modulate = _rest.lerp(_rest * DOWN, 0.6)
	_held = down
	_refresh()

func _disabled() -> bool:
	if target is BaseButton:
		return target.disabled
	return not target.editable

func _check_disabled() -> void:
	if _disabled():
		_reset()

func _refresh() -> void:
	if not target.is_visible_in_tree() or _disabled():
		_reset()
		return
	var over := _over or target.has_focus(true)
	if not _setting:
		if not _held and not over:
			return
		var setting := Motion.of(target)
		if not setting.enabled:
			return
		_setting = setting
		_setting.stopped.connect(_reset)
		target.draw.connect(_check_disabled)
		_rest = target.self_modulate
	if _tween:
		_tween.kill()
	var goal := _rest * (DOWN if _held else HOT if over else Color.WHITE)
	_tween = target.create_tween().set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	_tween.tween_property(target, "self_modulate", goal, 0.055 if _held else 0.135)
	if not over and not _held:
		_tween.finished.connect(_reset)

func _reset() -> void:
	_held = false
	_over = false
	if _setting:
		target.draw.disconnect(_check_disabled)
		_setting.stopped.disconnect(_reset)
		_setting = null
		target.self_modulate = _rest
		if _tween:
			_tween.kill()
			_tween = null
