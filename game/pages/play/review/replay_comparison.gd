extends VBoxContainer
## Show the file header next to the independent judgement of the played inputs.

const UI := preload("res://pages/song_select/palette.gd")
var _rows: Array = []
var _vertical := false

func present(comparison: Dictionary) -> void:
	_rows = comparison.metrics
	_layout()
	var changed := _rows.any(func(item: Dictionary) -> bool: return item.recorded != item.computed)
	$Note.visible = comparison.legacy or changed
	$Note.text = "replays.legacy_scale" if comparison.legacy else "replays.millisecond"
	if not resized.is_connected(_resize):
		resized.connect(_resize)

func _resize() -> void:
	if _vertical != _compact():
		_layout()

func _compact() -> bool:
	return size.x < _rows.size() * 94.0 + 80.0

func _layout() -> void:
	for child in %Grid.get_children():
		%Grid.remove_child(child)
		child.queue_free()
	_vertical = _compact()
	%Grid.columns = 3 if _vertical else _rows.size() + 1
	var titles := ["", "trial.original", "replays.recomputed"]
	for row in (_rows.size() + 1 if _vertical else 3):
		for col in %Grid.columns:
			var metric: int = (row if _vertical else col) - 1
			var source: int = col if _vertical else row
			if metric < 0:
				_cell(titles[source], UI.MUTED, col == 0)
				continue
			var item: Dictionary = _rows[metric]
			if source == 0:
				_cell(item.label, UI.MUTED, col == 0)
				continue
			var number: float = item.recorded if source == 1 else item.computed
			var accent: bool = source == 2 and item.recorded != item.computed
			_cell("%.5f%%" % (number * 100) if item.percent else str(int(number)),
				UI.PINK if accent else UI.LIGHT, false, item.percent)

func _cell(caption: String, tint: Color, left: bool, wide := false) -> void:
	var label := Label.new()
	label.text = caption
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT if left else HORIZONTAL_ALIGNMENT_RIGHT
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	label.add_theme_color_override("font_color", tint)
	label.add_theme_font_size_override("font_size", 18 if wide or _vertical else 19)
	%Grid.add_child(label)
