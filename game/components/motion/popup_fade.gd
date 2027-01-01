extends CanvasModulate
## Fade the embedded window's own canvas. Godot keeps the popup rect and all item hit targets.
const Motion := preload("res://components/motion/preference.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
@onready var _window: Window = get_parent()
var _fade: Tween
var _setting: Motion.Setting
var _opened_at := -1

func _ready() -> void:
	_window.visibility_changed.connect(_changed)

func _changed() -> void:
	if not _window.visible:
		if _opened_at >= 0 and Engine.get_frames_drawn() > _opened_at:
			PageTurn.popup_closed(_window)
		_finish()
		return
	_finish()
	if not _window.is_embedded():
		return
	_setting = Motion.of(_window)
	if not _setting.enabled:
		return
	_setting.stopped.connect(_finish)
	_opened_at = Engine.get_frames_drawn()
	color.a = 0.22
	_fade = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_fade.tween_property(self, "color:a", 1.0, 0.125)

func _exit_tree() -> void:
	_finish()

func _finish() -> void:
	if _fade:
		_fade.kill()
		_fade = null
		_setting.stopped.disconnect(_finish)
	color.a = 1.0
	_setting = null
	_opened_at = -1
