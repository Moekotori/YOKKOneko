extends RefCounted
## A short reveal for changing content. The latest data and hit targets are live immediately.
const Motion := preload("res://components/motion/preference.gd")
var amount := 1.0
var _paint: Callable
var _item: Control
var _fade: Tween
var _setting: Motion.Setting

func _init(item: Control, paint := Callable()) -> void:
	_item = item
	_paint = paint
	item.hidden.connect(finish)
	item.tree_exiting.connect(finish)

func play(start := 0.24, duration := 0.16, delay := 0.0) -> void:
	if not _item.is_visible_in_tree():
		return
	# Repeated refreshes during the same reveal never blank the content again.
	if _fade and _fade.is_running():
		return
	_setting = Motion.of(_item)
	if not _setting.enabled:
		return
	_setting.stopped.connect(finish)
	_draw(start)
	_fade = _item.create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	if _paint.is_valid():
		_fade.tween_method(_draw, start, 1.0, duration).set_delay(delay)
	else:
		_fade.tween_property(_item, "modulate:a", 1.0, duration).set_delay(delay)
	_fade.finished.connect(_release)

func _draw(value: float) -> void:
	amount = value
	if _paint.is_valid():
		_paint.call()
	else:
		_item.modulate.a = value

func finish() -> void:
	if _fade:
		_fade.kill()
		_draw(1.0)
		_release()

func _release() -> void:
	amount = 1.0
	_setting.stopped.disconnect(finish)
	_fade = null
	_setting = null
