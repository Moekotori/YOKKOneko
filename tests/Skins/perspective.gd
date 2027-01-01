extends SceneTree
## Short Windows round. Use a fresh APPDATA, also set as NEKO_ISOLATED_LIBRARY.

var errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		errors += 1
		push_error(message)

func _touch(field: Control, position: Vector2, index: int, down: bool) -> void:
	var event := InputEventScreenTouch.new()
	event.index = index
	event.pressed = down
	event.position = field.get_global_transform_with_canvas() * position
	root.push_input(event, true)

func _shot(name: String) -> void:
	var folder := OS.get_environment("NEKO_SHOTS")
	if folder:
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(folder.path_join(name + ".png"))

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Use an isolated APPDATA profile")
		quit(1)
		return
	create_timer(6.0).timeout.connect(func() -> void: quit(1))
	var keys := 7 if "--7k" in OS.get_cmdline_user_args() else 4
	var app: Node = load("res://app/windows.tscn").instantiate()
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var panel := app.get_node("Skins")
	panel.open()
	await panel.library.Finished
	if keys == 7:
		panel.get_node("%Seven").pressed.emit()
		await panel.library.Finished
	var slider := panel.display.get_node("Tilt") as HSlider
	_check(slider.value == 0, "straight by default")
	slider.value = 65
	await process_frame
	if OS.get_environment("NEKO_SHOTS"):
		await create_timer(.42).timeout
	await _shot("picker%d" % keys)
	_check(panel.preview.has_node("ProjectedLanes"), "show perspective in picker")
	await panel._close()
	await app._enter_play("@builtin")
	var page := app.get_node("Play")
	var select := page.get_node("Select")
	while select._chart.is_empty() or select._busy():
		await process_frame
	if select._chart.keys != keys:
		select.navigation.set_keys(keys)
		while select._chart.keys != keys or select._busy():
			await process_frame
	var chart: Dictionary = select._chart.duplicate()
	chart.merge({"from": 0, "to": 3800, "loop": false})
	page._begin(chart.index, chart)
	while page._state != "playing" and page._state != "error":
		await process_frame
	if page._state == "error":
		push_error(page.get_node("Overlay/Card/Details").text)
		quit(1)
		return
	var field := page.get_node("Field") as Control
	await process_frame
	_check(field.has_node("PlayArea/ProjectedLanes"), "skin selection reached gameplay")
	if OS.get_environment("NEKO_SHOTS"):
		await create_timer(1.7).timeout
	await _shot("field%d" % keys)
	for reverse in [false, true]:
		field.SetScrollDirection(2 if reverse else 1)
		field.SetHudLayout({"PlayArea": {"center": Vector2(.61, .5), "scale": 83 if reverse else 118}}, chart.title, chart.version)
		await process_frame
		var stage: Rect2 = field.HudBounds("PlayArea")
		var far := stage.end.y - 1 if reverse else stage.position.y + 1
		var near := stage.position.y + 1 if reverse else stage.end.y - 1
		var center := stage.get_center().x
		var outside := Vector2(stage.position.x + 10, far)
		_touch(field, outside, 0, true)
		_check(not field.LanePressed(0), "empty corner should not trigger the outer key")
		_touch(field, outside, 0, false)
		for y: float in [far, near]:
			var width := stage.size.x * (.35 if y == far else 1.0)
			for i in keys:
				var point := Vector2(center + width * ((i + .5) / keys - .5), y)
				_touch(field, point, i, true)
				_check(field.LanePressed(i), "touch column %d at y=%f" % [i, y])
			for i in keys:
				_touch(field, outside, i, false)
				_check(not field.LanePressed(i), "release column %d" % i)
		await _shot("moved%d_%d" % [keys, int(reverse)])
	page.get_node("Round").Leave()
	while page._state != "select":
		await process_frame
	await process_frame
	_check(not field.has_node("PlayArea/LaneBuffer") and field.has_node("PlayArea/Lanes"),
		"leaving the round should restore the original lane surface")
	print("Lane perspective %dK errors=%d" % [keys, errors])
	quit(int(errors != 0))
