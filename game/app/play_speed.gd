extends Node

signal speed_changed
signal direction_changed(index: int)

enum Direction { SKIN, DOWN, UP }
var direction := Direction.SKIN

const PREFS := "user://mania-scroll.cfg"
const PROFILES := {"mania": "", "7k": "7K", "bms": "BMS"}
var _prefs := ConfigFile.new()
var _profile := "mania"
var _selection := "mania"
var _in_round := false
var _default_speed: float
var _model: RefCounted
var _persist := true
var _controls: Array
var _units: PackedStringArray
var _unit := 0
var _fine := false
var _dirty := false

func bind(model: RefCounted, controls: Array, persist := true) -> void:
	_model = model
	_persist = persist
	_controls = controls
	_units = model.SpeedUnits()
	_default_speed = model.ScrollSpeed()
	if _persist:
		_prefs.load(PREFS)
		var saved: Variant = _prefs.get_value("display", "direction", Direction.SKIN)
		if saved is int and saved in Direction.values():
			direction = saved
	# Snapshot legacy settings before the first edit, even for unvisited modes.
	for group: String in PROFILES:
		if not _prefs.has_section_key(group, "speed"):
			_prefs.set_value(group, "speed", _prefs.get_value("mania", "speed", model.SpeedText()))
		if not _prefs.has_section_key(group, "unit"):
			_prefs.set_value(group, "unit", _prefs.get_value("mania", "unit", "mania"))
	for widget in _controls:
		widget.set_units(_units)
		widget.set_direction(direction)
		widget.direction_changed.connect(_change_direction)
		widget.adjusted.connect(_adjust)
		widget.dragged.connect(_drag)
		widget.unit_changed.connect(_change_unit)
		widget.fine_changed.connect(_change_fine)
		widget.nudged.connect(nudge)
	_restore()
	direction_changed.emit(direction)

func _change_direction(index: int) -> void:
	if index == direction or index not in Direction.values():
		return
	direction = index as Direction
	_prefs.set_value("display", "direction", index)
	_dirty = true
	for widget in _controls:
		widget.set_direction(direction)
	direction_changed.emit(direction)
	speed_changed.emit()
	save()

func is_upscroll() -> bool:
	return direction == Direction.UP

func _group(chart: Dictionary) -> String:
	if chart.get("format", "") in ["BMS", "BMSON", "PMS"]:
		return "bms"
	return "7k" if chart.get("lanes", chart.get("keys", 0)) == 7 else "mania"

func select_chart(chart: Dictionary) -> void:
	_selection = _group(chart)
	if not _in_round:
		_switch(_selection)

func enter_round(chart: Dictionary) -> void:
	_in_round = true
	_switch(_group(chart))

func leave_round() -> void:
	_in_round = false
	_switch(_selection)

func _switch(group: String) -> void:
	if group == _profile:
		return
	_remember()
	_profile = group
	_restore()
	speed_changed.emit()

func _remember() -> void:
	_prefs.set_value(_profile, "speed", _model.SpeedText())
	_prefs.set_value(_profile, "unit", _units[_unit])

func _restore() -> void:
	var value: Variant = _prefs.get_value(_profile, "speed")
	_model.RestoreScrollSpeed(float(value) if value is float or value is int else _default_speed)
	if value is String:
		_model.RestoreSpeedText(value)
	_unit = maxi(0, _units.find(str(_prefs.get_value(_profile, "unit"))))
	_configure()

func _configure() -> void:
	var limits: PackedFloat64Array = _model.SpeedRange(_unit)
	for widget in _controls:
		widget.configure(limits, _unit, _fine, PROFILES[_profile])
	_display()

func _change_unit(index: int) -> void:
	_unit = index
	_dirty = true
	_configure()

func _change_fine(enabled: bool) -> void:
	_fine = enabled
	_configure()

func chart_window_ms(rate: float) -> float:
	return _model.ChartWindowMs(rate)

func _adjust(value: float, source: int) -> void:
	_model.SetScrollSpeed(value, source)
	_edited()

func _drag(value: float) -> void:
	_model.SetRailSpeed(value, _unit, _fine)
	_edited()

func _display() -> void:
	var values: PackedFloat64Array = _model.EquivalentSpeeds()
	var speed: float = _model.ScrollSpeed()
	for widget in _controls:
		widget.display(values, speed)

func _edited() -> void:
	_dirty = true
	_display()
	speed_changed.emit()

func shortcut(action: String) -> bool:
	if action not in ["slower", "faster"]:
		return false
	nudge(-1 if action == "slower" else 1)
	return true

func nudge(direction: int) -> void:
	_model.NudgeSpeed(direction, _unit, _fine)
	_edited()

func import_mania(speed: float) -> bool:
	# osu! supplies one global Mania value. Never overwrite the active 7K or BMS speed.
	var active: float = _model.ScrollSpeed()
	_model.RestoreScrollSpeed(speed)
	if _profile == "mania":
		_edited()
	else:
		_prefs.set_value("mania", "speed", _model.SpeedText())
		_model.RestoreScrollSpeed(active)
		_dirty = true
	save()
	return not _persist or not _dirty

func save() -> void:
	if _persist and _dirty:
		_remember()
		_dirty = _prefs.save(PREFS) != OK
		if _dirty:
			push_warning(tr("speed.save_error"))

func _exit_tree() -> void:
	save()
