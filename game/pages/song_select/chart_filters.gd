extends PanelContainer
## Keep the list open so one click per feature is enough to combine them.

signal changed(field: String, state: int)

const FilterButton := preload("res://pages/song_select/filter_button.gd")
var _anchor: FilterButton

func _ready() -> void:
	for button: Button in $Rows.get_children():
		button.theme_type_variation = &"ChoiceRow"
		button.custom_minimum_size = Vector2(212, 46)
		button.alignment = HORIZONTAL_ALIGNMENT_LEFT
		button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		button.toggle_mode = true
		button.pressed.connect(_choose.bind(button))
	minimum_size_changed.connect(place)

func bind(button: FilterButton) -> void:
	_anchor = button
	_anchor.item_rect_changed.connect(place)
	visibility_changed.connect(_opened)

func _opened() -> void:
	_anchor.expanded = is_visible_in_tree()
	if _anchor.expanded:
		place()
		for button: Button in $Rows.get_children():
			if button.button_pressed:
				button.grab_focus()
				break

func place() -> void:
	if not _anchor or not is_visible_in_tree():
		return
	size = get_combined_minimum_size()
	var rect := _anchor.get_global_rect()
	var right := get_parent_control().get_global_rect().end.x - 16
	global_position = Vector2(minf(rect.position.x - 7, right - size.x), rect.end.y + 6)

func present(flags: Dictionary) -> void:
	var count := flags.values().count(1)
	_anchor.select(count)
	for button: Button in $Rows.get_children():
		var checked: bool = count == 0 if button == $Rows/All else flags.get(button.name.to_lower(), -1) == 1
		button.set_pressed_no_signal(checked)
		button.icon = theme.get_icon("checked" if checked else "unchecked", "PopupMenu")

func _choose(button: Button) -> void:
	if button == $Rows/All:
		button.set_pressed_no_signal(true)
		changed.emit("", -1)
	else:
		changed.emit(button.name.to_lower(), 1 if button.button_pressed else -1)
