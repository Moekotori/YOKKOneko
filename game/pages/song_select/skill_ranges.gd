extends VBoxContainer

signal submitted(query: String)
const Names := preload("res://components/difficulty/pattern_names.gd")
const UI := preload("res://pages/song_select/palette.gd")
var _fields: Array[LineEdit] = []
var _catalog: Node
var _query := ""
var _sheet: Control
var _labels: Array[StringName] = []

func present(sheet: Control, catalog: Node, query: String, keys: int) -> void:
	_sheet = sheet
	_catalog = catalog
	_query = query
	_labels = [&"MSD"]
	for axis in Names.axes(keys):
		_labels.append(Names.key(axis))
	_labels.append_array([&"ranges.rate", &"ranges.acc"])
	var values: PackedFloat64Array = catalog.ReadSkillRanges(query)
	for i in _labels.size():
		var line := HBoxContainer.new()
		line.size_flags_horizontal = SIZE_EXPAND_FILL
		line.add_theme_constant_override("separation", 10)
		$Grid.add_child(line)
		_sheet.label(line, _labels[i], UI.LIGHT if i < 8 else UI.PINK, 20)
		_field(line, i * 2, values)
		var dash: Label = _sheet.label(line, "–", UI.MUTED)
		dash.size_flags_horizontal = SIZE_SHRINK_CENTER
		_field(line, i * 2 + 1, values)
		line.visible = OS.has_feature("windows") or i >= 8 or values[2 * i] >= 0 or values[2 * i + 1] >= 0
	resized.connect(_fit)
	_fit()
	_sheet.action("ranges.apply", apply, true)
	_sheet.action("ranges.clear", _clear)

func _fit() -> void:
	$Grid.columns = 2 if size.x >= 860 else 1

func _field(parent: Control, index: int, values: PackedFloat64Array) -> void:
	var input := LineEdit.new()
	input.custom_minimum_size = Vector2(104, 48)
	input.alignment = HORIZONTAL_ALIGNMENT_CENTER
	input.add_theme_font_size_override("font_size", 20)
	input.placeholder_text = "ranges.min" if index % 2 == 0 else "ranges.max"
	input.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER_DECIMAL
	input.select_all_on_focus = true
	input.max_length = 18
	if values[index] >= 0:
		input.text = String.num(values[index], 12)
	input.text_submitted.connect(func(_value: String) -> void: apply())
	parent.add_child(input)
	_fields.append(input)

func _clear() -> void:
	submitted.emit(_catalog.WithSkillRanges(_query, PackedFloat64Array(), true))

func _invalid(index: int) -> void:
	_sheet.status("ranges.invalid", [_labels[index / 2]])
	_fields[index].grab_focus()
	_fields[index].select_all()

func apply(pattern: Variant = null) -> void:
	var values := PackedFloat64Array()
	for i in _fields.size():
		var text := _fields[i].text.strip_edges().replace(",", ".")
		if text.is_empty():
			values.append(-1)
		elif not text.is_valid_float() or text.to_float() < 0:
			_invalid(i)
			return
		else:
			values.append(text.to_float())
	var invalid: int = _catalog.InvalidSkillRange(values)
	if invalid >= 0:
		_invalid(invalid * 2)
		return
	var query: String = _catalog.WithSkillRanges(_query, values, false)
	submitted.emit(_catalog.WithPattern(query, pattern) if pattern is String else query)
