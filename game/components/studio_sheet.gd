extends ColorRect
## Modal frame for menu tools. Each owner supplies its own rows and actions.
signal dismissed
const UI := preload("res://pages/song_select/palette.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const FormattedLabel := preload("res://components/formatted_label.gd")
const FormattedButton := preload("res://components/formatted_button.gd")
@onready var items: VBoxContainer = $Panel/Column/Scroll/Items
@onready var actions: HFlowContainer = $Panel/Column/Actions
@onready var heading: FormattedLabel = $Panel/Column/Top/Title
@onready var note: FormattedLabel = $Panel/Column/Note
var _origin: Control
var _desired := Vector2(970,716)
var _section := ""
@onready var _content := preload("res://components/motion/reveal.gd").new($Panel/Column)
@onready var _entrance := preload("res://components/panel_entrance.gd").new(self, $Panel)

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	$Panel/Column/Top/Close.pressed.connect(close)
	resized.connect(_fit)
	var local := theme.duplicate() as Theme
	local.set_stylebox("focus", "Button", UI.panel(Color.TRANSPARENT, 14, UI.PINK))
	theme = local

func add_header_action(control: Control) -> void:
	$Panel/Column/HeaderActions.add_child(control)
	$Panel/Column/HeaderActions.show()

func present(title: String, hint := "", dimensions := Vector2(970,716), motion := true,
		bar_theme: Theme = null) -> void:
	var opening := not visible
	var switching := not opening and (_section != title or _desired != dimensions)
	# Preserve the old bounds when changing between sheets of different sizes.
	# The opening preference also applies to subpages opened without an entrance.
	if switching and is_visible_in_tree() and _desired != dimensions:
		PageTurn.dissolve(self, true)
	clear_rows()
	for child in actions.get_children():
		actions.remove_child(child)
		child.queue_free()
	_set_bars(bar_theme, hint)
	status("")
	heading.display(title)
	note.display(hint)
	note.visible = bar_theme == null and not hint.is_empty()
	$Panel/Column/Scroll.scroll_vertical = 0
	_desired = dimensions
	if opening:
		_origin = get_viewport().gui_get_focus_owner()
	show()
	_fit()
	# Subpages reuse the sheet. A refresh of the current section (e.g. a room poll)
	# must not restart its entrance or discard the opening motion preference.
	if opening:
		_entrance.play(motion)
	elif switching:
		_content.play(0.55, 0.18)
	_section = title
	$Panel/Column/Top/Close.grab_focus()

func _set_bars(style: Theme, hint: String) -> void:
	var inline_hint: Label = $Panel/Column/Top/Hint
	inline_hint.visible = style != null and not hint.is_empty()
	$Panel/Column/Top/Divider.visible = inline_hint.visible
	inline_hint.text = hint
	inline_hint.tooltip_text = hint
	if $Panel.theme == style:
		return
	$Panel.theme = style
	var compact := style != null
	$Shade.visible = compact
	self_modulate.a = 0.0 if compact else 1.0
	var column: VBoxContainer = $Panel/Column
	var inset := Vector2.ZERO if compact else Vector2(38, 29)
	column.offset_left = inset.x
	column.offset_top = inset.y
	column.offset_right = -inset.x
	column.offset_bottom = -inset.y
	column.add_theme_constant_override("separation", 0 if compact else 17)
	$Panel/Column/Top/Symbol.visible = compact
	$Panel/Column/Top/Symbol/Icon.texture = style.get_icon("symbol", "Sheet") if compact else null
	heading.size_flags_horizontal = SIZE_FILL if compact else SIZE_EXPAND_FILL
	heading.text_overrun_behavior = TextServer.OVERRUN_NO_TRIMMING if compact else TextServer.OVERRUN_TRIM_ELLIPSIS
	heading.theme_type_variation = &"" if compact else &"Hero"
	heading.add_theme_font_size_override("font_size", 22 if compact else 40)
	var dismiss: Button = $Panel/Column/Top/Close
	dismiss.theme_type_variation = &"Tool" if compact else &""
	dismiss.custom_minimum_size = Vector2(76, 64) if compact else Vector2(58, 54)
	dismiss.text = "" if compact else "×"
	dismiss.icon = style.get_icon("close", "Sheet") if compact else null
	dismiss.icon_alignment = HORIZONTAL_ALIGNMENT_CENTER

func _fit() -> void:
	var actual := _desired.min(size - Vector2(48,48)).max(Vector2(200,230))
	$Panel.size = actual
	$Panel.position = (size - actual) * 0.5

func fit_height(height: float) -> void:
	_desired.y = height
	_fit()

func reveal_item(item: Control) -> void:
	$Panel/Column/Scroll.ensure_control_visible(item)

func status(message: String, fields: Array = [], after := "") -> void:
	$Panel/Column/Status.display(message, fields, after)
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

func row(line := HBoxContainer.new()) -> HBoxContainer:
	line.add_theme_constant_override("separation", 14)
	line.custom_minimum_size.y = 54
	items.add_child(line)
	return line

func label(parent: Control, caption: String, color := UI.LIGHT, pixels := 22, fields: Array = []) -> Label:
	var text := FormattedLabel.new()
	parent.add_child(text)
	text.display(caption, fields)
	text.size_flags_horizontal = SIZE_EXPAND_FILL
	text.add_theme_color_override("font_color", color)
	text.add_theme_font_size_override("font_size", pixels)
	text.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	return text

func paragraph(parent: Control, caption: String, color := UI.MUTED, pixels := 18, fields: Array = []) -> Label:
	var text := label(parent, caption, color, pixels, fields)
	text.text_overrun_behavior = TextServer.OVERRUN_NO_TRIMMING
	text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	return text

func button(parent: Control, caption: String, handler: Callable, highlight := false, fields: Array = []) -> Button:
	var control := Button.new() if fields.is_empty() else FormattedButton.new()
	parent.add_child(control)
	if fields.is_empty():
		control.text = caption
	else:
		control.display(caption, fields)
	control.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	control.custom_minimum_size.y = 54
	if highlight:
		control.add_theme_color_override("font_color", UI.PINK)
	if handler.is_valid():
		control.pressed.connect(handler)
	return control

func action(caption: String, handler: Callable, highlight := false, fields: Array = []) -> Button:
	return button(actions, caption, handler, highlight, fields)
