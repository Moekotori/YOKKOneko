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
var selected_skin: Callable
var _selection_index := -1
var _round_skin := ""
var _override := ""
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
		widget.direction_changed.connect(set_direction)
		widget.adjusted.connect(_adjust)
		widget.dragged.connect(_drag)
		widget.unit_changed.connect(_change_unit)
		widget.fine_changed.connect(_change_fine)
		widget.nudged.connect(nudge)
	_restore()
	direction_changed.emit(direction)

func set_direction(index: int) -> void:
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
	return skin_group(chart.get("lanes", chart.get("keys", 0)), chart.get("format", "") in ["BMS", "BMSON", "PMS"])

func skin_group(keys: int, deck: bool) -> String:
	if deck:
		return "bms"
	return "7k" if keys == 7 else "mania"

func select_chart(chart: Dictionary) -> void:
	_selection = _group(chart)
	_selection_index = chart.get("index", -1)
	if not _in_round:
		refresh_skin()

func enter_round(chart: Dictionary, id := "") -> void:
	_in_round = true
	_round_skin = id
	_switch(_group(chart), id)

func leave_round() -> void:
	_in_round = false
	refresh_skin()

func refresh_skin() -> void:
	if _in_round:
		_switch(_profile, _round_skin)
		return
	var id := ""
	if _prefs.has_section("skins") and selected_skin.is_valid():
		id = selected_skin.call(_selection_index)
	_switch(_selection, id)

func _skin_key(group: String, id: String) -> String:
	return group + "_" + (id if id else "default")

func skin_speed(group: String, id: String) -> Dictionary:
	_remember()
	var key := _skin_key(group, id)
	var base := str(_prefs.get_value(group, "speed"))
	return {"base": base, "enabled": _prefs.has_section_key("skins", key),
		"value": str(_prefs.get_value("skins", key, base)), "unit": _prefs.get_value(group, "unit")}

func apply_skin(group: String, id: String, edited: bool, enabled: bool, value: String) -> void:
	if _in_round:
		_round_skin = id
	if edited:
		_remember()
		var key := _skin_key(group, id)
		if enabled:
			_prefs.set_value("skins", key, value)
		elif _prefs.has_section_key("skins", key):
			_prefs.erase_section_key("skins", key)
		_dirty = true
		# Do not write the previous model back over the edited slot.
		if key == _override:
			_override = key if enabled else ""
			_restore()
			speed_changed.emit()
	refresh_skin()
	save()

func _switch(group: String, id: String) -> void:
	var key := _skin_key(group, id)
	if not _prefs.has_section_key("skins", key):
		key = ""
	if group == _profile and key == _override:
		return
	_remember()
	_profile = group
	_override = key
	_restore()
	speed_changed.emit()

func _remember() -> void:
	if _override:
		_prefs.set_value("skins", _override, _model.SpeedText())
	else:
		_prefs.set_value(_profile, "speed", _model.SpeedText())
	_prefs.set_value(_profile, "unit", _units[_unit])

func _restore() -> void:
	var value: Variant = _prefs.get_value("skins", _override) if _override else _prefs.get_value(_profile, "speed")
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
	if _profile == "mania" and not _override:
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
