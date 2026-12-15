extends Node

const PREFS := "user://mania-scroll.cfg"
var _field: Control
var _controls: Array
var _limits: PackedFloat64Array
var _cmod := false
var _fine := false
var _dirty := false

func bind(field: Control, controls: Array) -> void:
	_field = field
	_controls = controls
	var prefs := ConfigFile.new()
	prefs.load(PREFS)
	var value: Variant = prefs.get_value("mania", "speed", field.ScrollSpeed())
	if value is float or value is int:
		field.RestoreScrollSpeed(float(value))
	_cmod = prefs.get_value("mania", "unit", "mania") == "cmod"
	for widget in _controls:
		widget.adjusted.connect(_adjust)
		widget.unit_changed.connect(_change_unit)
		widget.fine_changed.connect(_change_fine)
		widget.nudged.connect(nudge)
	_configure()

func _configure() -> void:
	_limits = _field.SpeedRange(_cmod)
	for widget in _controls:
		widget.configure(_limits, _cmod, _fine)
	_display()

func _change_unit(cmod: bool) -> void:
	_cmod = cmod
	_dirty = true
	_configure()

func _change_fine(enabled: bool) -> void:
	_fine = enabled
	_configure()

func _adjust(value: float) -> void:
	_field.SetScrollSpeed(value, _cmod)
	_dirty = true
	_display()

func _display() -> void:
	var value: float = _field.DisplaySpeed(_cmod)
	for widget in _controls:
		widget.display(value)

func nudge(direction: int, shift := false) -> void:
	var step := _limits[2] if _fine or shift else _limits[3]
	var current: float = _field.DisplaySpeed(_cmod)
	var next := clampf(current + direction * step, _limits[0], _limits[1])
	if not is_equal_approx(next, current):
		_adjust(next)

func save() -> void:
	if _dirty:
		var prefs := ConfigFile.new()
		prefs.set_value("mania", "speed", _field.ScrollSpeed())
		prefs.set_value("mania", "unit", "cmod" if _cmod else "mania")
		_dirty = prefs.save(PREFS) != OK
		if _dirty:
			push_warning(tr("speed.save_error"))

func _exit_tree() -> void:
	save()
