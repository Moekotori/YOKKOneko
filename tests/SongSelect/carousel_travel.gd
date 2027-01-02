extends SceneTree
## Measure the handoff to free scrolling and the work at a card pool boundary.

class Catalog extends "res://dev/song_select_preview.gd":
	var reads := 0
	var levels := 0

	func Row(position: int) -> Dictionary:
		reads += 1
		return super.Row(position)

	func Level(position: int, level: int) -> Dictionary:
		levels += 1
		return super.Level(position, level)

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _check_spacing(list: Control) -> void:
	var cards := list.get_node("Cards").get_children().filter(func(card): return card.visible)
	cards.sort_custom(func(a, b): return a.row < b.row)
	for i in range(1, cards.size()):
		var gap: float = cards[i].position.y - cards[i - 1].get_rect().end.y
		_check(gap >= list.GAP - 0.1, "Incoming card crossed the old layout")

func _check_gestures(page: Control) -> void:
	var list: Control = page.carousel
	var area := list.get_global_rect()
	var pan := InputEventPanGesture.new()
	pan.position = area.get_center()
	pan.delta = Vector2(0, -0.5)
	var start: float = list._scroll.cursor
	root.push_input(pan, true)
	_check(is_equal_approx(list._scroll.cursor, start - 0.125), "Trackpad motion was delayed or quantized")
	list._scroll.fling(2100.0)
	list._process(0.03)
	var at_press: float = list._scroll.cursor
	_check(at_press > start and list._scroll.coasting(), "Touch release did not coast")
	var touch := InputEventScreenTouch.new()
	touch.pressed = true
	touch.position = area.get_center()
	root.push_input(touch, true)
	list._process(0.08)
	_check(list._scroll.cursor == at_press and list._drag.suppress_click, "Grabbing a fling failed to brake")
	touch.pressed = false
	root.push_input(touch, true)
	_check(page._position == 3, "Braking a fling selected another song")

func _check_rates() -> void:
	var reference := -1.0
	for hz in [60, 120, 160, 240]:
		var scroll := preload("res://pages/song_select/carousel_scroll.gd").new()
		scroll.fit(740.0, 100, 0.0)
		scroll.seek(24)
		for step in [1.0, 1.0, 2.0, -1.0]:
			scroll.wheel(step, 100)
			for frame in int(hz / 20):
				var previous := scroll.cursor
				scroll.advance(1.0 / hz)
				_check((scroll.cursor - previous) * step > 0.0, "Wheel reversed late or overshot")
		if reference < 0:
			reference = scroll.cursor
		_check(is_equal_approx(scroll.cursor, reference), "Wheel path changed with refresh rate")
		scroll.fling(18000.0)
		_check(scroll.target - scroll.cursor <= 4.5, "Fast fling exceeded its travel limit")
		scroll.drag(10.0, 100)
		_check(not scroll.coasting() and not scroll.moving(), "Direct input retained the previous fling")
		scroll.seek(1)
		scroll.fling(-18000.0)
		scroll.advance(1.0)
		_check(scroll.cursor == 0.0 and not scroll.moving(), "Fling did not stop at the boundary")

func _run() -> void:
	_check_rates()
	root.size = Vector2i(2560, 1440)
	var demo := preload("res://dev/song_select_preview.tscn").instantiate()
	demo.set_script(Catalog)
	root.add_child(demo)
	await process_frame
	var page := demo.get_node("Select")
	var list: Control = page.carousel
	var long_set: Dictionary = demo.Row(2)
	long_set.ids.append(20)
	long_set.count = long_set.ids.size()
	var jump := 0.0
	for song in [0, 2, 3, 7]:
		page.configure({"motion": false, "gain": 0.0, "muted": true})
		page._select(song, 0)
		page.configure({"motion": true, "gain": 0.0, "muted": true})
		var before := {}
		for card in list.get_node("Cards").get_children():
			if card.visible:
				before[card.row] = card.get_rect()
		list.browse(-1.0 if song == 7 else 1.0, song, page._count)
		for card in list.get_node("Cards").get_children():
			if card.visible and before.has(card.row):
				var previous: Rect2 = before[card.row]
				jump = maxf(jump, absf(card.position.y - previous.position.y))
				jump = maxf(jump, absf(card.get_rect().end.y - previous.end.y))
		for frame in 12:
			_check_spacing(list)
			list._process(1.0 / 60.0)
	_check(jump < 0.1, "Entering free scrolling moved a card before the first frame")
	page.configure({"motion": false, "gain": 0.0, "muted": true})
	page._select(3, 0)
	list.browse(1.0, 3, page._count)
	demo.reads = 0
	demo.levels = 0
	var costs := PackedInt64Array()
	for i in 80:
		var start := Time.get_ticks_usec()
		list.seek(2 if i % 2 == 0 else 6, 3, page._count)
		costs.append(Time.get_ticks_usec() - start)
	costs.sort()
	print("Handoff jump %.2f px, 80 window shifts: %d rows, %d levels, P95/P99 %d/%d us" %
			[jump, demo.reads, demo.levels, costs[75], costs[79]])
	# The first seek stays in the expanded window, then one new card enters per shift.
	_check(demo.reads == costs.size() - 1 and demo.levels == 0, "Window shifts rebound retained songs or difficulties")
	page.configure({"motion": true, "gain": 0.0, "muted": true})
	_check_gestures(page)
	print("Carousel travel checks: ", _errors, " errors")
	quit(int(_errors != 0))
