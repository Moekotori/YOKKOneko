extends Node

signal launch(index: int, chart: Dictionary)
signal rate(speed: float)
signal watch(index: int, id: String)
signal edit(index: int)
signal stars_changed

const Tuning := preload("res://app/play_tuning.gd")
const Visuals := preload("res://app/play_visuals.gd")
const Pacing := preload("res://app/frame_pacing.gd")
const Plot := preload("res://components/performance_plot.gd")
const UI := preload("res://pages/song_select/palette.gd")
var settings: Tuning
var _sheet: Control
var _chart: Dictionary
var _controls := {}
var _visuals: Visuals
var _storyboard: CheckButton
var _dim: SpinBox
var _anim := true
var _end := 1
var _start: SpinBox
var _stop: SpinBox
var _loop: CheckButton

func bind(sheet: Control, visuals: Visuals, tuning: Tuning = null) -> void:
	settings = tuning if tuning else Tuning.new()
	_sheet = sheet
	_visuals = visuals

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
	_controls[key] = _slider(caption, suffix, Tuning.LIMITS[key], settings.value(key, _chart.get("identity", "")))

func _slider(caption: String, suffix: String, limits: Array, initial: int) -> SpinBox:
	var row: HBoxContainer = _sheet.row()
	_sheet.label(row, caption)
	var slider := HSlider.new()
	row.add_child(slider)
	slider.min_value = limits[0]
	slider.max_value = limits[1]
	slider.value = initial
	slider.custom_minimum_size = Vector2(262, 46)
	slider.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	var number := _number(row, limits[0], limits[1], 1, slider.value, suffix)
	slider.share(number)
	return number

func _frame_limit() -> void:
	var row: HBoxContainer = _sheet.row()
	var hz := Pacing.screen_rate(get_window())
	_sheet.label(row, "%s    ·    %d Hz" % [tr("studio.fps"), roundi(hz)])
	var choice := OptionButton.new()
	row.add_child(choice)
	choice.custom_minimum_size = Vector2(340, 52)
	choice.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	for mode in Pacing.OPTIONS.size():
		var caption := tr(Pacing.OPTIONS[mode])
		if mode not in [Pacing.Mode.VSYNC, Pacing.Mode.CUSTOM]:
			caption += "    ·    %d FPS" % Pacing.play_limit(mode, hz, 0)
		choice.add_item(caption)
	var limits: Array = Tuning.LIMITS.custom_fps
	var fps := _number(row, limits[0], limits[1], 1, settings.value("custom_fps"), "FPS")
	choice.select(settings.value("frame_mode"))
	fps.visible = choice.selected == Pacing.Mode.CUSTOM
	choice.item_selected.connect(func(index: int) -> void: fps.visible = index == Pacing.Mode.CUSTOM)
	_controls.frame_mode = choice
	_controls.custom_fps = fps

func _star_system() -> void:
	var row: HBoxContainer = _sheet.row()
	_sheet.label(row, "studio.star_system")
	var choice := OptionButton.new()
	row.add_child(choice)
	choice.custom_minimum_size = Vector2(456, 52)
	choice.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	choice.add_item("sunnyxxy  ·  Star Rating Rebirth")
	choice.add_item("Neko")
	choice.select(settings.value("stars"))
	_controls.stars = choice

func open(chart: Dictionary, motion: bool) -> void:
	_chart = chart
	_controls.clear()
	_anim = motion
	var subtitle: String = tr("studio.offset_tip")
	if chart.has("rating"):
		subtitle += "\n" + chart.rating
	var stable: bool = chart.has("identity") and chart.get("stable_ms", 0) != 0
	_sheet.present("studio.title", subtitle, Vector2(1010, 1020 if stable else 992), motion)
	_star_system()
	_parameter("global", "studio.global", "ms")
	if chart.has("identity"):
		_parameter("song", "studio.song", "ms")
		if stable:
			_controls.stable = _toggle(_sheet.row(), tr("studio.stable") % chart.stable_ms, settings.value("stable") == 1)
	_parameter("visual", "studio.visual", "ms")
	_parameter("line", "studio.line", "")
	_parameter("width", "studio.width", "%")
	_dim = _slider("select.dim", "%", [0, 100], _visuals.dim)
	_storyboard = _toggle(_sheet.row(), "select.storyboard", _visuals.storyboard)
	_parameter("music", "studio.music", "%")
	_parameter("hits", "studio.hits", "%")
	if not OS.has_feature("mobile"):
		_frame_limit()
	if OS.has_feature("windows"):
		_controls.raw = _toggle(_sheet.row(), "studio.raw", settings.value("raw") == 1)
	_controls.timing = _toggle(_sheet.row(), "studio.timing", settings.value("timing") == 1)
	_sheet.action("studio.apply", _apply.bind(false), true)
	_sheet.action("studio.reset", _reset)
	if chart.has("index"):
		_sheet.action("studio.practice", _apply.bind(true))
		_sheet.action("edit.selected", func() -> void:
			_sheet.close()
			edit.emit(chart.index)
		)

func _reset() -> void:
	_dim.value = Visuals.DEFAULT_DIM
	_storyboard.button_pressed = true
	for key: String in _controls:
		var input: Control = _controls[key]
		if input is SpinBox:
			input.value = Tuning.LIMITS[key][2]
		elif input is OptionButton:
			input.select(Tuning.LIMITS[key][2])
			if key == "frame_mode":
				_controls.custom_fps.hide()
		elif input is CheckButton:
			input.button_pressed = Tuning.LIMITS[key][2] == 1

func _apply(practice: bool) -> void:
	if _dim.get_line_edit().has_focus():
		_dim.apply()
	var values := {}
	for key: String in _controls:
		var input: Control = _controls[key]
		if input is OptionButton:
			values[key] = input.selected
		elif input is SpinBox:
			if input.get_line_edit().has_focus():
				input.apply()
			values[key] = input.value
		else:
			values[key] = input.button_pressed
	var previous := settings.value("stars")
	if settings.write(values, _chart.get("identity", "")) != OK:
		_sheet.status("studio.save_error")
		return
	if previous != settings.value("stars"):
		stars_changed.emit()
	_visuals.set_gameplay(_storyboard.button_pressed, roundi(_dim.value))
	if _visuals.save() != OK:
		_sheet.status("studio.save_error")
		return
	if practice:
		_range(int(_chart.get("end_ms", _chart.length * 1000)))
	else:
		_sheet.close()

func paused(position: Dictionary, motion: bool) -> void:
	_sheet.present("studio.speed", "studio.watch_tip", Vector2(840, 336), motion)
	for speed: float in [0.5, 0.75, 1.0, 1.25, 1.5, 2.0]:
		_sheet.action("%.2f×" % speed, _speed.bind(speed), is_equal_approx(position.speed, speed))

func _speed(speed: float) -> void:
	_sheet.close()
	rate.emit(speed)

func _range(end: int) -> void:
	_sheet.present("studio.practice", "studio.practice_tip", Vector2(875, 552), _anim)
	_end = clampi(end + 1, 1, 86400001)
	var line: HBoxContainer = _sheet.row()
	_sheet.label(line, "studio.from")
	_start = _number(line, 0, (_end - 1) / 1000.0, 0.001, 0, "s")
	line = _sheet.row()
	_sheet.label(line, "studio.to")
	_stop = _number(line, 0.001, _end / 1000.0, 0.001, _end / 1000.0, "s")
	_loop = _toggle(_sheet.row(), "studio.loop", false)
	line = _sheet.row()
	_sheet.button(line, "studio.full", _preset.bind(0, _end))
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
	var args := _chart.duplicate()
	args.merge({"from": a, "to": b, "loop": looped}, true)
	launch.emit(args.index, args)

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
	_sheet.label(_sheet.row(), tr("studio.curve") % [result.accuracy, result.get("star_system", "Neko"), result.stars])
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
	if result.get("suggestion") is int and result.suggestion != settings.value("song", result.chart):
		_sheet.action(tr("studio.correct") % result.suggestion, _calibrate.bind(result.chart, result.suggestion))

func _view(index: int, id: String) -> void:
	_sheet.close()
	watch.emit(index, id)

func _calibrate(chart: String, value: int) -> void:
	if settings.write({"song": value}, chart) == OK:
		_sheet.status("studio.corrected")
	else:
		_sheet.status("studio.save_error")
