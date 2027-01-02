extends "res://components/issue_label.gd"
## The whole notification can reveal the file. Its close button consumes its own clicks.
@export var surface: Control
var _path := ""

func _ready() -> void:
	if surface:
		surface.gui_input.connect(_open)

func display(message: String, values: Array = [], after := "") -> void:
	_path = values[0] if message == "take.saved" and values.size() == 1 and not OS.has_feature("mobile") else ""
	super(message, values, "take.open_folder" if _path else after)
	var target := surface if surface else self
	if not _path.is_empty():
		target.mouse_filter = MOUSE_FILTER_STOP
		target.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		target.tooltip_text = _path
	elif surface:
		surface.mouse_default_cursor_shape = CURSOR_ARROW
		surface.tooltip_text = ""
	elif not mirror_tooltip:
		tooltip_text = ""

func _gui_input(event: InputEvent) -> void:
	if _path:
		_open(event)
	else:
		super(event)

func _open(event: InputEvent) -> void:
	if _path.is_empty() or not is_visible_in_tree():
		return
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
		accept_event()
		var native_path := _path.replace("/", "\\") if OS.has_feature("windows") else _path
		if OS.shell_show_in_file_manager(native_path) != OK and OS.shell_open(native_path.get_base_dir()) != OK:
			display("take.open_failed", [_path])
