extends Node

signal speed_changed

const PREFS := "user://mania-scroll.cfg"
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
	if _persist:
		var prefs := ConfigFile.new()
		prefs.load(PREFS)
		var value: Variant = prefs.get_value("mania", "speed", model.ScrollSpeed())
		if value is float or value is int:
			model.RestoreScrollSpeed(float(value))
		elif value is String:
			model.RestoreSpeedText(value)
		_unit = maxi(0, _units.find(str(prefs.get_value("mania", "unit", "mania"))))
	for widget in _controls:
		widget.set_units(_units)
		widget.adjusted.connect(_adjust)
		widget.dragged.connect(_drag)
		widget.unit_changed.connect(_change_unit)
		widget.fine_changed.connect(_change_fine)
		widget.nudged.connect(nudge)
	_configure()

func _configure() -> void:
	var limits: PackedFloat64Array = _model.SpeedRange(_unit)
	for widget in _controls:
		widget.configure(limits, _unit, _fine)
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
	_model.RestoreScrollSpeed(speed)
	_edited()
	save()
	return not _persist or not _dirty

func save() -> void:
	if _persist and _dirty:
		var prefs := ConfigFile.new()
		prefs.set_value("mania", "speed", _model.SpeedText())
		prefs.set_value("mania", "unit", _units[_unit])
		_dirty = prefs.save(PREFS) != OK
		if _dirty:
			push_warning(tr("speed.save_error"))

func _exit_tree() -> void:
	save()
