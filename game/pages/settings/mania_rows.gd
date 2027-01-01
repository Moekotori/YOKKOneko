extends HBoxContainer
## Pick one additional mania layout at a time. Split wide rows between hands.
signal switched
const Mania := preload("res://app/mania_bindings.gd")
const Choice := preload("res://components/dropdown/field.tscn")
var _picker := Choice.instantiate() as OptionButton
var _rows := {}

func setup(add_cap: Callable) -> void:
	add_theme_constant_override("separation", 12)
	_picker.custom_minimum_size = Vector2(136, 46)
	_picker.size_flags_vertical = SIZE_SHRINK_CENTER
	add_child(_picker)
	for id: String in Mania.EXTRA:
		var width := id.to_int()
		_picker.add_item(id, width)
		var grid := GridContainer.new()
		grid.columns = width if width <= 10 else (width + 1) >> 1
		grid.size_flags_horizontal = SIZE_EXPAND_FILL
		grid.add_theme_constant_override("h_separation", 6)
		grid.add_theme_constant_override("v_separation", 6)
		add_child(grid)
		_rows[id] = grid
		for i in width:
			add_cap.call(grid, id, i)
			var button := grid.get_child(i) as Button
			button.custom_minimum_size = Vector2(0, 43)
			button.size_flags_horizontal = SIZE_EXPAND_FILL
			button.clip_text = true
	_picker.item_selected.connect(func(index: int) -> void:
		select(_picker.get_item_text(index))
		switched.emit()
	)
	select("6K")

func select(id: String) -> void:
	if not _rows.has(id):
		return
	_picker.select(_picker.get_item_index(id.to_int()))
	for bank: String in _rows:
		_rows[bank].visible = bank == id
