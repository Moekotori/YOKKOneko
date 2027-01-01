extends "res://components/formatted_label.gd"
## A narrow status line can elide an import error. Expose the entire reason
## to touch users as well as mouse users, without taking input during progress.

const Details := preload("res://components/issue_dialog.tscn")
var _dialog: AcceptDialog

func display(message: String, values: Array = [], after := "") -> void:
	if _dialog and _message != message:
		_dialog.hide()
	super(message, values, after)
	var available := _issue and not message.begins_with('["library.dropped"')
	mouse_filter = MOUSE_FILTER_STOP if available else MOUSE_FILTER_IGNORE
	mouse_default_cursor_shape = CURSOR_POINTING_HAND if available else CURSOR_ARROW

func _gui_input(event: InputEvent) -> void:
	if not _issue:
		return
	if event is InputEventScreenTouch and event.pressed or \
			event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
		accept_event()
		if not _dialog:
			_dialog = Details.instantiate()
			add_child(_dialog)
			hidden.connect(_dialog.hide)
		_dialog.set_reasons(PackedStringArray([_message]))
		_dialog.popup_centered()
