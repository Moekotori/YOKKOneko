extends Node

signal launch(index: int, chart: Dictionary)
signal seek(from: int, to: int, loop: bool)
signal rate(speed: float)
signal watch(index: int, id: String)
signal edit(index: int)

const Tuning := preload("res://app/play_tuning.gd")
const Plot := preload("res://components/performance_plot.gd")
const UI := preload("res://pages/song_select/palette.gd")
var settings := Tuning.new()
var _sheet: Control
var _chart: Dictionary
var _controls := {}
var _anim := true
var _practice := false
var _at := 0
var _end := 1
var _start: SpinBox
var _stop: SpinBox
var _loop: CheckButton

func bind(sheet: Control) -> void:
	_sheet = sheet

func _number(parent: Control, low: float, high: float, step: float, initial: float, suffix: String) -> SpinBox:
	var number := SpinBox.new()
	parent.add_child(number)
	number.custom_minimum_size = Vector2(178, 52)
	number.min_value = low
	number.max_value = high
	number.step = step
	number.value = initial
	number.suffix = suffix
	number.get_line_edit().select_all_on_focus = true
	return number

func _toggle(parent: Control, title: String, enabled: bool) -> CheckButton:
	_sheet.label(parent, title)
	var option := CheckButton.new()
	parent.add_child(option)
	option.button_pressed = enabled
	option.custom_minimum_size = Vector2(76, 52)
	return option

func _parameter(key: String, caption: String, suffix: String) -> void:
	var row: HBoxContainer = _sheet.row()
	_sheet.label(row, caption)
	var limits: Array = Tuning.LIMITS[key]
	var slider := HSlider.new()
	row.add_child(slider)
	slider.min_value = limits[0]
	slider.max_value = limits[1]
	slider.value = settings.value(key, _chart.get("identity", ""))
	slider.custom_minimum_size = Vector2(262, 46)
	slider.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var number := _number(row, limits[0], limits[1], 1, slider.value, suffix)
	slider.share(number)
	_controls[key] = number

func open(chart: Dictionary, motion: bool) -> void:
	_chart = chart
	_controls.clear()
	_anim = motion
	var subtitle: String = tr("studio.offset_tip")
	if chart.has("rating"):
		subtitle += "\n" + chart.rating
	_sheet.present("studio.title", subtitle, Vector2(1010, 956), motion)
	_parameter("global", "studio.global", "ms")
	if chart.has("identity"):
		_parameter("song", "studio.song", "ms")
		if chart.get("stable_ms", 0) != 0:
			_controls.stable = _toggle(_sheet.row(), tr("studio.stable") % chart.stable_ms, settings.value("stable") == 1)
	_parameter("visual", "studio.visual", "ms")
	_parameter("line", "studio.line", "")
	_parameter("width", "studio.width", "%")
	_parameter("music", "studio.music", "%")
	_parameter("hits", "studio.hits", "%")
	if OS.has_feature("windows"):
		_controls.raw = _toggle(_sheet.row(), "studio.raw", settings.value("raw") == 1)
	_sheet.action("studio.apply", _apply.bind(false), true)
	_sheet.action("studio.reset", _reset)
	if chart.has("index"):
		_sheet.action("studio.practice", _apply.bind(true))
		_sheet.action("edit.selected", func() -> void:
			_sheet.close()
			edit.emit(chart.index)
		)

func _reset() -> void:
	for key: String in _controls:
		var input: Control = _controls[key]
		if input is SpinBox:
			input.value = Tuning.LIMITS[key][2]
		elif input is CheckButton:
			input.button_pressed = Tuning.LIMITS[key][2] == 1

func _apply(practice: bool) -> void:
	var values := {}
	for key: String in _controls:
		var input: Control = _controls[key]
		values[key] = input.value if input is SpinBox else input.button_pressed
	if settings.write(values, _chart.get("identity", "")) != OK:
		_sheet.status("studio.save_error")
		return
	if practice:
		_practice = true
		_range(0, int(_chart.get("end_ms", _chart.length * 1000)), -1, -1, false)
	else:
		_sheet.close()

func paused(position: Dictionary, motion: bool) -> void:
	_anim = motion
	if position.watch:
		_sheet.present("studio.speed", "studio.watch_tip", Vector2(840, 336), motion)
		for speed: float in [0.5, 0.75, 1.0, 1.25, 1.5, 2.0]:
			_sheet.action("%.2f×" % speed, _speed.bind(speed), is_equal_approx(position.speed, speed))
	else:
		_practice = false
		_range(int(position.at), int(position.end), position.from, position.to, position.loop)

func _speed(speed: float) -> void:
	_sheet.close()
	rate.emit(speed)

func _range(at: int, end: int, from: int, to: int, looped: bool) -> void:
	_sheet.present("studio.practice", "studio.practice_tip", Vector2(875, 552), _anim)
	_end = clampi(end + 1, 1, 86400001)
	_at = clampi(at, 0, _end - 1)
	var line: HBoxContainer = _sheet.row()
	_sheet.label(line, "studio.from")
	_start = _number(line, 0, (_end - 1) / 1000.0, 0.001, maxf(0, from if from >= 0 else _at - 3000) / 1000.0, "s")
	line = _sheet.row()
	_sheet.label(line, "studio.to")
	_stop = _number(line, 0.001, _end / 1000.0, 0.001, (to if to > 0 else _end) / 1000.0, "s")
	_loop = _toggle(_sheet.row(), "studio.loop", looped)
	line = _sheet.row()
	_sheet.button(line, "studio.full", _preset.bind(0, _end))
	if not _practice:
		_sheet.button(line, "studio.back10", _preset.bind(maxi(0, _at - 10000), _end))
		_sheet.button(line, "studio.around", _preset.bind(maxi(0, _at - 5000), mini(_at + 5000, _end)))
	_sheet.action("studio.start", _start_practice, true)

func _preset(first: int, last: int) -> void:
	_start.value = first / 1000.0
	_stop.value = last / 1000.0

func _start_practice() -> void:
	if _start.get_line_edit().has_focus():
		_start.apply()
	if _stop.get_line_edit().has_focus():
		_stop.apply()
	var a := roundi(_start.value * 1000.0)
	var b := roundi(_stop.value * 1000.0)
	if a >= b:
		_sheet.status("studio.range_error")
		return
	var looped := _loop.button_pressed
	_sheet.close()
	if _practice:
		var args := _chart.duplicate()
		args.merge({"from": a, "to": b, "loop": looped}, true)
		launch.emit(args.index, args)
	else:
		seek.emit(a, b, looped)

func report(result: Dictionary, motion: bool) -> void:
	var hint: String = tr("studio.comparison") % [result.previous, result.score - result.previous, result.accuracy - result.personal] if result.previous >= 0 else tr("studio.first")
	if result.practice or result.watched:
		hint = tr("studio.unsigned")
	_sheet.present("studio.report", hint, Vector2(1060, 850), motion)
	var top: HBoxContainer = _sheet.row()
	_sheet.label(top, tr("studio.early") % result.early, Plot.MINT, 26)
	_sheet.label(top, tr("studio.median") % result.median, UI.LIGHT, 26)
	_sheet.label(top, tr("studio.late") % result.late, UI.PINK, 26)
	var bars := Plot.new()
	bars.histogram = result.histogram
	_sheet.items.add_child(bars)
	_sheet.label(_sheet.row(), tr("studio.precision") % [result.mean, result.spread, result.hits], UI.MUTED, 19)
	_sheet.label(_sheet.row(), tr("studio.curve") % [result.accuracy, result.stars])
	var line := Plot.new()
	line.curve = result.curve
	_sheet.items.add_child(line)
	var warnings := PackedStringArray()
	if result.get("score_warning", ""):
		warnings.append(tr("studio.score_failed") + " · " + result.score_warning)
	if result.warning:
		warnings.append(tr("studio.trace_error") % result.warning)
	if not warnings.is_empty():
		_sheet.status("\n".join(warnings))
	if result.replay:
		_sheet.action("studio.watch", _view.bind(result.index, result.replay), true)
	if not result.watched and result.hits >= 12 and result.median != 0:
		var value := clampi(settings.value("song", result.chart) + int(result.median), -1000, 1000)
		_sheet.action(tr("studio.correct") % value, _calibrate.bind(result.chart, value))

func _view(index: int, id: String) -> void:
	_sheet.close()
	watch.emit(index, id)

func _calibrate(chart: String, value: int) -> void:
	if settings.write({"song": value}, chart) == OK:
		_sheet.status("studio.corrected")
	else:
		_sheet.status("studio.save_error")
