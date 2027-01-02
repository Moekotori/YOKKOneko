extends RefCounted
## Keep the parent modal open and restore its controls when the editor closes.
const PageTurn := preload("res://components/transitions/page_turn.gd")
var _editor: Control

func active() -> bool:
	return is_instance_valid(_editor)

func present(host: Control, body: Control, button: BaseButton, motion: bool) -> Control:
	var return_focus := button.has_focus(true)
	_editor = load("res://pages/play/hud/editor.tscn").instantiate()
	_editor.hide()
	host.add_child(_editor)
	PageTurn.dissolve(host, motion)
	body.hide()
	_editor.closed.connect(_restore.bind(body, button, return_focus), CONNECT_ONE_SHOT)
	return _editor

func _restore(body: Control, button: BaseButton, return_focus: bool) -> void:
	_editor.queue_free()
	_editor = null
	body.show()
	if return_focus:
		button.grab_focus()

func dismiss() -> void:
	if active():
		_editor.close()
