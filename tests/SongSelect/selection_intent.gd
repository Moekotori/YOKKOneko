extends SceneTree
## Interleave real button presses with list changes, without audio or a player profile.

class Catalog extends "res://dev/song_select_preview.gd":
	var hold := false

	func Filter(text: String, keys: int, shelf: int, order: int, selected: int, pack := -1, kind := 0,
			chart := -1, prefer_best := false) -> void:
		if not hold:
			super.Filter(text, keys, shelf, order, selected, pack, kind, chart, prefer_best)

var _page: Control
var _errors := 0
var _starts: Array[int] = []

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _mouse(at: Vector2, pressed: bool, button := MOUSE_BUTTON_LEFT) -> void:
	var event := InputEventMouseButton.new()
	event.position = at
	event.button_index = button
	event.pressed = pressed
	event.button_mask = MOUSE_BUTTON_MASK_LEFT if pressed else 0
	root.push_input(event, true)

func _key(code: Key, echo := false, shift := false) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.shift_pressed = shift
	event.pressed = true
	event.echo = echo
	root.push_input(event, true)
	event.pressed = false
	event.echo = false
	root.push_input(event, true)

func _scroll_while_held(at: Vector2) -> void:
	_mouse(at, true)
	_mouse(at, true, MOUSE_BUTTON_WHEEL_DOWN)
	_mouse(at, false, MOUSE_BUTTON_WHEEL_DOWN)
	_mouse(at, false)

func _repeat_filter(menu: String) -> void:
	_page.popups.toggle(menu)
	_key(KEY_ENTER)
	_check(not _page.popups.visible, "Confirming an unchanged filter should close the menu")

func _run() -> void:
	root.size = Vector2i(2560, 1440)
	var demo := preload("res://dev/song_select_preview.tscn").instantiate()
	demo.set_script(Catalog)
	root.add_child(demo)
	await process_frame
	_page = demo.get_node("Select")
	_page.configure({"gain": 0.0, "muted": true, "motion": false})
	_page.chosen.connect(func(index: int, _details: Dictionary) -> void: _starts.append(index))
	var scores := _page.get_node("Surface/Details/Scores")
	var report := _page.get_node("ScoreReport")
	var point: Vector2 = scores._views[0].get_global_rect().get_center()
	_scroll_while_held(point)
	_check(scores._first == 1 and not report.visible,
		"Releasing after scrolling must not open a different score")
	var drag := InputEventMouseMotion.new()
	drag.position = scores._views[1].get_global_rect().get_center()
	drag.relative = drag.position - point
	drag.button_mask = MOUSE_BUTTON_MASK_LEFT
	_mouse(point, true)
	root.push_input(drag, true)
	_mouse(drag.position, false)
	_check(scores._first == 0 and not report.visible,
		"Dragging back to the best play should scroll without opening a score")
	report.close()
	_mouse(point, true)
	_mouse(point, false)
	_check(report.visible, "A new click should still open the visible score")
	_key(KEY_ESCAPE)
	var rows := _page.get_node("Surface/Carousel/Rows")
	point = rows.get_child(2).get_global_rect().get_center()
	_mouse(point, true)
	_key(KEY_DOWN)
	_mouse(point, false)
	_check(_page._chart.index == 32 and _starts.is_empty(),
		"A key change while held must not turn a difficulty click into Play")
	_mouse(point, true)
	_mouse(point, false)
	_check(_starts == [32], "An intentional second click should still start the chosen chart")
	_starts.clear()
	_page._insert_search("Waterfall")
	_mouse(point, true)
	_mouse(point, false)
	_check(_starts.is_empty(), "Clicking an old result must not start a new search match")
	_starts.clear()
	_key(KEY_ESCAPE)
	_page._select(3, 2)
	_page._pick_card(3)
	for menu in ["Keys", "Format", "Sort"]:
		_repeat_filter(menu)
		_check(_page.carousel.levels_folded, "Reconfirming %s must keep difficulties folded" % menu)
	_page._song(1, true)
	_page.bars.query.grab_focus()
	_key(KEY_ESCAPE)
	_check(not _page.bars.query.has_focus() and _page.carousel.viewport_row == 4,
		"Leaving an empty search should keep the scroll position")
	_page.bars.query.text = "no such title"
	_page._filter()
	_check(_page._count == 0, "Expected an empty list")
	_page.popups.group_changed.emit(3)
	_key(KEY_ESCAPE)
	_check(_page._count == 0 and _page.bars.query.text == "no such title", "Restore empty search after browsing")
	_key(KEY_ESCAPE)
	_check(_page._chart.index == 32, "Clearing an empty search should restore the previous difficulty")
	demo.hold = true
	_page._insert_search("Waterfall")
	_key(KEY_ENTER)
	demo.hold = false
	_page.popups.keys_changed.emit(7)
	_check(_starts.is_empty(), "A replacement filter must not inherit Enter")
	_key(KEY_ESCAPE)
	_page.popups.keys_changed.emit(0)
	demo.hold = true
	_page._insert_search("Waterfall")
	_key(KEY_ENTER)
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	demo.hold = false
	demo.Filter("Waterfall", 0, 0, 0, -1)
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_check(_starts.is_empty(), "A search finishing in the background must not launch a chart")
	_key(KEY_ENTER)
	_check(_starts == [40], "Enter should work again after focus returns")
	_key(KEY_ESCAPE)
	_page.popups.group_changed.emit(3)
	var track: Control = _page.summary.get_node("Tracks").get_child(0)
	_scroll_while_held(track.get_global_rect().get_center())
	_check(_page.navigation.browsing() and _page.summary._first == 1,
		"Releasing after scrolling must not open a recycled collection shortcut")
	point = track.get_global_rect().get_center()
	var chart: int = track.chart
	_mouse(point, true)
	_mouse(point, false)
	_check(_page.navigation.pack == 0 and _page._chart.index == chart, "New click opens the visible track")
	_repeat_filter("Group")
	_check(_page.navigation.pack == 0 and _page._chart.get("index") == chart,
		"Choosing the checked grouping must not leave the open collection")
	_key(KEY_RIGHT, false, true)
	_check(_page.navigation.pack == 6, "Next collection opens")
	_page.popups.keys_changed.emit(4)
	_check(not _page._count, "7K Practice should be empty under a 4K filter")
	_key(KEY_LEFT, false, true)
	_check(_page.navigation.pack == 0 and _page._count > 0 and _page.navigation.mode == 4,
		"An empty group should allow switching to the preceding group with the same filter")
	_key(KEY_ESCAPE)
	_key(KEY_ESCAPE, true)
	_check(_page.navigation.browsing(), "Holding Escape should not skip past the collection list")
	_page._insert_search("7K Practice")
	_key(KEY_ENTER, false, true)
	_check(_page.navigation.pack == 6, "Shift+Enter should open the filtered collection")
	_page.popups.group_changed.emit(18)
	var reset := _page.carousel.get_node("Reset") as BaseButton
	_check(not _page._count and reset.caption == "select.return_songs",
		"An empty grouping without filters should say it returns to song selection")
	reset.pressed.emit()
	_check(_page.navigation.shelf == 0 and _page._count > 0, "Return from an empty grouping")
	print("Selection intent checks: ", _errors, " errors")
	quit(int(_errors != 0))
