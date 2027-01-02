extends PanelContainer
## Keep the list open so one click per feature is enough to combine them.

signal changed(field: String, state: int)

const FilterButton := preload("res://pages/song_select/filter_button.gd")
const FilterMenu := preload("res://pages/song_select/filter_menu.gd")
var _anchor: FilterButton

func _ready() -> void:
	for button: Button in $Rows.get_children():
		FilterMenu.style_row(button)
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
				button.grab_focus(true)
				break

func place() -> void:
	FilterMenu.place_below(self, _anchor)

func present(flags: Dictionary) -> void:
	var count := flags.values().count(1)
	_anchor.select(count)
	for button: Button in $Rows.get_children():
		var checked: bool = count == 0 if button == $Rows/All else flags.get(button.name.to_lower(), -1) == 1
		button.set_pressed_no_signal(checked)

func _choose(button: Button) -> void:
	if button == $Rows/All:
		button.set_pressed_no_signal(true)
		changed.emit("", -1)
	else:
		changed.emit(button.name.to_lower(), 1 if button.button_pressed else -1)
