extends RefCounted
## Only an explicit save copies the current time bounds to the StartPos list.
signal launch(index: int, chart: Dictionary)

const Bars := preload("res://pages/song_select/practice/theme.tres")
const Editor := preload("res://pages/song_select/practice/editor.tscn")
const UI := preload("res://pages/song_select/palette.gd")
var save_range: Callable
var _sheet: Control
var _editor: Control
var _name: LineEdit
var _start: HSlider
var _stop: HSlider
var _loop: CheckButton
var _rail: Control
var _save_button: Button
var _play_button: Button
var _height: int
var _index := -1

static func end_exclusive(chart: Dictionary) -> int:
	return clampi(int(chart.get("end_ms", chart.get("length", 0) * 1000)) + 1, 1, 86400001)

func open(sheet: Control, chart: Dictionary, motion: bool, profile: Dictionary = {},
		first := -1.0, last := -1.0, loop := false, can_save := false,
		player: Control = null, configure_field := Callable()) -> void:
	_sheet = sheet
	_index = chart.index
	_save_button = null
	_height = 754 if can_save else 682
	sheet.present("studio.practice", "studio.practice_tip", Vector2(1352, _height), motion, Bars)
	_editor = Editor.instantiate()
	sheet.items.add_child(_editor)
	_editor.setup(chart, end_exclusive(chart), loop, motion, can_save, player, configure_field)
	_rail = _editor.graph
	_rail.region_selected.connect(_range)
	_editor.rests.selected.connect(_range)
	_start = _editor.start
	_stop = _editor.stop
	_loop = _editor.looping
	_name = _editor.title_field
	_start.value_changed.connect(_highlight)
	_stop.value_changed.connect(_highlight)
	var full: Button = sheet.action("studio.full", _full)
	_icon(full, "expand")
	full.theme_type_variation = &"FooterTool"
	full.custom_minimum_size = Vector2(126, 64)
	if can_save:
		_name.text_changed.connect(_clear_status)
		_name.text_submitted.connect(_submit)
		_save_button = sheet.action("startpos.save_range", _save)
		_save_button.theme_type_variation = &"FooterTool"
		_save_button.custom_minimum_size = Vector2(162, 64)
		_icon(_save_button, "plus")
	var space := Control.new()
	space.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	sheet.actions.add_child(space)
	var play: Button = sheet.action("studio.start", _launch.bind(chart))
	play.custom_minimum_size = Vector2(212, 64)
	play.icon = Bars.get_icon("forward", "Sheet")
	play.add_theme_constant_override("icon_max_width", 24)
	play.add_theme_constant_override("h_separation", 12)
	play.icon_alignment = HORIZONTAL_ALIGNMENT_RIGHT
	play.theme_type_variation = &"Launch"
	_play_button = play
	load_progress(_index, profile)
	if first >= 0:
		_range(first, last if last > first else _stop.max_value)
	play.grab_focus()

func _icon(button: Button, glyph: String) -> void:
	var slot := UI.ICONS.find(glyph)
	var icon := AtlasTexture.new()
	icon.atlas = UI.SHEET
	icon.region = Rect2(slot % 8 * 72, floori(slot / 8.0) * 72, 72, 72)
	button.icon = icon
	button.add_theme_constant_override("icon_max_width", 21)
	button.add_theme_constant_override("h_separation", 10)

func load_progress(index: int, profile: Dictionary) -> void:
	if index != _index or profile.is_empty() or not is_instance_valid(_editor) or not _editor.is_visible_in_tree():
		return
	_editor.load_profile(profile)
	_sheet.fit_height(_height + (54 if _editor.rests.visible else 0))
	_sync_rest()

func _sync_rest() -> void:
	var rests: Control = _editor.rests
	rests.highlight(roundi(_start.value * 1000), roundi(_stop.value * 1000))
	_play_button.text = "practice.following" if rests.inside_rest() else "studio.start"
	if _save_button:
		_save_button.disabled = rests.inside_rest()

func _clear_status(_text: String) -> void:
	if _save_button and _save_button.text == "startpos.saved":
		_save_button.text = "startpos.save_range"
		_icon(_save_button, "plus")
	_sheet.status("")

func _submit(_text: String) -> void:
	_save()

func _highlight(_value: float) -> void:
	_editor.bounds_changed()
	_sync_rest()
	_clear_status("")
	if _start.value >= _stop.value:
		_sheet.status("studio.range_error")

func _range(first: float, last: float) -> void:
	_start.set_value_no_signal(first)
	_stop.set_value_no_signal(maxf(last, _start.value + 0.001))
	_highlight(first)

func _full() -> void:
	_range(0, _stop.max_value)

func _read_range() -> Vector2i:
	var first := roundi(_start.value * 1000)
	var last := roundi(_stop.value * 1000)
	if first >= last:
		_sheet.status("studio.range_error")
		return Vector2i(-1, -1)
	return Vector2i(first, last)

func _save() -> void:
	if _editor.rests.inside_rest():
		return
	var span := _read_range()
	if span.x >= 0:
		var saved := save_range.is_valid() and bool(save_range.call(span, _name.text.strip_edges()))
		if saved:
			_save_button.text = "startpos.saved"
			_icon(_save_button, "check")
			_sheet.status("")
		else:
			_sheet.status("studio.save_error")

func _launch(chart: Dictionary) -> void:
	if _editor.rests.inside_rest():
		_editor.rests.select_following()
		return
	var span := _read_range()
	if span.x < 0:
		return
	var loop := _loop.button_pressed
	_sheet.close()
	start_range(span.x, span.y, chart, loop)

func start_range(first: int, last: int, chart: Dictionary, loop: bool) -> void:
	launch.emit(chart.index, chart.merged({"from": first, "to": last, "loop": loop}, true))
