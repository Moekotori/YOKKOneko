extends SceneTree
## Exercise the production browser with an in-memory course directory and no playback.

var _list: Control
var _rows: Control
var _chosen: Array[int] = []
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _window(first: int, limit: int) -> void:
	_check(limit <= 9, "Unbounded course request")
	var items := []
	for i in range(first, mini(first + limit, _list._count)):
		items.append({"row": i, "index": 200 + i, "rank": str(i), "series": "Example",
			"keys": 4, "duration": 100000, "required": 1, "count": 0, "edition": "", "art": null})
	_list.show_window(items)

func _button(at: Vector2, down: bool, key := MOUSE_BUTTON_LEFT, factor := 1.0) -> void:
	var event := InputEventMouseButton.new()
	event.position = at
	event.button_index = key
	event.pressed = down
	event.button_mask = MOUSE_BUTTON_MASK_LEFT if down and key == MOUSE_BUTTON_LEFT else 0
	event.factor = factor
	root.push_input(event, true)

func _wheel(step: float) -> void:
	var key := MOUSE_BUTTON_WHEEL_DOWN if step > 0 else MOUSE_BUTTON_WHEEL_UP
	var at := _rows.get_global_rect().get_center()
	_button(at, true, key, absf(step))
	_button(at, false, key, absf(step))

func _drag(at: Vector2) -> void:
	var event := InputEventMouseMotion.new()
	event.button_mask = MOUSE_BUTTON_MASK_LEFT
	event.position = at
	root.push_input(event, true)

func _check_rows() -> void:
	var cards := _rows.get_children().filter(func(card): return card.visible)
	cards.sort_custom(func(a, b): return a.row < b.row)
	_check(cards.size() == 9 and cards[0].position.y <= 0 and cards[-1].get_rect().end.y >= _rows.size.y,
			"Missing edge card")
	for i in range(1, cards.size()):
		_check(cards[i].row == cards[i - 1].row + 1 and cards[i].chart == 200 + cards[i].row
				and is_equal_approx(cards[i].position.y - cards[i - 1].position.y, 108.0),
				"Course gap, overlap or stale cover index")

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var browser := preload("res://pages/dan/browser.tscn").instantiate()
	root.add_child(browser)
	await process_frame
	_list = browser.get_node("Frame/Courses")
	_rows = _list.get_node("Rows")
	_list.window_requested.disconnect(browser._read_window)
	_list.selected.disconnect(browser._select)
	_list.window_requested.connect(_window)
	_list.selected.connect(_chosen.append)
	_list.populate(111, 7)
	_check(_rows.get_child_count() == 9 and _rows.clip_contents, "Bounded, clipped list")
	var card: Control = _rows.get_child(7)
	_wheel(-0.25)
	await create_timer(0.26).timeout
	_check(absf(card.position.y - 27.0) < 0.1, "Partial wheel movement")
	_wheel(-3)
	for i in 4:
		await process_frame
		_check_rows()
	var y := card.position.y
	_wheel(1)
	await process_frame
	_check(card.position.y < y, "Wheel should reverse immediately")
	for step in [2, 1, -1, -1, -2, 1, 2]:
		_wheel(step)
		for frame in 5:
			await process_frame
			_check_rows()
	_list.get_node("Next").pressed.emit()
	await create_timer(0.3).timeout
	_check(not _rows.is_processing() and _chosen == [7], "Browsing or paging restarted the preview")
	_check_rows()
	var point := _rows.get_global_rect().get_center()
	var middle := _rows.get_children().filter(func(c): return c.get_global_rect().has_point(point))[0] as Control
	var before := middle.global_position.y
	_button(point, true)
	_drag(point - Vector2(0, 132))
	_check(is_equal_approx(middle.global_position.y, before - 132), "Pointer slipped at the row boundary")
	_button(point - Vector2(0, 132), false)
	_check(_chosen == [7], "Drag release selected a course")
	_wheel(500)
	await create_timer(0.4).timeout
	_check_rows()
	_check(_list.get_node("Next").disabled and _list.get_node("Page").text.begins_with("16"), "Last page")
	var last: Control = _rows.get_child(110 % 9)
	point = last.get_global_rect().get_center()
	_button(point, true)
	_button(point, false)
	_check(_chosen == [7, 110], "Click selected the wrong recycled course")
	_wheel(-8)
	_list.populate(2, 0)
	_check(not _rows.is_processing() and not _list.get_node("Page").visible, "Filter reset during movement")
	_list.motion = false
	_list.populate(111, 0)
	_wheel(8)
	_check(not _rows.is_processing() and _rows.get_child(8).position.y == 0, "Motion disabled")
	point = _rows.get_global_rect().get_center()
	_button(point, true)
	_wheel(9)
	_button(point, false)
	_check(_chosen[-1] == 0, "A recycled button was activated by a late mouse release")
	var touch := InputEventScreenTouch.new()
	touch.position = point
	touch.pressed = true
	root.push_input(touch, true)
	var drag := InputEventScreenDrag.new()
	drag.position = point - Vector2(0, 108 * _rows.get_global_transform().get_scale().y)
	root.push_input(drag, true)
	touch.position = drag.position
	touch.pressed = false
	root.push_input(touch, true)
	_check(_rows.get_child(18 % 9).position.y == 0 and _chosen[-1] == 0, "Touch drag should only browse")
	var key := InputEventKey.new()
	key.keycode = KEY_DOWN
	key.pressed = true
	root.push_input(key, true)
	_check(_chosen[-1] == 18, "Keyboard navigation jumped back to the offscreen selection")
	_list.populate(0, -1)
	_check(_rows.get_children().all(func(c): return not c.visible), "Stale rows after empty filter")
	print("Dan scroll checks: ", _errors, " errors")
	quit(int(_errors != 0))
