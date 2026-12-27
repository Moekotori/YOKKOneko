extends PanelContainer
## Reuse the choices attached to the filter button. The popup never changes the query itself.

signal chosen(value: int)

const UI := preload("res://pages/song_select/palette.gd")
const FilterButton := preload("res://pages/song_select/filter_button.gd")
var _anchor: FilterButton
var _grid := GridContainer.new()
var _check := AtlasTexture.new()

func _ready() -> void:
	var panel := UI.panel(Color("1a1c30fc"), 9, Color("d3d7ff26"), 1, Color("05061680"), 12)
	panel.set_content_margin_all(5)
	add_theme_stylebox_override("panel", panel)
	_grid.add_theme_constant_override("h_separation", 6)
	_grid.add_theme_constant_override("v_separation", 2)
	add_child(_grid)
	_check.atlas = UI.SHEET
	var tile := UI.ICONS.find("check")
	_check.region = Rect2(tile % 8 * 72, floori(tile / 8.0) * 72, 72, 72)
	visibility_changed.connect(_show_choices)

func bind(button: FilterButton, columns: int) -> void:
	_anchor = button
	_grid.columns = columns
	var normal := UI.panel(Color.TRANSPARENT, 8)
	var over := UI.panel(Color("ffffff13"), 8)
	var current := UI.panel(Color("ff82aa25"), 8)
	var focus := UI.panel(Color.TRANSPARENT, 8, Color("ffb0cfaa"), 2)
	for box in [normal, over, current, focus]:
		box.content_margin_left = 16
		box.content_margin_right = 14
	for id: int in button.items:
		var row := Button.new()
		row.text = button.items[id]
		row.custom_minimum_size = Vector2(195, 42)
		row.size_flags_horizontal = SIZE_EXPAND_FILL
		row.alignment = HORIZONTAL_ALIGNMENT_LEFT
		row.icon_alignment = HORIZONTAL_ALIGNMENT_RIGHT
		row.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		row.toggle_mode = true
		row.add_theme_stylebox_override("normal", normal)
		row.add_theme_stylebox_override("hover", over)
		row.add_theme_stylebox_override("pressed", current)
		row.add_theme_stylebox_override("hover_pressed", current)
		row.add_theme_stylebox_override("focus", focus)
		row.add_theme_font_size_override("font_size", 17)
		row.add_theme_constant_override("icon_max_width", 22)
		row.add_theme_color_override("font_pressed_color", UI.PINK)
		row.add_theme_color_override("font_hover_pressed_color", UI.PINK.lightened(0.2))
		row.add_theme_color_override("icon_pressed_color", UI.PINK)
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
		row.icon = _check if row.button_pressed else null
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
