extends SceneTree
## Opt-in, silent native-output smoke check. Use an isolated profile and the shared output.
var _deadline := 0
var _app: Node
var _page: Control

func _initialize() -> void:
	_run.call_deferred()

func _touch(field: Control, index: int, x: float, down: bool, canceled := false) -> void:
	var event := InputEventScreenTouch.new()
	event.index = index
	event.pressed = down
	event.canceled = canceled
	event.position = field.get_global_transform_with_canvas() * Vector2(field.size.x / 2.0 + x,field.size.y * .64)
	root.push_input(event, true)

func _multitouch(field: Control) -> bool:
	# Multiple fingers may hold the same lane. A canceled contact only releases its own lane.
	_touch(field, 0, -77, true)
	_touch(field, 1, 77, true)
	_touch(field, 2, -77, true)
	_touch(field, 0, 440, false)
	if not field.LanePressed(1) or not field.LanePressed(2):
		return false
	_touch(field, 2, 77, false, true)
	return not field.LanePressed(1) and field.LanePressed(2)

func _await_state(target: String) -> bool:
	while _page._state != target and _page._state != "error" and Time.get_ticks_msec() < _deadline:
		await process_frame
	if _page._state == target:
		return true
	push_error("Expected %s, got %s (%s)" % [target, _page._state, _page.get_node("Overlay/Card/Details").text])
	quit(1)
	return false

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND"):
		push_error("Use a temporary APPDATA and set NEKO_ISOLATED_ROUND for this hardware check.")
		quit(1)
		return
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	_deadline = Time.get_ticks_msec() + 7500
	_app = load("res://app/windows.tscn").instantiate()
	root.add_child(_app)
	_app.get_node("Home")._level(0.0,true,false)
	_app._enter_play("@builtin")
	_page = _app.get_node("Play")
	var selection := _page.get_node("Select")
	while (selection._chart.is_empty() or selection._busy()) and Time.get_ticks_msec() < _deadline:
		await process_frame
	if selection._chart.is_empty():
		push_error("Missing originals")
		quit(1)
		return
	if not selection.size.is_equal_approx(_page.size) or not selection.is_visible_in_tree():
		push_error("Selection bounds %s do not fill %s" % [selection.size, _page.size])
		quit(1)
		return
	if DisplayServer.get_name() != "headless":
		await create_timer(.42).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://selection.png")
	var chart: Dictionary = selection._chart.duplicate()
	await _page._edit(chart.index)
	var editor := _page.get_node("Editor")
	var opened: Array = await editor.get_node("Draft").Completed
	if selection.visible or not editor.is_visible_in_tree() or not opened[2].is_empty():
		push_error("Editor should replace the selection and load the chart copy")
		quit(1)
		return
	editor._close(false)
	await editor.closed
	while selection._busy() and Time.get_ticks_msec() < _deadline:
		await process_frame
	if not selection.visible or selection._chart.get("index", -1) != chart.index:
		push_error("Editor exit must restore song selection")
		quit(1)
		return
	chart.merge({"from": 0, "to": 780, "loop": false})
	_page._begin(chart.index,chart)
	if not await _await_state("playing"):
		return
	var raw: bool = _page.get_node("Field").RawInputActive()
	print("Keyboard adapter ", DisplayServer.get_name(), " / ", _page.get_node("Field").KeyboardStatus())
	if not _multitouch(_page.get_node("Field")):
		push_error("Touch IDs, overlapping holds or cancellation failed")
		quit(1)
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_PAUSED)
	if not await _await_state("paused"):
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_RESUMED)
	_page._continue()
	if not await _await_state("playing"):
		return
	if _page.get_node("Field").LanePressed(2):
		push_error("A pre-pause contact remained pressed")
		quit(1)
		return
	if not await _await_state("results"):
		return
	var model := _page.get_node("Round")
	var result: Dictionary = model.Results()
	if not result.practice or result.replay:
		push_error("Practice must not publish scores or replays.")
		quit(1)
		return
	_page.get_node("Studio").report(result, false)
	await process_frame
	_page.get_node("Sheet").close()
	model.Leave()
	if not await _await_state("select"):
		return
	_page._home()
	await process_frame
	print("Silent practice and lifecycle passed, raw input active = ", raw)
	quit()
