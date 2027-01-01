extends SceneTree

const Speed := preload("res://app/play_speed.gd")
const Model := preload("res://bridge/ScrollSpeedBridge.cs")
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		errors += 1
		push_error(label)

func _run() -> void:
	var folder := OS.get_environment("NEKO_ISOLATED_SETTINGS").replace("\\", "/")
	if folder.is_empty() or not OS.get_user_data_dir().replace("\\", "/").begins_with(folder + "/"):
		quit(1)
		return
	var legacy := ConfigFile.new()
	legacy.set_value("mania", "speed", 13.25)
	legacy.set_value("mania", "unit", "mania")
	_check(legacy.save(Speed.PREFS) == OK, "legacy fixture")
	var panel := preload("res://pages/song_select/speed_panel.tscn").instantiate()
	var pause := preload("res://pages/play/scroll_speed.tscn").instantiate()
	root.add_child(panel)
	root.add_child(pause)
	var picker := panel.get_node("Speed")
	var speed := Speed.new()
	root.add_child(speed)
	var model := Model.new()
	speed.bind(model, [picker, pause])
	var seven := {"keys": 7, "format": "osu!mania"}
	_check(model.ScrollSpeed() == 13.25, "legacy speed")
	picker.nudged.emit(1)
	speed.select_chart(seven)
	_check(model.ScrollSpeed() == 13.25 and picker.caption().contains("7K"), "7K initial value")
	picker.unit_changed.emit(1)
	picker.adjusted.emit(600.0, 1)
	var exact: String = model.SpeedText()
	var window := speed.chart_window_ms(1.0)
	speed.enter_round({"keys": 7, "format": "BMSON"})
	_check(model.ScrollSpeed() == 13.25 and pause.caption().contains("BMS"), "BMS before key count")
	speed.select_chart({"keys": 4})
	speed.shortcut("faster")
	pause.nudged.emit(1)
	pause.unit_changed.emit(4)
	speed.leave_round()
	_check(model.ScrollSpeed() == 14 and pause.get_node("%Unit").selected == 0, "restore selected chart")
	speed.save()
	speed.free()
	speed = Speed.new()
	model = Model.new()
	root.add_child(speed)
	speed.bind(model, [picker, pause])
	speed.select_chart(seven)
	_check(model.SpeedText() == exact and speed.chart_window_ms(1.0) == window and
		pause.get_node("%Unit").selected == 1, "exact 7K restoration and pause unit")
	for format in ["BMS", "BMSON", "PMS"]:
		speed.select_chart({"format": format, "keys": 7, "lanes": 8})
		_check(model.ScrollSpeed() == 15 and picker.get_node("%Unit").selected == 4, format)
	speed.import_mania(27)
	_check(model.ScrollSpeed() == 15, "osu sync leaves active BMS untouched")
	speed.select_chart(seven)
	_check(model.SpeedText() == exact, "osu sync leaves 7K untouched")
	speed.select_chart({"keys": 4})
	_check(model.ScrollSpeed() == 27, "osu sync updates base")
	print("Scroll profile errors: ", errors)
	quit(int(errors != 0))
