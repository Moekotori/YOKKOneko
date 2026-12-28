extends SceneTree
## Use only the built-in library in an isolated APPDATA directory.
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _key(code: Key, ctrl := false, alt := false) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.physical_keycode = code
		event.ctrl_pressed = ctrl
		event.alt_pressed = alt
		event.pressed = down
		root.push_input(event, true)

func _click(control: Control) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = control.get_global_rect().get_center()
		event.pressed = down
		root.push_input(event, true)

func _capture(label: String) -> void:
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://" + label + ".png")

func _run() -> void:
	var isolated := OS.get_environment("NEKO_STARTPOS_TEST").replace("\\", "/")
	if isolated.is_empty() or not OS.get_user_data_dir().replace("\\", "/").begins_with(isolated + "/"):
		printerr("Use a temporary APPDATA and set NEKO_STARTPOS_TEST to that directory")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	var home := app.get_node("Home")
	home._level(0.0, true, false)
	home._set_motion(true, false)
	app._enter_play("@builtin")
	var page := app.get_node("Play/Select")
	var player: Control = page.bars.player
	var rail := player.get_node("Seek")
	var shelf: Control = page.info.start_pos
	var tools := page.get_node("Tools")
	var deadline := Time.get_ticks_msec() + 3000
	while (rail.data.is_empty() or player._duration <= 0 or not page.can_process()) and Time.get_ticks_msec() < deadline:
		await process_frame
	if rail.data.is_empty() or player._duration <= 0:
		push_error("No preview data")
		quit(1)
		return
	await create_timer(0.38).timeout
	var chart: int = page._chart.index
	root.push_input(InputEventMouseMotion.new(), true)
	_key(KEY_F8)
	_check(shelf.span.x >= 0 and shelf.span.y < 0, "Mark the playback position away from the rail")
	_key(KEY_ESCAPE)
	var motion := InputEventMouseMotion.new()
	motion.position = rail.get_global_rect().position + rail.size * Vector2(0.6, 0.5)
	root.push_input(motion, true)
	_key(KEY_F8)
	var first := roundi(rail.duration * 600)
	_check(shelf.span == Vector2i(first, -1), "F8 anchors the hovered chart time")
	_key(KEY_F8)
	_check(shelf.span.y < 0, "Ignore identical endpoints")
	motion.position = rail.get_global_rect().position + rail.size * Vector2(0.2, 0.5)
	root.push_input(motion, true)
	_key(KEY_F8)
	var span := Vector2i(roundi(rail.duration * 200), first)
	_check(shelf.span == span, "Reverse selection sorts both marks")
	await _capture("startpos")
	_click(shelf.get_node("Save"))
	_check(page._catalog.PracticeRanges(chart).get(span) == "", "Save the selected range")
	_click(player.get_node("Practice"))
	_check(tools.visible and page._practice._loop.button_pressed and page._practice._read_range() == span,
		"Practice offers the marked range with looping")
	await create_timer(0.3).timeout
	page._practice._start.value = 0.125
	page._practice._name.text = "开头热身"
	await _capture("practice")
	_click(tools.actions.get_child(1))
	_check(page._catalog.PracticeRanges(chart).get(Vector2i(125, span.y)) == "开头热身", "Save the adjusted range")
	tools.close()
	await process_frame
	_key(KEY_ESCAPE)
	_check(shelf.span.x < 0 and rail.selection.x < 0, "Escape clears marks")
	_click(shelf.get_node("Heading"))
	await create_timer(0.28).timeout
	_check(page.info.get_node("Scores/Keys/Heading").is_visible_in_tree(), "Keep the chart preview heading")
	var rows := shelf.get_node("Body/Rows")
	_check(rows.size.x >= 540 and rows.get_global_rect().end.y < player.get_global_rect().position.y,
		"Saved rows fit between the heading and transport")
	_check(rows.get_child_count() == 2, "Open the saved range list")
	if rows.get_child_count() != 2:
		quit(1)
		return
	var launches := []
	page.chosen.disconnect(app.get_node("Play")._begin)
	page.chosen.connect(func(_index: int, chart_data: Dictionary) -> void: launches.append(chart_data))
	_click(rows.get_child(1).get_node("Rename"))
	var editor := rows.get_child(1).get_node("Name")
	_check(editor.has_focus(), "Rename focuses the name field")
	editor.text = "  副歌连打  "
	_key(KEY_ENTER)
	await process_frame
	await process_frame
	_check(launches.is_empty() and page._catalog.PracticeRanges(chart).get(span) == "副歌连打",
		"Enter commits the name without starting play")
	await _capture("ranges")
	_click(rows.get_child(1).get_node("Play"))
	_check(not tools.visible and launches.size() == 1 and launches[0].from == span.x
		and launches[0].to == span.y and launches[0].loop and not page._chart.has("from"),
		"Click once to launch a loop without opening the practice sheet or changing normal play")
	await process_frame
	await process_frame
	_click(rows.get_child(0).get_node("Remove"))
	await process_frame
	await process_frame
	_click(rows.get_child(0).get_node("Remove"))
	_check(page._catalog.PracticeRanges(chart).size() == 1 and launches.size() == 1,
		"Delete only the chosen range without launching")
	_key(KEY_F5)
	_check(tools.visible and page._practice._read_range() == span, "F5 still offers fine tuning")
	tools.close()
	page._difficulty(1)
	_check(page._chart.index != chart and shelf.span.x < 0 and not shelf.get_node("Heading").button_pressed,
		"Switching difficulty clears the draft and closes the list")
	var play := app.get_node("Play")
	page.chosen.connect(play._begin)
	page._difficulty(0)
	_click(shelf.get_node("Heading"))
	await create_timer(0.28).timeout
	if rows.get_child_count() == 1 and shelf.is_expanded():
		_click(rows.get_child(0).get_node("Play"))
		deadline = Time.get_ticks_msec() + 2500
		while play._state != "playing" and Time.get_ticks_msec() < deadline:
			await process_frame
		var position: Dictionary = play.get_node("Round").Position()
		_check(play._state == "playing" and position.loop and position.from == span.x and position.to == span.y,
			"Built-in chart starts directly in the selected loop")
	else:
		_check(false, "Saved row restored after returning to the difficulty")
	print("StartPos: %d errors" % _errors)
	quit(int(_errors != 0))
