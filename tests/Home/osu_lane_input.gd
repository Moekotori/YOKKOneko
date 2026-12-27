extends SceneTree
## Silent built-in chart, isolated profile. Exercise the same viewport handlers as a live round.
const Profile := preload("res://app/shortcuts.gd")
var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _edge(event: InputEvent, down: bool) -> void:
	event.pressed = down
	root.push_input(event, true)

func _check(ok: bool, name: String) -> void:
	if not ok:
		printerr(name)
		errors += 1

func _run() -> void:
	var temp := OS.get_environment("NEKO_ISOLATED_SETTINGS").replace("\\", "/")
	if not temp or not OS.get_user_data_dir().replace("\\", "/").begins_with(temp + "/"):
		quit(1)
		return
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	var home := app.get_node("Home")
	home._level(0.0, true, false)
	home._set_motion(false, false)
	home.settings.tuning.write({"raw": 0}, "")
	var profile: Profile = home.settings.shortcuts
	var mouse := InputEventMouseButton.new()
	mouse.button_index = MOUSE_BUTTON_LEFT
	var side := InputEventMouseButton.new()
	side.button_index = MOUSE_BUTTON_XBUTTON2
	var keyboard := InputEventKey.new()
	keyboard.keycode = KEY_D
	profile.values["4K:0"] = [Profile.input_code(mouse), Profile.input_code(side)]
	profile.values["4K"][1] = Profile.Slots.POINTER + MOUSE_BUTTON_RIGHT
	profile.values.pause = [KEY_ESCAPE, Profile.Slots.POINTER + MOUSE_BUTTON_MIDDLE]
	await app._enter_play("@builtin")
	var page := app.get_node("Play")
	var select := page.get_node("Select")
	var limit := Time.get_ticks_msec() + 3000
	while (select._chart.is_empty() or select._busy()) and Time.get_ticks_msec() < limit:
		await process_frame
	if not select._chart or select._chart.keys != 4:
		printerr("Expected a built-in 4K chart")
		quit(1)
		return
	var chart: Dictionary = select._chart.duplicate()
	chart.merge({"from": 0, "to": 1200, "loop": false})
	page._begin(chart.index, chart)
	while page._state not in ["playing", "error"] and Time.get_ticks_msec() < limit:
		await process_frame
	var field := page.get_node("Field")
	_check(page._state == "playing", "Start silent 4K chart")
	_edge(keyboard, true)
	_check(field.LanePressed(0), "Primary lane key")
	_edge(mouse, true)
	_edge(side, true)
	_edge(keyboard, false)
	_edge(mouse, false)
	_check(field.LanePressed(0), "Continue holding via side button")
	_edge(side, false)
	_check(not field.LanePressed(0), "Final button releases the lane")
	mouse.button_index = MOUSE_BUTTON_RIGHT
	_edge(mouse, true)
	_check(field.LanePressed(1), "Primary right mouse lane")
	_edge(mouse, false)
	_check(not field.LanePressed(1), "Right mouse up")
	mouse.button_index = MOUSE_BUTTON_MIDDLE
	_edge(mouse, true)
	_edge(mouse, false)
	var pause_limit := Time.get_ticks_msec() + 650
	while page._state != "paused" and Time.get_ticks_msec() < pause_limit:
		await process_frame
	_check(page._state == "paused", "Alternative pause binding, got " + page._state)
	app.queue_free()
	await process_frame
	print("osu lane input errors: ", errors)
	quit(int(errors > 0))
