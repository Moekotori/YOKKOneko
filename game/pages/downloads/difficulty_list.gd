extends VBoxContainer
## Rows are sorted in the bridge. Keep their original indices for the download.
signal chosen(map: Dictionary)
const Row := preload("res://pages/downloads/difficulty_row.gd")
var _selected := -1

func present(maps: Array, game: String, motion: bool) -> void:
	clear()
	visible = not maps.is_empty()
	if not visible:
		return
	var group := ButtonGroup.new()
	var scale_end := 40.0 if game == "Quaver" else (15.0 if game == "Bms" else 10.0)
	for map: Dictionary in maps:
		scale_end = maxf(scale_end, ceilf(map.rating))
	for map: Dictionary in maps:
		var row := Row.new()
		row.configure(map, game, motion, scale_end)
		row.button_group = group
		add_child(row)
		row.pressed.connect(_select.bind(row, map))
		row.focus_entered.connect(_select.bind(row, map))
	var first := get_child(0) as BaseButton
	first.grab_focus()

func clear() -> void:
	_selected = -1
	for child in get_children():
		remove_child(child)
		child.queue_free()

func _select(row: BaseButton, map: Dictionary) -> void:
	if _selected == row.get_index():
		return
	_selected = row.get_index()
	row.button_pressed = true
	chosen.emit(map)
