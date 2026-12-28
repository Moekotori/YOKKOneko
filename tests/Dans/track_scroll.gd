extends SceneTree
## Five songs, four visible rows. Exercise actual GUI delivery without opening audio.

var _errors := 0
var _chosen: Array[int] = []
var _starts: Array[Vector2i] = []

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _button(at: Vector2, down: bool, double := false, wheel := 0.0) -> void:
	var event := InputEventMouseButton.new()
	event.position = at
	event.pressed = down
	event.double_click = double and down
	event.button_index = MOUSE_BUTTON_LEFT
	if wheel:
		event.button_index = MOUSE_BUTTON_WHEEL_DOWN if wheel > 0 else MOUSE_BUTTON_WHEEL_UP
		event.factor = absf(wheel)
	elif down:
		event.button_mask = MOUSE_BUTTON_MASK_LEFT
	root.push_input(event, true)

func _click(at: Vector2, double := false, wheel := 0.0) -> void:
	_button(at, true, double, wheel)
	_button(at, false, false, wheel)

func _drag(at: Vector2, dy: float, double := false) -> void:
	_button(at, true, double)
	var event := InputEventMouseMotion.new()
	event.button_mask = MOUSE_BUTTON_MASK_LEFT
	event.position = at + Vector2(0, dy)
	root.push_input(event, true)
	_button(event.position, false)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var detail := preload("res://pages/dan/detail.tscn").instantiate()
	detail.theme = preload("res://pages/song_select/theme.tres")
	root.add_child(detail)
	var tracks := detail.get_node("Tracks")
	tracks.chosen.disconnect(detail._select_song)
	tracks.chosen.connect(_chosen.append)
	tracks.play_requested.connect(func(i: int, practice: bool): _starts.append(Vector2i(i, int(practice))))
	var scroll := tracks.get_node("Scroll")
	var bar: VScrollBar = scroll.get_node("Bar")
	var rows: VBoxContainer = scroll.get_node("List")
	var songs := []
	for i in 5:
		songs.append({"number": i + 1, "title": "Song %d" % i, "notes": 123, "skill": "",
			"start": 0, "end": 10000, "duration": 10000, "best": -1, "density": PackedByteArray()})
	tracks.populate(songs, 0, true, true)
	await process_frame
	await process_frame
	var point: Vector2 = rows.get_child(1).get_global_rect().get_center()
	_check(bar.visible and bar.page == 4 and bar.size.x > 0 and bar.position.x == rows.size.x, "Four visible songs")
	_click(point, false, 1.0)
	for frame in 5:
		await process_frame
	var y := rows.position.y
	_check(y < 0 and y > -115, "Wheel jumped instead of easing")
	_click(point, false, -1.0)
	await process_frame
	_check(rows.position.y > y, "Direction reversal lagged")
	await create_timer(0.25).timeout
	_click(point, false, 0.25)
	await create_timer(0.25).timeout
	_check(is_equal_approx(rows.position.y, -28.75), "Partial wheel lost precision")
	_click(point, false, 6.0)
	await create_timer(0.25).timeout
	_check(rows.position.y == -115 and bar.value == 1 and not scroll.is_processing(), "Last song and idle")
	_check(_chosen == [0] and _starts.is_empty(), "Scrolling changed the preview")
	_click(point)
	_click(point)
	_check(_chosen == [0, 2] and _starts.is_empty(), "Repeated single clicks should only select once")
	_drag(point, 35, true)
	_drag(rows.get_child(2).get_node("Challenge").get_global_rect().get_center(), 25)
	_check(_chosen == [0, 2] and _starts.is_empty(), "Dragging activated practice or challenge")
	await create_timer(0.25).timeout
	bar.value = 0.5
	_check(rows.position.y == -57.5, "Scrollbar should follow the pointer")
	bar.value = 0
	_click(point, true)
	_check(tracks.selected == 1 and _starts.is_empty(), "Double click carried over from another song")
	_click(point, true)
	_check(_starts == [Vector2i(1, 1)], "Double click should start one practice")
	_click(rows.get_child(2).get_node("Challenge").get_global_rect().get_center())
	_check(_starts == [Vector2i(1, 1), Vector2i(2, 0)], "Trophy action")
	tracks.move(3)
	await create_timer(0.25).timeout
	_check(rows.position.y == -115 and tracks.selected == 4, "Keyboard reveal")
	_click(point, false, -1.0)
	tracks.populate(songs, 4, true, false)
	_check(rows.position.y == -115 and not scroll.is_processing(), "Restore last song without stale motion")
	_click(point, false, -1.0)
	_check(rows.position.y == 0 and not scroll.is_processing(), "Motion disabled")
	var pan := InputEventPanGesture.new()
	pan.position = point
	pan.delta = Vector2(0, 1)
	root.push_input(pan, true)
	_check(rows.position.y == -28.75, "Trackpad pan")
	var touch := InputEventScreenTouch.new()
	touch.position = point
	touch.pressed = true
	root.push_input(touch, true)
	var drag := InputEventScreenDrag.new()
	drag.position = point - Vector2(0, 65)
	root.push_input(drag, true)
	_check(is_equal_approx(rows.position.y, -93.75), "Touch movement under finger")
	touch.position = drag.position
	touch.pressed = false
	root.push_input(touch, true)
	_check(rows.position.y == -115 and tracks.selected == 4 and _starts.size() == 2, "Touch release")
	tracks.populate(songs.slice(0, 3), 0, false, true)
	_check(not bar.visible and rows.position.y == 0, "Short list reset")
	print("Dan track scroll checks: ", _errors, " errors")
	quit(int(_errors != 0))
