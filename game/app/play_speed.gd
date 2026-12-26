extends Node

const PREFS := "user://mania-scroll.cfg"
var _model: RefCounted
var _persist := true
var _controls: Array
var _limits: PackedFloat64Array
var _cmod := false
var _fine := false
var _dirty := false

func bind(model: RefCounted, controls: Array, persist := true) -> void:
	_model = model
	_persist = persist
	_controls = controls
	if _persist:
		var prefs := ConfigFile.new()
		prefs.load(PREFS)
		var value: Variant = prefs.get_value("mania", "speed", model.ScrollSpeed())
		if value is float or value is int:
			model.RestoreScrollSpeed(float(value))
		_cmod = prefs.get_value("mania", "unit", "mania") == "cmod"
	for widget in _controls:
		widget.adjusted.connect(_adjust)
		widget.unit_changed.connect(_change_unit)
		widget.fine_changed.connect(_change_fine)
		widget.nudged.connect(nudge)
	_configure()

func _configure() -> void:
	_limits = _model.SpeedRange(_cmod)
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
	_model.SetScrollSpeed(value, _cmod)
	_dirty = true
	_display()

func _display() -> void:
	var value: float = _model.DisplaySpeed(_cmod)
	for widget in _controls:
		widget.display(value)

func shortcut(action: String, shift: bool) -> bool:
	if action not in ["slower", "faster"]:
		return false
	nudge(-1 if action == "slower" else 1, shift)
	return true

func nudge(direction: int, shift := false) -> void:
	var step := _limits[2] if _fine or shift else _limits[3]
	var current: float = _model.DisplaySpeed(_cmod)
	var next := clampf(current + direction * step, _limits[0], _limits[1])
	if not is_equal_approx(next, current):
		_adjust(next)

func save() -> void:
	if _persist and _dirty:
		var prefs := ConfigFile.new()
		prefs.set_value("mania", "speed", _model.ScrollSpeed())
		prefs.set_value("mania", "unit", "cmod" if _cmod else "mania")
		_dirty = prefs.save(PREFS) != OK
		if _dirty:
			push_warning(tr("speed.save_error"))

func _exit_tree() -> void:
	save()
