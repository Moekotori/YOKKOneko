extends RefCounted
## Reversible feedback. Only the visual weight changes, never the input target.
const Motion := preload("res://components/motion/preference.gd")
var amount := 0.0:
	set(value):
		amount = value
		_paint.call()
var _item: Control
var _paint: Callable
var _goal := 0.0
var _fade: Tween
var _setting: Motion.Setting

func _init(item: Control, paint := Callable()) -> void:
	_item = item
	_paint = paint if paint.is_valid() else item.queue_redraw
	item.hidden.connect(reset)
	item.tree_exiting.connect(reset)

func press(down: bool, enabled := true) -> void:
	# A full tap can arrive between draws. Keep the release visible for that frame.
	if not down and enabled and _fade and _goal == 1.0 and amount == 0.0:
		amount = 0.45
	move(float(down), 0.075 if down else 0.14, enabled)

func move(goal: float, seconds: float, enabled := true) -> void:
	if not _item.is_visible_in_tree():
		reset()
		return
	if enabled and _fade and _goal == goal:
		return
	_stop()
	_goal = goal
	if amount == goal:
		return
	var setting := Motion.of(_item)
	if not enabled or not setting.enabled:
		amount = goal
		return
	_setting = setting
	_setting.stopped.connect(finish)
	_fade = _item.create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_fade.tween_property(self, "amount", goal, seconds)
	_fade.finished.connect(_stop)

func finish() -> void:
	_stop()
	if amount != _goal:
		amount = _goal

func reset() -> void:
	_goal = 0.0
	finish()

func _stop() -> void:
	if _fade:
		_fade.kill()
		_fade = null
		_setting.stopped.disconnect(finish)
		_setting = null
