extends PanelContainer
## Reuse the choices attached to the filter button. The popup never changes the query itself.

signal chosen(value: int)

const FilterButton := preload("res://pages/song_select/filter_button.gd")
const ROW_HEIGHT := 30
const VISIBLE_ROWS := 6
@onready var scroll: ScrollContainer = $Scroll
@onready var _rows: VBoxContainer = $Scroll/Rows
@onready var _step := ROW_HEIGHT + _rows.get_theme_constant("separation")
var _anchor: FilterButton

func _ready() -> void:
	scroll.gui_input.connect(_scroll_input)
	visibility_changed.connect(_show_choices)
	minimum_size_changed.connect(place)

static func style_row(row: Button) -> void:
	row.theme_type_variation = &"ChoiceRow"
	row.custom_minimum_size.y = ROW_HEIGHT
	row.alignment = HORIZONTAL_ALIGNMENT_LEFT
	row.icon_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	row.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	row.toggle_mode = true

func bind(button: FilterButton) -> void:
	_anchor = button
	scroll.custom_minimum_size.y = (mini(VISIBLE_ROWS, button.items.size()) - 1) * _step + ROW_HEIGHT
	for id: int in button.items:
		var row := Button.new()
		style_row(row)
		row.text = button.items[id]
		row.pressed.connect(chosen.emit.bind(id))
		_rows.add_child(row)
	button.item_rect_changed.connect(place)

func _show_choices() -> void:
	_anchor.expanded = is_visible_in_tree()
	if not _anchor.expanded:
		return
	var index := 0
	for id: int in _anchor.items:
		var row := _rows.get_child(index) as Button
		row.text = _anchor.items[id]
		row.button_pressed = id == _anchor.selected
		if row.button_pressed:
			row.grab_focus(true)
		index += 1
	place()
	if not scroll.sort_children.is_connected(_reveal_selection):
		# The scroll range is zero until the first layout has measured the rows.
		scroll.sort_children.connect(_reveal_selection, CONNECT_ONE_SHOT)
		scroll.queue_sort()

func _reveal_selection() -> void:
	var row := get_viewport().gui_get_focus_owner()
	if row and row.get_parent() == _rows:
		var above := floori((VISIBLE_ROWS - 1) * 0.5)
		scroll.set_deferred("scroll_vertical", maxi(0, row.get_index() - above) * _step)

func _scroll_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed \
			and event.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
		var direction := 1 if event.button_index == MOUSE_BUTTON_WHEEL_DOWN else -1
		scroll.scroll_vertical += roundi(direction * event.factor * _step)
		scroll.accept_event()

func place() -> void:
	place_below(self, _anchor)

static func place_below(menu: Control, anchor: Control) -> void:
	if not anchor or not menu.is_visible_in_tree():
		return
	var rect := anchor.get_global_rect()
	var minimum := menu.get_combined_minimum_size()
	menu.size = Vector2(maxf(rect.size.x, minimum.x), minimum.y)
	var bounds := menu.get_parent_control().get_global_rect().grow(-16)
	var x := clampf(rect.end.x - menu.size.x, bounds.position.x, bounds.end.x - menu.size.x)
	menu.global_position = Vector2(x, rect.end.y + 6)
