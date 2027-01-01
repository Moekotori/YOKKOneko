extends SceneTree
## Deliver star-filter batches while the player browses away from the preview.

class Catalog extends "res://dev/song_select_preview.gd":
	signal StarProgress(done: int, total: int)

	func FocusGroup() -> int: return 0
	func FocusChart() -> int: return 1
	func SaveError() -> String: return ""

	func publish(ids: Array, done: int) -> void:
		_rows = _songs("", 0, 0, -1).filter(func(song): return song.id in ids)
		StarProgress.emit(done, 10 if done else 0)
		Listed.emit(_rows.size(), 0)

var _errors := 0
var _list: Control

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _wheel(amount: float) -> void:
	var event := InputEventMouseButton.new()
	event.position = _list.get_global_rect().get_center()
	event.button_index = MOUSE_BUTTON_WHEEL_DOWN
	event.factor = amount
	event.pressed = true
	root.push_input(event, true)

func _top(group: int) -> float:
	for card in _list.get_node("Cards").get_children():
		if card.visible and card.group == group:
			return card.position.y
	return INF

func _check_drag(demo: Node) -> void:
	var button := InputEventMouseButton.new()
	button.position = _list.get_global_rect().get_center()
	button.button_index = MOUSE_BUTTON_LEFT
	button.pressed = true
	root.push_input(button, true)
	var drag := InputEventMouseMotion.new()
	drag.button_mask = MOUSE_BUTTON_MASK_LEFT
	drag.position = button.position + Vector2(0, 35)
	root.push_input(drag, true)
	var y := _top(7)
	demo.publish(range(9), 0)
	drag.position.y += 24
	root.push_input(drag, true)
	_check(is_finite(y) and is_equal_approx(_top(7), y + 24), "The final batch interrupted an active drag")
	button.position = drag.position
	button.pressed = false
	root.push_input(button, true)

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var demo := preload("res://dev/song_select_preview.tscn").instantiate()
	demo.set_script(Catalog)
	root.add_child(demo)
	await process_frame
	var page := demo.get_node("Select")
	page.configure({"motion": false, "gain": 0.0, "muted": true})
	_list = page.carousel
	demo.publish([0, 1, 3, 4, 6, 7, 8], 7)
	page._select(0, 1)
	_wheel(5.25)
	var y := _top(7)
	_check(is_finite(y) and not _list._active, "Expected to scroll beyond the selected song")
	demo.publish([0, 1, 2, 3, 4, 6, 7, 8], 8)
	_check(is_equal_approx(_top(7), y) and _list.viewport_row == 6,
			"Inserting a result above the viewport pulled the list back to the preview")
	page.configure({"motion": true, "gain": 0.0, "muted": true})
	_wheel(0.5)
	await process_frame
	y = _top(7)
	demo.publish(range(9), 9)
	_check(is_finite(y) and is_equal_approx(_top(7), y) and _list.is_processing(),
			"A new batch interrupted the wheel animation")
	await create_timer(0.26).timeout
	_check(_top(7) < y and is_equal_approx(_list._scroll.cursor, 7.75) and page._chart.index == 1,
			"The remaining wheel travel or preview changed")
	_check_drag(demo)
	page.bars.query.text = "Blue Signal"
	page._filter()
	_check(_list.viewport_row == -1 and page._count == 1 and _list._active.group == 3,
			"A new search must still focus its own results")
	print("Carousel batch checks: ", _errors, " errors")
	quit(int(_errors != 0))
