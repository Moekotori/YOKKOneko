extends RefCounted
## The dialog can release focus and its contents as soon as it closes.
const Motion := preload("res://components/motion/preference.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
var _layer: Control
var _panel: Control
var _setting: Motion.Setting
var _reveal: Tween
var _opened_at := -1

func _init(layer: Control, panel: Control) -> void:
	_layer = layer
	_panel = panel
	# Controls may receive focus as soon as the layer is shown, before play().
	Motion.apply(layer, true)
	layer.hidden.connect(_hidden)
	layer.tree_exiting.connect(settle)

func play(enabled: bool) -> void:
	Motion.apply(_layer, enabled)
	var setting := Motion.of(_layer)
	if setting.enabled and _opened_at >= 0:
		return
	settle()
	if not setting.enabled or not _layer.is_visible_in_tree():
		return
	_setting = setting
	_setting.stopped.connect(settle)
	_opened_at = Engine.get_frames_drawn()
	_panel.pivot_offset = _panel.size * Vector2(0.5, 0.88)
	_panel.scale = Vector2.ONE * 0.972
	_layer.modulate.a = 0.0
	_panel.modulate.a = 0.0
	_reveal = _layer.create_tween().set_parallel().set_ease(Tween.EASE_OUT)
	_reveal.tween_property(_layer, "modulate:a", 1.0, 0.105).set_trans(Tween.TRANS_QUAD)
	_reveal.tween_property(_panel, "modulate:a", 1.0, 0.13).set_trans(Tween.TRANS_SINE).set_delay(0.022)
	_reveal.tween_property(_panel, "scale", Vector2.ONE, 0.24).set_trans(Tween.TRANS_QUART)

func _hidden() -> void:
	# Hiding the parent page already has its own transition.
	if not _layer.visible and _opened_at >= 0 and Engine.get_frames_drawn() > _opened_at:
		PageTurn.dissolve(_layer, true)
	settle()

func settle() -> void:
	if _setting:
		_setting.stopped.disconnect(settle)
		_setting = null
	_opened_at = -1
	if _reveal:
		_reveal.kill()
		_reveal = null
	_panel.scale = Vector2.ONE
	_panel.modulate.a = 1.0
	_layer.modulate.a = 1.0
