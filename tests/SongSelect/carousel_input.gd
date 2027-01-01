extends SceneTree
## Drive the same event path as the desktop and touchscreen list.
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _button(point: Vector2, down: bool) -> void:
	var event := InputEventMouseButton.new()
	event.position = point
	event.button_index = MOUSE_BUTTON_LEFT
	event.pressed = down
	event.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
	root.push_input(event, true)

func _move(point: Vector2, held := false) -> void:
	var event := InputEventMouseMotion.new()
	event.position = point
	event.button_mask = MOUSE_BUTTON_MASK_LEFT if held else 0
	root.push_input(event, true)

func _wheel(point: Vector2, direction: MouseButton) -> void:
	var event := InputEventMouseButton.new()
	event.position = point
	event.button_index = direction
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _click(card: Control) -> void:
	var point := card.get_global_rect().get_center()
	_move(point)
	_button(point, true)
	_button(point, false)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	await process_frame
	var page := fixture.get_node("Select")
	page.configure({"motion": false, "gain": 0.0, "muted": true})
	var start: Vector2 = page.carousel.get_global_rect().get_center()
	var end := start - Vector2(0, 106)
	var initial: int = page._position
	var row := page.carousel.get_node("Rows").get_child(0) as Control
	_move(start)
	_move(end)
	_check(page._position == initial, "Hover must not change songs")
	_button(start, true)
	# The release happened outside the window. Only the next motion reaches the list.
	_move(end)
	_move(end - Vector2(0, 106))
	_check(page._position == initial, "Motion without a held button must end a stale drag")
	_button(end, false)
	_button(start, true)
	page.carousel.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_move(end, true)
	_button(end, false)
	_check(page._position == initial, "Losing focus cancels the gesture")
	_button(start, true)
	page.bars.get_node("Header/Settings").pressed.emit()
	var drawer: Control = fixture.get_node("Options").drawer
	_check(drawer.visible and not page.can_process(), "Preview uses the settings drawer")
	_button(start, false)
	drawer.get_node("%Motion").button_pressed = false
	drawer.close()
	_move(end, true)
	_move(start)
	_check(page.can_process() and page._position == initial, "Opening a modal cancels the old press")
	page.configure({"motion": true, "gain": 0.0, "muted": true})
	_button(start, true)
	_move(start - Vector2(0, 24), true)
	_button(start - Vector2(0, 24), false)
	_check(page._position == initial, "Short mouse motion cannot flick to the next song")
	page.configure({"motion": false, "gain": 0.0, "muted": true})
	_button(start, true)
	_move(end, true)
	_button(end, false)
	_move(start)
	_check(page._position == initial and page.carousel.viewport_row == initial + 1, "An intentional drag advances exactly once")
	_check(not row.visible, "Dragging must not open the next song's difficulties")
	var touch := InputEventScreenTouch.new()
	touch.position = start
	touch.pressed = true
	root.push_input(touch, true)
	var drag := InputEventScreenDrag.new()
	drag.position = end
	root.push_input(drag, true)
	touch.position = end
	touch.pressed = false
	root.push_input(touch, true)
	_check(page._position == initial and page.carousel.viewport_row == initial + 2, "Touch drag remains available")
	_check(not row.visible, "Touch scrolling keeps difficulties closed")
	_wheel(start, MOUSE_BUTTON_WHEEL_UP)
	_check(page._position == initial and page.carousel.viewport_row == initial + 1 and not row.visible, "Wheel up only browses songs")
	_click(page.carousel._active)
	_check(row.visible, "Clicking the focused song opens difficulties")
	var chosen: int = page._chart.index
	var before := row.get_global_rect().position.y
	_wheel(start, MOUSE_BUTTON_WHEEL_DOWN)
	_check(page._position == initial and page.carousel.viewport_row == initial + 1 and row.visible
			and row.get_global_rect().position.y < before and page._chart.index == chosen,
			"Wheel down should move the expanded difficulties without changing charts")
	_click(page.carousel._active)
	_check(not row.visible, "Clicking the expanded header after scrolling should fold it")
	_wheel(start, MOUSE_BUTTON_WHEEL_DOWN)
	_check(not row.visible and page.carousel.levels_folded, "Wheel should preserve a manual fold")
	page.popups.keys_changed.emit(7)
	var starts: Array[int] = []
	page.chosen.connect(func(index: int, _data: Dictionary) -> void: starts.append(index))
	_wheel(start, MOUSE_BUTTON_WHEEL_UP)
	var card: Control = page.carousel._active
	_check(page._group.count == 1 and not row.visible and page.carousel._marked == null,
		"A single matching difficulty needs no extra row on scroll")
	_check(card.get_node("Artist").text.contains("[7K] Another") and card.get_node("Artist").text.contains("5.76"),
		"The card shows the only matching chart and rating")
	_click(page.carousel._following)
	_check(page._chart.index == 42 and not row.visible and starts.is_empty(),
		"Clicking another single chart selects it without starting")
	_click(page.carousel._active)
	_check(starts == [42] and not page.carousel.levels_folded and not row.visible,
		"Clicking the selected single chart plays it without toggling rows")
	page.navigation.set_keys(0)
	page.bars.query.text = "Blue Signal"
	page._filter()
	_check(page._count == 1 and row.visible, "A single song with several difficulties still expands")
	_click(page.carousel._active)
	_check(page._count == 1 and not row.visible, "Clicking the selected song collapses its difficulties")
	var chart: int = page._chart.index
	_wheel(start, MOUSE_BUTTON_WHEEL_DOWN)
	_check(not row.visible and page._chart.index == chart,
		"A lone collapsed song must not open or change difficulty on scroll")
	_click(page.bars.get_node("Header/Collections"))
	var pack: int = page._position
	_wheel(start, MOUSE_BUTTON_WHEEL_DOWN)
	_check(page.navigation.browsing() and page._position == pack and page.carousel.viewport_row != pack, "Wheel browses collections without entering one")
	page.configure({"motion": true, "gain": 0.0, "muted": true})
	var point: Vector2 = page.carousel._active.get_global_rect().get_center()
	_button(point, true)
	_wheel(point, MOUSE_BUTTON_WHEEL_UP)
	_button(point, false)
	_check(page.navigation.browsing() and page._position == pack, "Release after scrolling cannot open a moving collection")
	page.configure({"motion": false, "gain": 0.0, "muted": true})
	_click(page.carousel._active)
	_check(page.navigation.pack >= 0 and row.visible, "Clicking a collection opens its songs")
	page.configure({"motion": true, "gain": 0.0, "muted": true})
	_wheel(start, MOUSE_BUTTON_WHEEL_DOWN)
	_check(row.visible, "Animated scrolling should keep the current difficulties open")
	print("Carousel input: %d errors" % _errors)
	quit(int(_errors != 0))
