extends SceneTree
## Exercise the scrolling list between input events, including recycled cards.

var _errors := 0
var _list: Control
var _point: Vector2

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _button(button: MouseButton, down: bool, factor := 1.0) -> void:
	var event := InputEventMouseButton.new()
	event.position = _point
	event.button_index = button
	event.pressed = down
	event.factor = factor
	root.push_input(event, true)

func _wheel(amount: float) -> void:
	var button := MOUSE_BUTTON_WHEEL_DOWN if amount > 0 else MOUSE_BUTTON_WHEEL_UP
	_button(button, true, absf(amount))
	_button(button, false, absf(amount))

func _drag(distance: float) -> void:
	_point.y += distance
	var event := InputEventMouseMotion.new()
	event.position = _point
	event.button_mask = MOUSE_BUTTON_MASK_LEFT
	root.push_input(event, true)

func _check_rows() -> void:
	var cards := _list.get_node("Cards").get_children().filter(func(card): return card.visible)
	cards.sort_custom(func(a, b): return a.row < b.row)
	for i in range(1, cards.size()):
		var gap: float = cards[i].position.y - cards[i - 1].get_rect().end.y
		_check(gap >= 10.9 and cards[i].row == cards[i - 1].row + 1, "Overlapping or missing song")
	var rows := _list.get_node("Rows") as Control
	if _list._active:
		_check(_list._marked != null and _list._marked.visible, "Wheel folded the current song")
		_check(is_equal_approx(rows.position.y, _list._active.get_rect().end.y),
				"Difficulties detached from the song header")
		if _list._following:
			_check(is_equal_approx(rows.get_rect().end.y + _list.GAP, _list._following.position.y),
					"Next song did not leave room for the difficulty rows")

func _check_long_set(demo: Node, page: Control) -> void:
	# Repeat the sample's two levels to fill all five slots and show the paging controls.
	var song: Dictionary = demo.Row(0)
	song.ids.append_array([0, 1, 0, 1])
	song.count = song.ids.size()
	page._select(0, 3)
	var rows := _list.get_node("Rows") as Control
	var count := _list.get_node("Count") as Control
	var row := rows.get_child(3) as Control
	_point = row.get_global_rect().get_center()
	_wheel(1)
	_check_rows()
	_check(count.visible and is_equal_approx(count.get_rect().get_center().y, rows.get_rect().get_center().y),
			"Difficulty counter did not follow the scrolled rows")
	_point = row.get_global_rect().get_center()
	_button(MOUSE_BUTTON_LEFT, true)
	_button(MOUSE_BUTTON_LEFT, false)
	_check(_list._marked == row and row.get_global_rect().has_point(_point) and page._level == 4,
			"Clicking a scrolled difficulty moved it away from the pointer")
	_wheel(20)
	_check(_list._active == null and not count.visible, "Offscreen controls should leave the card pool")
	_wheel(-20)
	_check_rows()
	_check(_list._marked == row and row.level == 4 and count.visible,
			"Scrolling back did not restore the same difficulty window")

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var demo := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(demo)
	await process_frame
	var page := demo.get_node("Select")
	page.configure({"motion": false, "gain": 0.0, "muted": true})
	page.configure({"motion": true, "gain": 0.0, "muted": true})
	_list = page.carousel
	_point = _list.get_global_rect().get_center()
	var chart: int = page._chart.index
	var initial: int = page._position
	for step in [1, -1, 1, 1, 1, -1, -1, -1, -1]:
		_wheel(step)
		for frame in 5:
			_check_rows()
			await process_frame
	await create_timer(0.26).timeout
	_check(page._chart.index == chart and not _list.is_processing(), "Browsing should settle without switching charts")
	var active: Control = _list._active
	var y := active.position.y
	var pitch: float = _list._scroll.pitch
	_wheel(0.25)
	_wheel(-0.25)
	_check(not _list.is_processing(), "Opposite partial wheel events in one frame should cancel")
	_wheel(0.25)
	await create_timer(0.26).timeout
	_check(absf(active.position.y - y + pitch * 0.25) < 0.1, "Fractional wheel input jumped a full row")
	for i in 3:
		_wheel(1)
	await process_frame
	await process_frame
	y = active.position.y
	_wheel(-1)
	_check(is_equal_approx(active.position.y, y), "Reversing teleported a card")
	await process_frame
	_check(active.position.y > y, "Old wheel travel survived a reversal")
	_button(MOUSE_BUTTON_LEFT, true)
	y = active.position.y
	for distance in [-30, -40, -60, 75, 55]:
		_drag(distance)
		y += distance
		_check(absf(active.position.y - y) < 0.1, "Drag slipped across a row boundary")
		_check_rows()
	_button(MOUSE_BUTTON_LEFT, false)
	_wheel(1)
	page.configure({"motion": false, "gain": 0.0, "muted": true})
	_check(not _list.is_processing(), "Disabling motion must stop any pending travel")
	_wheel(-20)
	_check(_list.viewport_row == 0, "Wheel should stop at the first song")
	_wheel(initial)
	_check_rows()
	_point = _list._active.get_global_rect().get_center()
	_button(MOUSE_BUTTON_LEFT, true)
	_button(MOUSE_BUTTON_LEFT, false)
	_check(_list._marked == null and page._chart.index == chart, "Clicking the scrolled header should fold it")
	_point = _list._active.get_global_rect().get_center()
	_button(MOUSE_BUTTON_LEFT, true)
	_button(MOUSE_BUTTON_LEFT, false)
	_check(_list._marked != null and page._chart.index == chart, "Clicking the preview song should reopen it")
	_check_long_set(demo, page)
	print("Carousel scroll checks: ", _errors, " errors")
	quit(int(_errors != 0))
