extends RefCounted
## Only an explicit save copies the current time bounds to the StartPos list.
signal save_requested(span: Vector2i, title: String)
signal launch(index: int, chart: Dictionary)

const Rail := preload("res://pages/song_select/chart_rail.gd")
const UI := preload("res://pages/song_select/palette.gd")
const Controls := preload("res://pages/settings/drawer_panel.tres")
const Switch := preload("res://pages/settings/switch.gd")
var _sheet: Control
var _name: LineEdit
var _start: SpinBox
var _stop: SpinBox
var _loop: Switch
var _rail: Rail
var _caption: Label
var _index := -1

static func end_exclusive(chart: Dictionary) -> int:
	return clampi(int(chart.get("end_ms", chart.get("length", 0) * 1000)) + 1, 1, 86400001)

func open(sheet: Control, chart: Dictionary, motion: bool, profile: Dictionary = {},
		first := -1.0, last := -1.0, loop := false, can_save := false) -> void:
	_sheet = sheet
	var end := end_exclusive(chart)
	sheet.present("studio.practice", "studio.practice_tip", Vector2(920, 708 if can_save else 644), motion)
	_index = chart.index
	_rail = Rail.new()
	_rail.name = "PracticeGraph"
	_rail.practice = true
	_rail.custom_minimum_size.y = 110
	_rail.mouse_default_cursor_shape = Control.CURSOR_CROSS
	_rail.hide()
	_rail.region_selected.connect(_range)
	_rail.preview_changed.connect(_inspect)
	sheet.items.add_child(_rail)
	_caption = sheet.label(sheet.items, "progress.legend", UI.MUTED, 19)
	_caption.hide()
	_start = _time("studio.from", 0, (end - 1) / 1000.0, 0)
	_stop = _time("studio.to", 0.001, end / 1000.0, end / 1000.0)
	_start.value_changed.connect(_highlight)
	_stop.value_changed.connect(_highlight)
	load_progress(_index, profile)
	if first >= 0:
		_range(first, last if last > first else _stop.max_value)
	var row: HBoxContainer = sheet.row()
	sheet.label(row, "studio.loop")
	_loop = Switch.new()
	_loop.set_pressed_no_signal(loop)
	_loop.theme = Controls
	_loop.motion_enabled = motion
	_loop.custom_minimum_size = Vector2(76, 52)
	_loop.accessibility_name = "studio.loop"
	_loop.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	row.add_child(_loop)
	sheet.action("studio.full", _full)
	if can_save:
		var names: HBoxContainer = sheet.row()
		sheet.label(names, "startpos.label")
		_name = LineEdit.new()
		_name.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		_name.placeholder_text = "startpos.name"
		_name.max_length = 64
		_name.text_changed.connect(func(_text: String) -> void: _sheet.status(""))
		_name.text_submitted.connect(func(_text: String) -> void: _save())
		names.add_child(_name)
		sheet.action("startpos.save_range", _save)
	sheet.action("studio.start", _launch.bind(chart), true).grab_focus()

func load_progress(index: int, profile: Dictionary) -> void:
	if index != _index or profile.is_empty() or not is_instance_valid(_rail) or not _rail.is_inside_tree() or not _sheet.visible:
		return
	_rail.configure(profile, _stop.max_value)
	_rail.show()
	_caption.show()
	_highlight(0)

func _highlight(_value: float) -> void:
	_sheet.status("")
	_rail.highlight(_start.value, _stop.value)

func _inspect(fraction: float) -> void:
	_caption.text = "progress.legend" if fraction < 0 else UI.clock(fraction * _stop.max_value) + "     " + _rail.readout(fraction)

func _range(first: float, last: float) -> void:
	_start.value = first
	_stop.value = maxf(last, _start.value + 0.001)
	_sheet.status("")

func _time(caption: String, low: float, high: float, initial: float) -> SpinBox:
	var row: HBoxContainer = _sheet.row()
	_sheet.label(row, caption)
	var slider := HSlider.new()
	slider.theme = Controls
	slider.custom_minimum_size = Vector2(132, 46)
	slider.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	slider.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	slider.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	slider.accessibility_name = caption
	slider.min_value = low
	slider.max_value = high
	slider.step = 0.001
	slider.value = initial
	row.add_child(slider)
	var number := SpinBox.new()
	number.custom_minimum_size = Vector2(178, 52)
	number.suffix = "s"
	number.get_line_edit().select_all_on_focus = true
	number.accessibility_name = caption
	row.add_child(number)
	slider.share(number)
	return number

func _full() -> void:
	_start.value = _start.min_value
	_stop.value = _stop.max_value
	_sheet.status("")

func _read_range() -> Vector2i:
	for field: SpinBox in [_start, _stop]:
		if field.get_line_edit().has_focus():
			field.apply()
	var first := roundi(_start.value * 1000)
	var last := roundi(_stop.value * 1000)
	if first >= last:
		_sheet.status("studio.range_error")
		return Vector2i(-1, -1)
	return Vector2i(first, last)

func _save() -> void:
	var span := _read_range()
	if span.x >= 0:
		save_requested.emit(span, _name.text.strip_edges())
		_sheet.status("startpos.saved")

func _launch(chart: Dictionary) -> void:
	var span := _read_range()
	if span.x < 0:
		return
	var loop := _loop.button_pressed
	_sheet.close()
	start_range(span.x, span.y, chart, loop)

func start_range(first: int, last: int, chart: Dictionary, loop: bool) -> void:
	launch.emit(chart.index, chart.merged({"from": first, "to": last, "loop": loop}, true))
