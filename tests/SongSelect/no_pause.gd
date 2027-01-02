extends SceneTree
## Run against the built-in chart with a fresh, muted APPDATA.
var _page: Control
var _deadline: int

func _initialize() -> void:
	_run.call_deferred()

func _escape() -> void:
	var event := InputEventKey.new()
	event.keycode = KEY_ESCAPE
	event.physical_keycode = KEY_ESCAPE
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _until(state: String) -> bool:
	while _page._state != state and _page._state != "error" and Time.get_ticks_msec() < _deadline:
		await process_frame
	if _page._state == state:
		return true
	push_error("Expected %s, got %s" % [state, _page._state])
	quit(1)
	return false

func _run() -> void:
	var home := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if home.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(home + "/"):
		push_error("Use a fresh APPDATA and matching NEKO_ISOLATED_LIBRARY")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	await app._enter_play("@builtin")
	_page = app.get_node("Play")
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_page._motion = false
	_deadline = Time.get_ticks_msec() + 5500
	var selection := _page.get_node("Select")
	while (selection._chart.is_empty() or selection._busy()) and Time.get_ticks_msec() < _deadline:
		await process_frame
	if selection._chart.is_empty():
		push_error("Missing built-in chart")
		quit(1)
		return
	var chart: Dictionary = selection._chart.duplicate()
	var rules := _page.get_node("Judgement/Model")
	for family: String in ["Etterna", "StepMania", "Osu"]:
		rules.SelectFamily(family)
		var initial := family != "Osu"
		for enabled in [initial, not initial]:
			if enabled != initial:
				rules.SetNoPause(enabled)
			await _page._begin(chart.index, chart)
			if not await _until("playing"):
				return
			_escape()
			if not enabled:
				if not await _until("paused"):
					return
				_page.get_node("Round").Leave()
			if not await _until("select"):
				return
			if not selection.is_visible_in_tree() or selection._chart.index != chart.index:
				push_error("Expected to return to the original selection")
				quit(1)
				return
	print("Etterna, StepMania and osu!mania Esc and pause toggles passed")
	quit()
