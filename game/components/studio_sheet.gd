extends ColorRect
## Modal frame for menu tools. Each owner supplies its own rows and actions.
signal dismissed
const UI := preload("res://pages/song_select/palette.gd")
@onready var items: VBoxContainer = $Panel/Column/Scroll/Items
@onready var actions: HFlowContainer = $Panel/Column/Actions
@onready var note: Label = $Panel/Column/Note
var _origin: Control
var _desired := Vector2(970,716)
var _animation: Tween

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	$Panel/Column/Top/Close.pressed.connect(close)
	resized.connect(_fit)
	var local := theme.duplicate() as Theme
	local.set_stylebox("focus", "Button", UI.panel(Color.TRANSPARENT, 14, UI.PINK))
	theme = local

func present(title: String, hint := "", dimensions := Vector2(970,716), motion := true) -> void:
	clear_rows()
	for child in actions.get_children():
		actions.remove_child(child)
		child.queue_free()
	status("")
	$Panel/Column/Top/Title.text = title
	note.text = hint
	note.visible = not hint.is_empty()
	$Panel/Column/Scroll.scroll_vertical = 0
	_desired = dimensions
	if not visible:
		_origin = get_viewport().gui_get_focus_owner()
	show()
	_fit()
	if _animation:
		_animation.kill()
	$Panel.modulate.a = 1
	$Panel.scale = Vector2.ONE
	if motion:
		_animation = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_animation.tween_property($Panel, "scale", Vector2.ONE, 0.19).from(Vector2(0.965,0.965))
		_animation.tween_property($Panel, "modulate:a", 1.0, 0.16).from(0.1)
	$Panel/Column/Top/Close.grab_focus()

func _fit() -> void:
	var actual := _desired.min(size - Vector2(48,48)).max(Vector2(200,230))
	$Panel.size = actual
	$Panel.position = (size - actual) * 0.5
	$Panel.pivot_offset = actual * 0.5

func status(message: String) -> void:
	$Panel/Column/Status.text = message
	$Panel/Column/Status.visible = not message.is_empty()

func clear_rows() -> void:
	for child in items.get_children():
		items.remove_child(child)
		child.queue_free()

func close() -> void:
	if not visible:
		return
	hide()
	if is_instance_valid(_origin) and _origin.is_visible_in_tree():
		_origin.grab_focus()
	dismissed.emit()

func _input(event: InputEvent) -> void:
	if is_visible_in_tree() and event is InputEventKey and event.pressed and event.keycode == KEY_ESCAPE:
		get_viewport().set_input_as_handled()
		close()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		close()

func row() -> HBoxContainer:
	var line := HBoxContainer.new()
	line.add_theme_constant_override("separation", 14)
	line.custom_minimum_size.y = 54
	items.add_child(line)
	return line

func label(parent: Control, caption: String, color := UI.LIGHT, pixels := 22) -> Label:
	var text := Label.new()
	parent.add_child(text)
	text.text = caption
	text.size_flags_horizontal = SIZE_EXPAND_FILL
	text.add_theme_color_override("font_color", color)
	text.add_theme_font_size_override("font_size", pixels)
	text.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	return text

func button(parent: Control, caption: String, handler: Callable, highlight := false) -> Button:
	var control := Button.new()
	parent.add_child(control)
	control.text = caption
	control.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	control.custom_minimum_size.y = 54
	if highlight:
		control.add_theme_color_override("font_color", UI.PINK)
	if handler.is_valid():
		control.pressed.connect(handler)
	return control

func action(caption: String, handler: Callable, highlight := false) -> Button:
	return button(actions, caption, handler, highlight)
