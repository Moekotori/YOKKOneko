extends PanelContainer
## Reuse the choices attached to the filter button. The popup never changes the query itself.

signal chosen(value: int)

const Menu := preload("res://components/dropdown/menu.tres")
const FilterButton := preload("res://pages/song_select/filter_button.gd")
var _anchor: FilterButton
var _grid := GridContainer.new()

func _ready() -> void:
	theme = Menu
	theme_type_variation = &"ChoiceMenu"
	_grid.add_theme_constant_override("h_separation", 6)
	_grid.add_theme_constant_override("v_separation", 2)
	add_child(_grid)
	visibility_changed.connect(_show_choices)

func bind(button: FilterButton, columns: int) -> void:
	_anchor = button
	_grid.columns = columns
	for id: int in button.items:
		var row := Button.new()
		row.theme_type_variation = &"ChoiceRow"
		row.text = button.items[id]
		row.custom_minimum_size = Vector2(195, 46)
		row.size_flags_horizontal = SIZE_EXPAND_FILL
		row.alignment = HORIZONTAL_ALIGNMENT_LEFT
		row.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		row.toggle_mode = true
		row.pressed.connect(chosen.emit.bind(id))
		_grid.add_child(row)
	button.item_rect_changed.connect(place)

func _show_choices() -> void:
	_anchor.expanded = is_visible_in_tree()
	if not _anchor.expanded:
		return
	var index := 0
	for id: int in _anchor.items:
		var row := _grid.get_child(index) as Button
		row.text = _anchor.items[id]
		row.button_pressed = id == _anchor.selected
		row.icon = Menu.get_icon("radio_checked" if row.button_pressed else "radio_unchecked", "PopupMenu")
		if row.button_pressed:
			row.grab_focus()
		index += 1
	place()

func place() -> void:
	if not is_visible_in_tree():
		return
	var rect := _anchor.get_global_rect()
	size = Vector2(maxf(rect.size.x, get_combined_minimum_size().x), get_combined_minimum_size().y)
	var x := minf(rect.position.x - 7, get_parent_control().get_global_rect().end.x - size.x - 16)
	global_position = Vector2(x, rect.end.y + 6)
