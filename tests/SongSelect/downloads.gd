extends SceneTree
## Offline UI by default. --catalog reads listing metadata and cover thumbnails only.
var errors := 0

class PageFixture extends Node:
	signal Results(rows: Array, next: int, problem: String)
	signal ThumbnailReady(index: int, texture: Texture2D)
	var offset := -1
	func Search(_game: String, _keyword: String, start: int) -> void:
		offset = start
	func ClearSearch(_discard: bool) -> void:
		offset = -1

const TransferFixture := preload("res://../tests/SongSelect/download_fixture.gd")

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, description: String) -> void:
	if not ok:
		errors += 1
		printerr("downloads: ", description)

func _press(key: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = key
	event.pressed = true
	root.push_input(event, true)

func _capture(name: String) -> void:
	if DisplayServer.get_name() != "headless" and root.mode != Window.MODE_MINIMIZED:
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://" + name + ".png")

func _click(control: Control, fraction := Vector2(0.5, 0.5)) -> void:
	_click_at(control.get_global_transform_with_canvas() * (control.size * fraction))

func _click_at(point: Vector2) -> void:
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = point
		event.pressed = pressed
		root.push_input(event, true)

func _hover(control: Control) -> void:
	var event := InputEventMouseMotion.new()
	event.position = control.get_global_transform_with_canvas() * (control.size * 0.5)
	root.push_input(event, true)

func _submit(query: LineEdit, text: String) -> void:
	query.text = text
	query.text_submitted.emit(text)

func _drag(slider: Control, start: float, finish: float, query: LineEdit, offset := 0.0) -> void:
	var before := query.text
	var transform := slider.get_global_transform_with_canvas()
	var down := InputEventMouseButton.new()
	down.button_index = MOUSE_BUTTON_LEFT
	down.pressed = true
	down.position = transform * Vector2(slider._x(start) + offset, slider.size.y / 2)
	root.push_input(down, true)
	var move := InputEventMouseMotion.new()
	move.button_mask = MOUSE_BUTTON_MASK_LEFT
	move.position = transform * Vector2(slider._x(finish) + offset, slider.size.y / 2)
	root.push_input(move, true)
	_check(query.text == before, "preview only while dragging")
	var up := down.duplicate() as InputEventMouseButton
	up.position = move.position
	up.pressed = false
	root.push_input(up, true)

func _touch(slider: Control, start: float, finish: float, cancel: bool) -> void:
	var transform := slider.get_global_transform_with_canvas()
	var down := InputEventScreenTouch.new()
	down.index = 1
	down.pressed = true
	down.position = transform * Vector2(slider._x(start), slider.size.y / 2)
	root.push_input(down, true)
	var move := InputEventScreenDrag.new()
	move.index = down.index
	move.position = transform * Vector2(slider._x(finish), slider.size.y / 2)
	root.push_input(move, true)
	var up := down.duplicate() as InputEventScreenTouch
	up.position = move.position
	up.pressed = false
	up.canceled = cancel
	root.push_input(up, true)

func _pages(pane: Node, list: Node, rows: GridContainer) -> void:
	var feed := PageFixture.new()
	root.add_child(feed)
	list.bind(feed)
	var sample := preload("res://pages/downloads/sample.gd").rows("Bms", "")
	list.query("Bms", "", "", 0.0)
	feed.Results.emit(sample, 41, "")
	await process_frame
	var card := rows.get_child(0)
	var count := rows.get_child_count()
	_click(list.get_node("%Next"))
	_check(feed.offset == 41 and card.disabled, "paging uses the directory cursor")
	var work: Dictionary = sample[3].duplicate(true)
	work.title = "星をめぐる物語 " + "A very long title with multiple featured artists ".repeat(2)
	for i in range(1, 12):
		var pattern: Dictionary = work.maps[0].duplicate()
		pattern.index = i
		pattern.rating = i + 4
		pattern.bpm += i
		work.maps.append(pattern)
	feed.Results.emit([work], -1, "")
	await process_frame
	_check(rows.get_child_count() == count and rows.get_child(0) == card and not rows.get_child(1).visible,
		"reuse one page of cards")
	_check(card.art() == null and not card.disabled and list.get_node("%Next").disabled, "clear previous page art")
	_check(not card.get_node("Stats/Timing/BPM").visible and not card.get_node("Stats/Status").visible,
		"no shared BPM or rank label for a multi-tempo BMS result")
	var stats := card.get_node("Stats") as Control
	var hint: String = card.get_tooltip(stats.get_global_rect().get_center() - card.global_position)
	_check(hint == tr("download.difficulties") and card.get_tooltip(Vector2(4, 4)).contains(work.title),
		"rating preview and full title use distinct hover targets")
	var tip := card._make_custom_tooltip(hint) as Control
	_check(tip != null and tip.get_node("Rows").get_child_count() == 21 and tip.get_node("More").text == "+5",
		"hover limits the preview, detail retains the complete set")
	if tip:
		tip.free()
	_click(card)
	await process_frame
	var view := pane.get_node("%Details")
	var choices := view.get_node("%Options")
	var viewport := view.get_node("%List") as ScrollContainer
	_check(not view.get_node("%Related").visible and not view.get_node("%Balance").visible,
		"one search result and no reported holds")
	var title := view.get_node("%Title") as Label
	_check(title.get_theme_font_size("font_size") < 66 and
		title.get_global_rect().end.x <= view.get_node("%Fetch").global_position.x, "long title fits next to actions")
	choices.get_child(11).grab_focus()
	await process_frame
	_check(choices.get_child(11).button_pressed and viewport.scroll_vertical > 0 and
		viewport.get_global_rect().end.y <= view.get_global_rect().end.y and
		viewport.get_global_rect().end.y > view.get_node("Footer").global_position.y,
		"single result uses the space of the hidden thumbnails for difficulties")
	var back := InputEventKey.new()
	back.keycode = KEY_LEFT
	back.alt_pressed = true
	back.pressed = true
	root.push_input(back, true)
	_check(not pane.get_node("%Details").visible and card.has_focus() and feed.offset == 41 and
		list.get_node("%Number").text == "2", "Alt + Left returns to the same page without querying again")
	_click(list.get_node("%Prev"))
	feed.ThumbnailReady.emit(0, sample[0].art)
	_check(feed.offset == 0 and card.art() == null, "discard stale thumbnail while loading")
	feed.Results.emit(sample, 41, "")
	_check(card.art() == sample[0].art and list.get_node("%Prev").disabled, "return to first page")
	_click(list.get_node("%Next"))
	feed.Results.emit([], -1, "network")
	await process_frame
	_click(list.get_node("%Recover"))
	_check(feed.offset == 41 and list.get_node("%Message").text == "download.loading", "retry same page after error")
	feed.Results.emit([], 82, "")
	await process_frame
	_click(list.get_node("%Recover"))
	_check(feed.offset == 82, "continue after empty page")
	feed.Results.emit(sample, -1, "")

func _wheel(scroll: ScrollContainer, direction: MouseButton, factor := 1.0) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = direction
	event.position = scroll.get_global_rect().get_center()
	event.pressed = true
	event.factor = factor
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _scroll_cards(scroll: ScrollContainer) -> void:
	var surface := scroll.get_node("Gutter")
	var motion: bool = surface.motion
	surface.motion = true
	scroll.scroll_vertical = 0
	_wheel(scroll, MOUSE_BUTTON_WHEEL_DOWN)
	_check(scroll.scroll_vertical == 0 and surface.is_processing(), "wheel avoids a direct jump")
	surface._process(0.016)
	var first := scroll.scroll_vertical
	_check(first > 0 and first < scroll.size.y / 8, "intermediate scroll position")
	_wheel(scroll, MOUSE_BUTTON_WHEEL_DOWN, 0.5)
	surface._process(0.016)
	var second := scroll.scroll_vertical
	_wheel(scroll, MOUSE_BUTTON_WHEEL_UP)
	surface._process(0.016)
	_check(second > first and scroll.scroll_vertical < second, "immediate direction reversal")
	scroll.scroll_vertical = 0
	_check(not surface.is_processing(), "manual position cancels travel")
	surface.motion = motion

func _resize_grid(rows: GridContainer, scroll: ScrollContainer) -> void:
	var previous := root.size
	var first := rows.get_child(0)
	for entry in [[2560, 1440, 3], [1920, 1080, 3], [1698, 956, 3], [1280, 720, 2], [1152, 648, 2]]:
		root.size = Vector2i(entry[0], entry[1])
		await process_frame
		await process_frame
		_check(rows.columns == entry[2] and rows.get_child(0) == first, "resize and reuse at %d" % entry[0])
		_check(scroll.size.x >= root.get_visible_rect().size.x * 0.94, "use the window width at %d" % entry[0])
		_check(first.get_node("Text").size.y <= first.size.y, "labels fit at %d" % entry[0])
		_check_footer(first)
		print("Resize: ", root.size, ", ", rows.columns, " columns, card ", first.size)
		if entry[0] == 1280:
			var anchor := rows.get_child(6) as Control
			_check(scroll.get_global_rect().encloses(anchor.get_global_rect()), "scroll follows work across reflow")
			scroll.scroll_vertical = 0
			await process_frame
		if "--sizes" in OS.get_cmdline_user_args():
			await _capture("width-%d" % entry[0])
		if entry[0] == 1698:
			scroll.scroll_vertical = int(rows.get_child(6).position.y)
			await process_frame
	root.size = previous
	await process_frame
	await process_frame

func _check_footer(card: Control) -> void:
	var stats: Rect2 = card.get_node("Stats").get_rect()
	var action: Rect2 = card.get_node("Fetch").get_rect()
	_check(card.get_rect().size == action.end and stats.end.x <= action.position.x and
		stats.has_point(Vector2(stats.get_center().x, action.get_center().y)), "quick action beside footer data")
	_check(action.size.x >= 44 and action.size.y >= 44, "keep the quick action easy to tap")

func _density(list: Node, rows: GridContainer, scroll: ScrollContainer) -> void:
	var first := rows.get_child(0) as Control
	var height := first.size.y
	var anchor := rows.get_child(6) as Control
	scroll.scroll_vertical = int(anchor.position.y)
	await process_frame
	_click(list.get_node("%Density/Compact"))
	await process_frame
	await process_frame
	var columns := 4 if root.size.x >= 1920 else 3
	_check(rows.columns == columns and first.size.y < height and first == rows.get_child(0),
		"compact layout reuses cards")
	_check_footer(first)
	_check(not first.get_node("Text/Meta").visible and first.get_node("Stats/Summary").visible and
		first.get_node("Text").size.y <= first.size.y, "compact keeps chart rating without crowding the title")
	_check(scroll.get_global_rect().encloses(anchor.get_global_rect()), "density switch retains visible work")
	_click(list.get_node("%Density/Detailed"))
	await process_frame
	await process_frame
	_check(first.size.y == height and first.get_node("Text/Meta").visible and
		first.get_node("Stats/Timing/Duration").text == "2:54" and first.get_node("Stats/Timing/BPM").text == "124" and
		first.get_node("Stats/Status").text == "Ranked", "detailed view restores credit, duration and status")
	scroll.scroll_vertical = 0
	await process_frame

func _query_rules(filters: Node, rows: GridContainer) -> void:
	var query: LineEdit = filters.query
	var trigger := filters.get_node("%Rules")
	_click(trigger)
	await process_frame
	var menu := trigger.get_node("Sheet") as PopupPanel
	var first := trigger.get_node("%Items").get_child(0) as Button
	_check(menu.visible and first.get_node("Example").text == 'title="Blue Signal"' and first.has_focus(),
		"discover search rules and focus the first condition")
	_check(menu.size.y < 800, "search rules shrink to fit on first open")
	for code in [KEY_DOWN, KEY_UP, KEY_ENTER]:
		for pressed in [true, false]:
			var event := InputEventKey.new()
			event.keycode = code
			event.pressed = pressed
			menu.push_input(event)
		if code == KEY_DOWN:
			_check(trigger.get_node("%Items").get_child(1).has_focus(), "step between rule examples")
	await process_frame
	await process_frame
	_check(query.has_focus() and query.get_selected_text() == "Blue Signal" and
		rows.get_child(0).get_node("Text/Title").text == "Blue Signal" and not rows.get_child(1).visible,
		"choose a condition and edit just its value")
	_submit(query, "diff=Hard|Insane tag=streams source=anime stars>=4")
	_check(rows.get_child(0).visible and rows.get_child(0).get_node("Text/Title").text == "Blue Signal" and
		not rows.get_child(1).visible, "rule examples match a non-default difficulty")
	_submit(query, '艺人="YOKKO Originals" title=Blue|Waterfall -Waterfall ln>=10% length<3:00')
	_check(rows.get_child(0).get_node("Text/Title").text == "Blue Signal" and not rows.get_child(1).visible,
		"multiple rules, time, LN and exclusion on one row")
	_click(filters.get_node("%Modes").get_child(1))
	_check(query.text.contains('艺人="YOKKO Originals"') and query.text.contains("ln>=10") and
		query.text.contains("key=4"), "changing keys preserves custom conditions")
	_submit(query, "installed=yes")
	var installed := filters.get_node("%HideInstalled") as Button
	_check(installed.button_pressed and installed.text == "download.only_installed" and
		not rows.get_child(1).visible, "show only downloaded packages")
	_click(installed)
	_check(query.text.is_empty() and rows.get_child(1).visible, "release downloaded-only filter")

func _controls(filters: Node, list: Node, rows: GridContainer) -> void:
	await _query_rules(filters, rows)
	var query: LineEdit = filters.query
	var keys := filters.get_node("%Modes")
	var slider := filters.get_node("%Range")
	var category := filters.get_node("%Category")
	_check(keys.get_child(0).text == "All" and not category.get_child(1).can_auto_translate() and
		category.get_child(1).text == "Ranked" and category.get_child(3).text == "Qualified" and
		filters.get_node("%Caption").text == "Stars" and query.can_auto_translate(),
		"quick choices stay English without changing the search field language")
	var width: float = slider.size.x
	var right: float = category.get_child(5).position.x
	_check(width >= 330 and width <= 460 and filters.get_node("Quick").size.x <= filters.size.x,
		"difficulty strip fits beside the status buttons")
	_check(slider.is_visible_in_tree() and filters.get_node("%Category").is_visible_in_tree() and
		not filters.get_node("%Tempo").is_visible_in_tree(), "keys, status and stars visible without extra ranges")
	_click(filters.get_node("%Rating"))
	await process_frame
	_check(filters.get_node("%Category").get_child(1).button_pressed and
		rows.get_child(2).get_node("Text/Title").text == "Night Tide", "default preview is ranked")
	_click(filters.get_node("%Category").get_child(0))
	_check(query.text == "status=all" and rows.get_child(2).get_node("Text/Title").text == "Paper Satellites" and
		rows.get_child(2).get_node("Stats/Status").text == "Qualified" and
		filters.get_node("%Rating").text == "download.filters",
		"all statuses includes unranked works")
	_submit(query, "Yokko key=4 stars>=3 stars<5")
	_check(keys.get_child(1).button_pressed and filters.get_node("%Minimum").text == "3" and
		filters.get_node("%Maximum").text == "4.99", "text updates key and star controls")
	_check(rows.get_child(0).get_node("Text/Title").text == "Blue Signal" and
		rows.get_child(1).get_node("Text/Title").text == "Aurora" and not rows.get_child(2).visible,
		"combined search includes later matching difficulties in preview")
	_click(keys.get_child(2))
	_check(query.text == "Yokko key=7 stars=3-4.99", "changing key preserves text")
	_click(filters.get_node("%Rating"))
	await process_frame
	_check(category.get_child(5).position.x == right, "changing the selected status keeps its neighbours still")
	_drag(slider, 4.0, 5.0, query)
	_check(query.text == "Yokko key=7 stars=4-5.99", "move an interval and preserve decimal width")
	_drag(slider, 5.99, 7.5, query, 8.0)
	_check(query.text == "Yokko key=7 stars=4-7.5", "drag upper handle")
	_drag(slider, 4, 3.2, query, -8.0)
	_check(query.text == "Yokko key=7 stars=3.2-7.5", "drag lower handle")
	_touch(slider, 3.2, 2.8, false)
	_check(query.text == "Yokko key=7 stars=2.8-7.5", "touch changes lower bound")
	_touch(slider, 7.5, 5.0, true)
	_check(query.text == "Yokko key=7 stars=2.8-7.5" and filters.get_node("%Maximum").text == "7.5",
		"canceled touch restores both the query and the displayed bounds")
	_submit(query, "Yokko key=7 stars=3-4")
	_drag(slider, 3.5, 4.5, query)
	_check(query.text == "Yokko key=7 stars=4-5", "drag a narrow one-star interval from its centre")
	_click(filters.get_node("%ClearRating"))
	_check(query.text == "Yokko key=7", "clear rating only")
	_click(filters.get_node("%Range"), Vector2(0.3, 0.3))
	_check(query.text.contains("stars>="), "slider changes lower bound")
	var high: LineEdit = filters.get_node("%Maximum")
	high.grab_focus()
	_submit(high, "5.25")
	_check(query.text.contains("key=7 stars>=") and query.text.ends_with("5.25"), "commit exact upper bound")
	_click(filters.get_node("%Reset"))
	_check(query.text == "Yokko" and keys.get_child(0).button_pressed, "reset preserves keywords")
	_click(filters.get_node("%Rating"))
	await process_frame
	_click(filters.get_node("%Category").get_child(2))
	_check(query.text == "Yokko status=loved", "status tab preserves words")
	for field in [["%Tempo/Lower", "150"], ["%Length/Upper", "180"], ["%Notes/Lower", "870"]]:
		var entry: LineEdit = filters.get_node(field[0])
		entry.grab_focus()
		_submit(entry, field[1])
	_click(filters.get_node("%HideInstalled"))
	_click(keys.get_child(1))
	await process_frame
	await _capture("advanced")
	_check(query.text == "Yokko key=4 status=loved bpm>=150 length<=180 notes>=870 installed=no" and
		rows.get_child(0).get_node("Text/Title").text == "Afterlight" and not rows.get_child(1).visible,
		"compose numeric, category, installation and key filters")
	_click(filters.get_node("%Reset"))
	_check(query.text == "Yokko" and not filters.hiding_installed() and
		filters.get_node("%Tempo/Lower").text == "", "clear extended filters")
	_press(KEY_ESCAPE)
	_check(not filters.get_node("%Tray").visible and filters.is_visible_in_tree(), "escape collapses filters first")
	var picker := filters.get_node("%ManiaKeys")
	_submit(query, "stars>=1")
	_click(picker)
	await process_frame
	var grid := picker.get_node("%Grid")
	var sheet := picker.get_node("Sheet") as PopupPanel
	_check(sheet.visible and sheet.size.y < 340 and grid.get_child_count() == 20, "all mania key counts fit")
	var nine := grid.get_child(8) as Button
	_click_at(Vector2(sheet.position) + nine.get_global_rect().get_center())
	await process_frame
	_check(not sheet.visible and query.text == "key=9 stars>=1" and picker.text == "9K" and
		slider.ceiling() == 10 and rows.get_child(0).get_node("Stats/Keys").text == "9K",
		"pick 9K and keep osu! stars")
	_submit(query, "20K")
	_check(picker.text == "20K" and grid.get_child(19).button_pressed and
		rows.get_child(0).get_node("Stats/Keys").text == "20K", "20K text and choice agree")
	_click(keys.get_child(0))
	_check(query.text == "" and picker.text == "More", "clear extra key filter")
	_submit(query, "key=21")
	_check(list.get_node("%Message").text == "download.osu_keys", "invalid filter feedback")
	await process_frame
	_click(list.get_node("%Recover"))
	_check(query.text == "" and list.get_node("%List").visible, "clear invalid filter in place")
	_submit(query, "waterfall")
	_check(rows.get_child(0).get_node("Text/Title").text == "Waterfall" and not rows.get_child(1).visible, "card reuse")
	_submit(query, "no-match")
	_check(list.get_node("%Message").visible and not list.get_node("%List").visible, "no results")
	await process_frame
	await _capture("empty")
	_click(list.get_node("%Recover"))
	_check(query.has_focus() and query.has_selection(), "correct search without retyping")

func _wait_for_art(rows: GridContainer, target: int) -> void:
	var timeout := Time.get_ticks_msec() + (10000 if "--art" in OS.get_cmdline_user_args() else 3800)
	var seen := 0
	while Time.get_ticks_msec() < timeout:
		seen = 0
		for card in rows.get_children():
			if card.visible and card.art() != null:
				seen += 1
		if seen >= target:
			break
		await process_frame
	print("Catalog thumbnails: ", seen, " / ", target)

func _catalog_filter(filters: Node, client: Node, rows: GridContainer, bms: bool) -> void:
	var text := "key=7 level=6-10" if bms else "key=4 stars>=3 stars<5"
	var extended := "--extended" in OS.get_cmdline_user_args()
	if extended:
		text += " ext=bme" if bms else " status=loved length<=300"
		text += " bpm=100-240 notes>=200 installed=no"
	_click(filters.get_node("%Modes").get_child(1))
	_submit(filters.query, text)
	var result: Array = await client.Results
	print("Filter ", text, " returned ", result[0].size(), " works")
	_check(result[2] == "" and result[0].size() > 0, "filtered directory " + result[2])
	for item: Dictionary in result[0]:
		_check(not item.maps.is_empty(), "difficulty metadata")
		if extended:
			_check(not item.installed, "only new works")
		for map: Dictionary in item.maps:
			_check((map.keys == 7 and map.rating >= 6 and map.rating <= 10) if bms else
				(map.keys == 4 and map.rating >= 3 and map.rating < 5), "same difficulty")
			if extended:
				_check(map.bpm >= 100 and map.bpm <= 240 and map.notes >= 200 and
					(bms or (map.seconds > 0 and map.seconds <= 300)), "extended metric bounds")
	if not bms:
		await _wait_for_art(rows, result[0].size())
	await _capture("bms-range" if bms else "osu-range")
	_click(filters.get_node("%Rating"))
	await process_frame
	await process_frame
	_check(filters.get_combined_minimum_size().x <= filters.size.x and
		filters.get_global_rect().end.x <= root.get_visible_rect().end.x, "filter bar fits the viewport")
	if rows.get_child_count() and rows.get_child(0).visible:
		var first := rows.get_child(0) as Control
		_check(first.get_node("Text").size.y <= first.size.y, "text fits with filters expanded")
	await _capture("level" if bms else "stars")
	_click(filters.get_node("%Rating"))

func _quick_action(card: BaseButton, query: LineEdit, offline: TransferFixture) -> void:
	var action := card.get_node("Fetch") as BaseButton
	_hover(query)
	await process_frame
	if not card._touch:
		_check(action.modulate.a == 0 and action.mouse_filter == Control.MOUSE_FILTER_IGNORE, "idle card has no hidden hit target")
	var title_rect: Rect2 = card.get_node("Text/Title").get_global_rect()
	_check(not title_rect.intersects(action.get_global_rect()), "full-width title clears the quick action")
	_hover(card)
	await process_frame
	_check(action.modulate.a == 1, "hover shows quick action")
	_hover(action)
	await process_frame
	_check(action.modulate.a == 1 and action.is_hovered(), "pointer can move onto download")
	if offline:
		_check(action.get_tooltip().is_empty() and action.atr(action.accessibility_name) == tr("download.get"),
			"label download for screen readers without a popup over the cards")
	_check(title_rect == card.get_node("Text/Title").get_global_rect(), "hover keeps text in place")
	await _capture("hover")
	if offline:
		_click(action)
		_check(offline.chosen == Vector2i(1, -1), "hover download uses the right card")
		offline.ClearTransfers()
	query.grab_focus()
	_hover(query)
	await process_frame
	if not card._touch:
		_check(action.modulate.a == 0, "leave hides action")
	card.grab_focus()
	_check(action.modulate.a == 1, "keyboard reveals action")
	query.grab_focus()
	if not card._touch:
		action.grab_focus(true)
		await process_frame
		_check(action.modulate.a == 0, "mouse focus does not leave an icon behind")
		query.grab_focus()

func _queue_checks(pane: Node, offline: TransferFixture) -> void:
	var transfer := pane.get_node("%Transfer")
	var query: LineEdit = pane.get_node("%Filters").query
	var grid := pane.get_node("%Catalog")
	var rows := grid.get_node("%Rows")
	var details := pane.get_node("%Details")
	_check(not transfer.get_global_rect().intersects(query.get_global_rect()) and
		not transfer.get_global_rect().intersects(pane.get_node("%Browse").get_global_rect()), "queue fits navigation")
	_check(rows.get_child(1).get_node("Fetch").disabled, "cannot double queue")
	_click(rows.get_child(2))
	await process_frame
	_check(details.get_node("%Fetch").caption == "download.enqueue", "add another chart from details")
	_click(details.get_node("%Fetch"))
	_check(details.get_node("%Fetch").caption == "download.queued", "waiting state")
	_press(KEY_ESCAPE)
	_submit(query, "Waterfall")
	await process_frame
	_check(rows.get_child(0).get_node("Fetch").disabled, "active chart followed across new search")
	_submit(query, "Night Tide")
	await process_frame
	await _capture("transfer-list")
	_click(transfer.get_node("%Open"))
	await process_frame
	var popup := transfer.get_node("Queue")
	_check(popup.visible and popup.get_node("%Rows").get_child_count() == 2, "open queue with both jobs")
	var active := popup.get_node("%Rows").get_child(0)
	_check(active.get_node("Cover")._art != null and active.get_node("%Meter").value == 50 and
		not popup.get_node("%Rows").get_child(1).get_node("%Meter").visible,
		"queue keeps the previous search cover, only the active row has progress")
	offline.Progressed.emit(786432, 1048576, false, "Sayobot")
	_check(active == popup.get_node("%Rows").get_child(0) and active.get_node("%Meter").value == 75,
		"queue reflects progress without recreating rows")
	await _capture("queue")
	var following := popup.get_node("%Rows").get_child(1)
	following.get_node("Remove").grab_focus(true)
	offline.finish()
	await process_frame
	_check(transfer.active() and rows.get_child(0).get_node("Fetch").glyph != "check" and
		transfer.get_node("%Title").text == "Night Tide", "advance without marking reused slot")
	_check(popup.get_node("%Rows").get_child_count() == 1 and
		popup.get_node("%Rows").get_child(0) == following and following.get_node("Remove").has_focus(),
		"queue retains the focused job when the first download finishes")
	_check(popup.get_node("%Rows").get_child(0).get_node("Cover")._art == null and
		popup.get_node("%Rows").get_child(0).get_node("%Meter").value == 50,
		"next job has its own progress and no stale artwork")
	offline.finish()
	_check(not popup.visible and rows.get_child(0).get_node("Fetch").glyph == "check", "completion follows stable key")
	_submit(query, "Waterfall installed=no")
	await process_frame
	_click(rows.get_child(0))
	await process_frame
	_click(details.get_node("%Fetch"))
	offline.finish()
	_press(KEY_ESCAPE)
	await process_frame
	_check(not grid.get_node("%List").visible and grid.get_node("%Recover").has_focus(),
		"last visible item completed with hide installed")
	_submit(query, "")
	await process_frame
	offline.Install(1, -1)
	offline.Install(2, -1)
	_press(KEY_ESCAPE)
	await process_frame
	_check(popup.visible, "Escape opens management for multiple jobs")
	popup.get_node("%Rows").get_child(1).get_node("Remove").pressed.emit()
	_check(popup.get_node("%Rows").get_child_count() == 1 and transfer.active(), "remove a queued item")
	popup.hide()
	await process_frame
	_press(KEY_ESCAPE)
	_check(not transfer.active(), "Escape cancels a single active job")

func _choose_game(games: MenuButton, game: String) -> void:
	var menu := games.get_popup()
	for index in menu.item_count:
		if menu.get_item_metadata(index) == game:
			menu.index_pressed.emit(index)
			return
	_check(false, "missing game " + game)

func _games(games: MenuButton, filters: Node, list: Node, rows: GridContainer, client: Node) -> void:
	for game: String in ["Quaver", "Etterna"]:
		var pack := game == "Etterna"
		_choose_game(games, game)
		if client:
			var result: Array = await client.Results
			print(game, " results ", result[0].size(), " ", result[2])
			_check(result[2] == "" and not result[0].is_empty(), game + " catalog")
			_check(result[0].any(func(item: Dictionary) -> bool: return not item.file.is_empty() and not item.mirrored),
				game + " exposes a package independent of osu! mirror selection")
			await _wait_for_art(rows, mini(18, result[0].size()))
		await process_frame
		await process_frame
		_check(games.game == game and list.get_node("%List").visible, game + " results")
		_check(filters.get_node("%Range").ceiling() == 40, "game-specific difficulty scale")
		_check(filters.get_node("%HideInstalled").is_visible_in_tree(), "hide installed in quick filters")
		var first := rows.get_child(0)
		_check(first.get_node("Stats/Summary").text.contains("MSD" if pack else "DR"), "display rating units")
		await _capture(game.to_lower())
		if not client:
			_submit(filters.query, "msd=10-22" if pack else "key=4 dr=10-22")
			_check(filters.get_node("%Minimum").text == "10" and first.visible, "game filter")
			if pack:
				_click(filters.get_node("%HideInstalled"))
				_check(filters.query.text == "msd=10-22 installed=no", "pack hide installed")
	await _more_games(games, filters, list, rows, client)
	_choose_game(games, "Malody")
	await process_frame
	_check(not filters.get_node("Quick").visible and not filters.get_node("%Rules").visible and
		list.get_node("%Message").text == "download.malody_link",
		"Malody direct link guidance")
	if client:
		for extension in ["mcz", "qp", "smzip"]:
			_submit(filters.query, "https://example.org/pack." + extension)
			var resolved: Array = await client.Results
			var expected: String = {"mcz": "Malody", "qp": "Quaver", "smzip": "Etterna"}[extension]
			_check(resolved[0].size() == 1 and games.game == expected, "auto-detect " + extension)
	else:
		_choose_game(games, "Quaver")
		_check(filters.query.text == "key=4 dr=10-22", "per-game draft")

func _browser_checks(pane: Node, card: Node, offline: TransferFixture) -> void:
	var detail := pane.get_node("%Details")
	var transfer := pane.get_node("%Transfer")
	await process_frame
	_check(card.get_node("Fetch").glyph == "external", "Quaver card signals a browser visit")
	_click(card)
	await process_frame
	var action := detail.get_node("%Fetch")
	var note := detail.get_node("%Status")
	_check(action.caption == "download.browser" and note.is_visible_in_tree() and
		note.text == "download.browser_note", "browser instructions before leaving the game")
	_click(action)
	await process_frame
	_check(transfer.active() and transfer.get_node("%Status").text == tr("download.browser_wait"),
		"browser wait distinct from a direct transfer")
	offline.Progressed.emit(0, 0, true, "")
	_check(transfer.get_node("%Status").text == tr("download.checking"), "browser package import status")
	offline.finish()
	_check(action.caption == "download.select" and not note.visible and card.get_node("Fetch").glyph == "check",
		"installed state replaces the browser action in both views")
	_press(KEY_ESCAPE)

func _more_games(games: MenuButton, filters: Node, list: Node, rows: GridContainer, client: Node) -> void:
	for game: String in ["Pms", "StepMania"]:
		_choose_game(games, game)
		if client:
			var result: Array = await client.Results
			_check(result[2] == "" and not result[0].is_empty(), game + " live directory")
		await process_frame
		await process_frame
		_check(games.game == game and list.get_node("%List").visible and
			not list.mirror_picker.is_visible_in_tree(), game + " listing with its own controls")
		var first := rows.get_child(0)
		if game == "Pms":
			_check(first.get_node("Stats/Keys").text == "9K" and
				first.get_node("Stats/Summary").text.begins_with("Lv.") and
				filters.get_node("%Range").ceiling() == 50 and not filters.get_node("%Modes").is_visible_in_tree(),
				"nine-button level scale and fixed key count")
			if not client:
				_submit(filters.query, "level=20-42")
				_click(filters.get_node("%Category").get_child(1))
				_check(filters.query.text == "level=20-42 ext=pms" and first.visible, "PMS file and level filters")
		else:
			_check(not filters.get_node("%Range").is_visible_in_tree() and first.get_node("Stats/Summary").text.contains("iB"),
				"StepMania shows package sizes without a fabricated rating")
			if not client:
				var large := rows.get_child(2)
				_check(large.get_node("Stats/Summary").text.begins_with(large.tr("download.web_only")) and
					large.get_node("Fetch").glyph == "external", "oversized packs have a visible source-only action")
				for kind in ["itg", "ddr"]:
					_click(filters.get_node("%Category").get_child(2 if kind == "itg" else 3))
					_check(filters.query.text == "type=" + kind and first.get_node("Text/Artist").text.contains(kind.to_upper()),
						"StepMania category " + kind)
				_click(filters.get_node("%HideInstalled"))
				_check(filters.query.text == "type=ddr installed=no", "pack type composes with hide installed")
		await _capture(game.to_lower())
	if not client:
		_choose_game(games, "Pms")
		_check(filters.query.text == "level=20-42 ext=pms", "PMS draft independent from BMS and StepMania")
		games.show_popup()
		await process_frame
		var menu := games.get_popup()
		var focused := menu.get_focused_item()
		_check(focused >= 0 and menu.get_item_metadata(focused) == "Pms", "reopen at the current game")
		menu.hide()

func _pick_mirror(button: MenuButton, index: int, capture := "") -> void:
	_click(button)
	await process_frame
	var menu := button.get_popup()
	_check(menu.visible and menu.item_count == 6, "automatic plus five osu! mirrors")
	if button.open_up:
		_check(menu.position.y + menu.size.y <= button.get_screen_position().y, "detail mirror menu opens above the button")
	else:
		_check(menu.position.y >= button.get_screen_position().y + button.size.y - 1, "toolbar mirror menu opens below the button")
	if capture:
		await _capture(capture)
	if index == 2:
		var y := 10.0 + (menu.size.y - 20.0) * (index + 0.5) / menu.item_count
		_click_at(Vector2(menu.position) + Vector2(menu.size.x * 0.5, y))
	else:
		menu.set_focused_item(index)
		_press(KEY_ENTER)
	await process_frame
	_check(not menu.visible and menu.is_item_checked(index), "select mirror and close menu")

func _packs(pane: Node, client: Node, offline: TransferFixture) -> void:
	var tabs := pane.get_node("%Browse")
	var filters := pane.get_node("%Filters")
	var grid := pane.get_node("%Catalog")
	var list: ScrollContainer = grid.get_node("%List")
	var rows: GridContainer = grid.get_node("%Rows")
	var details := pane.get_node("%Details")
	if not client:
		_submit(filters.query, "key=7")
	_click(tabs.get_child(1))
	if client:
		var page: Array = await client.Results
		print("osu!mania packs: ", page[0].size(), " / ", page[2])
		_check(page[0].size() == 32 and page[1] > 0 and page[2].is_empty(), "live pack index")
		if page[0].is_empty():
			return
	await process_frame
	await process_frame
	_check(tabs.get_child(1).button_pressed and filters.query.text == "" and not grid.mirror_picker.visible and
		not filters.get_node("%Range").is_visible_in_tree() and filters.get_node("%HideInstalled").is_visible_in_tree(), "pack controls")
	if not client:
		var pack := rows.get_child(0)
		_check(pack.get_node("Text/Meta/Credit").text == "YOKKO" and
			pack.get_node("Stats/Summary").text == "2026-04-28", "pack author and date appear separately")
	await _capture("packs")
	list.scroll_vertical = 100
	await process_frame
	var position := list.scroll_vertical
	var item := rows.get_child(rows.columns * 2)
	_click(item)
	if not details.visible:
		_check(false, "clicking the pack must open details")
		return
	if client:
		var contents: Array = await client.ContentsReady
		print("Contents: ", contents[1].size(), " / ", contents[2])
		_check(contents[1].size() > 0 and contents[2] == "", "live track list")
		if contents[1].is_empty():
			return
	await process_frame
	await process_frame
	_check(details.visible and not grid.is_visible_in_tree() and details.get_node("%Tracks").visible and
		details.get_node("%Fetch").caption == "download.get_pack" and not details.mirror_picker.visible, "pack details and action")
	_check(not details.get_node("%Balance").visible, "pack excludes chart note mix")
	if client and "--art" in OS.get_cmdline_user_args():
		var until := Time.get_ticks_msec() + 2800
		while Time.get_ticks_msec() < until and details.get_node("%PackArt")._covers.has(null):
			await process_frame
	await _capture("pack-detail")
	var tracks: ScrollContainer = details.get_node("%List")
	tracks.scroll_vertical = 240
	await process_frame
	_check(tracks.scroll_vertical > 0 and list.scroll_vertical == position, "independent track scroll")
	var before := tracks.scroll_vertical
	var song := pane.get_node("%Song")
	_click(tracks, Vector2(0.4, 0.29))
	if client:
		var result: Array = await client.TrackReady
		print("Pack song: ", result[2] if result[2] else result[1].title)
	await process_frame
	await process_frame
	_check(song.visible and not details.visible and song.get_node("%Options").get_child_count() > 0,
		"pack to individual difficulty list")
	if song.visible:
		if client and "--art" in OS.get_cmdline_user_args():
			var until := Time.get_ticks_msec() + 2200
			while Time.get_ticks_msec() < until and not song.get_node("%Enlarge").visible:
				await process_frame
		await _capture("pack-song")
		var track_nav := song.get_node("%Related")
		_check(track_nav.get_node("Pack").is_visible_in_tree(), "song links back to pack")
		if not client:
			var previous: String = song.get_node("%Title").text
			_press(KEY_RIGHT)
			await process_frame
			_check(song.visible and song.get_node("%Title").text != previous, "next song in pack")
			_click(track_nav.get_node("Previous"))
			await process_frame
			_check(song.get_node("%Title").text == previous, "previous song in pack")
		if client:
			_press(KEY_ESCAPE)
		else:
			_click(track_nav.get_node("Pack"))
		await process_frame
		_check(not song.visible and details.visible and tracks.scroll_vertical == before, "return to pack track")
	_click(details.get_node("%Close"))
	await process_frame
	_check(grid.is_visible_in_tree() and item.has_focus() and list.scroll_vertical == position and
		tabs.get_child(1).button_pressed, "back button restores pack and scroll")
	if client:
		return
	_click(item)
	await process_frame
	_click(tracks, Vector2(0.3, 0.12))
	await process_frame
	_check(song.visible, "reopen an individual song")
	if song.visible:
		_click(song.get_node("%Fetch"))
		_check(not details.visible and song.visible and offline.chosen == Vector2i(32, 0), "transfer individual song in place")
		offline.finish()
		_check(song.get_node("%Fetch").caption == "download.select", "pack song completion updates its own action")
		_check(item.get_node("Fetch").glyph == "download", "single does not mark the whole pack")
		_press(KEY_ESCAPE)
	await process_frame
	_click(details.get_node("%Fetch"))
	_check(offline.chosen == Vector2i(item.get_index(), -1) and details.visible, "whole pack action")
	offline.finish()
	_check(item.get_node("Fetch").glyph == "check", "whole pack installed")
	_press(KEY_ESCAPE)
	_submit(filters.query, "SM375")
	_check(rows.get_child(0).visible and not rows.get_child(1).visible, "exact pack tag")
	_click(tabs.get_child(0))
	await process_frame
	_check(filters.query.text == "key=7" and grid.mirror_picker.visible, "independent tab queries")
	_submit(filters.query, "")
	await process_frame

func _browse_details(view: Node) -> void:
	var strip := view.get_node("%Related")
	_check(strip.visible and view.index == 0, "first chart in current page")
	var banner := view.get_node("%Banner") as Control
	var list := view.get_node("%List") as ScrollContainer
	var stats := view.get_node("%Stats") as Control
	_check(is_equal_approx(banner.size.x, view.size.x) and banner.get_global_rect().end.y <= list.global_position.y,
		"wide artwork above difficulty list")
	_check(list.get_global_rect().end.x <= stats.global_position.x and
		list.get_global_rect().end.y <= view.get_node("Footer").global_position.y,
		"stats and thumbnails stay outside scroll area")
	for metric: Label in stats.get_children():
		_check(metric.size.y >= metric.get_line_height() + 30, "room for caption above metric")
	_click(view.get_node("%Enlarge"))
	await process_frame
	_check(view.get_node("Viewer").visible and view.get_node("Viewer/Cover").texture != null, "full cover")
	await _capture("cover")
	_press(KEY_ESCAPE)
	_check(view.visible and not view.get_node("Viewer").visible, "cover back does not dismiss details")
	_press(KEY_RIGHT)
	await process_frame
	_check(view.index == 1 and view.get_node("%Title").text == "Waterfall", "next chart without leaving details")
	_press(KEY_DOWN)
	await process_frame
	_check(view.get_node("%Options").get_child(1).button_pressed, "keyboard selects next difficulty")
	_check(view.get_node("%Selection").text.contains("Normal") and view.get_node("%Selection").text.contains("7K"),
		"stats caption follows keyboard selection")
	_click(strip.get_node("Tiles").get_child(2))
	await process_frame
	_check(view.index == 2 and not view.get_node("%Enlarge").visible and
		view.get_node("%Options").get_child_count() == 1, "single difficulty without stale cover")
	await _capture("single")
	_press(KEY_LEFT)
	await process_frame
	_click(strip.get_node("Previous"))
	await process_frame
	_check(view.index == 0 and strip.get_node("Previous").disabled, "back to first chart")

func _rapid_switch() -> void:
	var pane := preload("res://pages/downloads/downloads.tscn").instantiate()
	pane.hide()
	root.add_child(pane)
	pane.open(true)
	await process_frame
	var card := pane.get_node("%Catalog").get_node("%Rows").get_child(0)
	_hover(card)
	await process_frame
	_click(card)
	var view := pane.get_node("%Details")
	_press(KEY_RIGHT)
	_press(KEY_LEFT)
	_press(KEY_RIGHT)
	await process_frame
	_check(view.visible and view.index == 1 and view.get_node("%Title").text == "Waterfall",
		"interrupt entrance and change covers without stale selection")
	_press(KEY_ESCAPE)
	_check(not view.visible and card.get_parent().get_child(1).has_focus(), "restore latest card while animating")
	_press(KEY_ESCAPE)
	pane.queue_free()

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(1280, 720) if "--small" in OS.get_cmdline_user_args() else Vector2i(2560, 1440)
	if "--window" in OS.get_cmdline_user_args():
		root.size = Vector2i(1698, 956)
	if "--narrow" in OS.get_cmdline_user_args():
		root.size = Vector2i(1152, 648)
	TranslationServer.set_locale("en" if "--english" in OS.get_cmdline_user_args() else "zh_CN")
	var live := "--catalog" in OS.get_cmdline_user_args()
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	var pane := fixture.get_node("Downloads")
	var select := fixture.get_node("Select")
	var list := pane.get_node("%Catalog")
	var filters := pane.get_node("%Filters")
	var details := pane.get_node("%Details")
	var games := pane.get_node("%Games")
	var transfer := pane.get_node("%Transfer")
	var query: LineEdit = filters.query
	var rows: GridContainer = list.get_node("%Rows")
	var client: Node
	var offline: TransferFixture
	if live:
		client = load("res://app/ChartDownloader.cs").new()
		fixture.add_child(client)
		pane.bind(client)
	else:
		offline = TransferFixture.new(pane)
		fixture.add_child(offline)
		transfer.bind(offline)
		pane.bind_mirrors(offline)
	select._set_motion(false, false)
	await process_frame
	var button := select.get_node("Surface/Bars/Header/Downloads") as BaseButton
	_check(button.is_visible_in_tree() and button.glyph == "download" and button.caption.is_empty()
			and button.accessibility_name == tr("download.title"), "icon-only header entry")
	_click(button)
	_check(pane.visible and not select.can_process(), "opens above selection")
	if live:
		var page: Array = await client.Results
		if DisplayServer.get_name() != "headless" or not "--packs" in OS.get_cmdline_user_args():
			await _wait_for_art(rows, mini(24, page[0].size()))
	_check(list.get_node("%List").visible and rows.get_child_count() > 0, "osu! results " + list.get_node("%Message").text)
	await process_frame
	await _capture("osu")
	if rows.get_child_count() > 0:
		var first := rows.get_child(0)
		var columns := 3 if root.size.x >= 1440 else 2
		_check(not filters.get_node("%Tray").visible and rows.columns == columns, "detailed browser")
		if not live:
			_check(rows.get_child_count() == 32, "full offline page")
		var scroll: ScrollContainer = list.get_node("%List")
		print("Browser: ", root.size, " / ", rows.columns, " columns, ", rows.get_child_count(),
			" cards, content ", rows.size.y, ", viewport ", scroll.size.y)
		_check(query.size.x > pane.size.x * 0.5 and query.global_position.y > games.global_position.y,
			"wide search below navigation")
		_check(first.size.y >= 128 and first.get_node("Text/Title").get_global_rect().end.x <=
			first.get_node("Sleeve").global_position.x + 1, "separate artwork and copy")
		if not live:
			_scroll_cards(scroll)
			await _density(list, rows, scroll)
		if not live or "--sizes" in OS.get_cmdline_user_args():
			await _resize_grid(rows, scroll)
		if rows.get_child_count() > 1:
			await _quick_action(rows.get_child(1), query, offline)
		var footer: MenuButton = list.mirror_picker
		var selected: int = client.MirrorNames().find(client.GetMirror()) + 1 if live else 0
		_check(footer.is_visible_in_tree() and footer.get_popup().is_item_checked(selected), "mirror choice outside details")
		if live:
			_click(footer)
			await process_frame
			await _capture("mirror-menu")
			footer.get_popup().hide()
			await process_frame
		else:
			await _pick_mirror(footer, 2, "mirror-menu")
			_check(offline.mirror == "Beatconnect", "footer mirror selected")
		_click(games)
		await process_frame
		_check(games.get_popup().visible and games.get_popup().item_count == 7, "game switcher opens")
		await _capture("games")
		games.get_popup().hide()
		await process_frame
		_click(first)
		await process_frame
		_check(details.visible and details.get_node("%Options").get_child_count() > 0, "inspect without downloading")
		await _capture("picker")
		if not live:
			await _browse_details(details)
		elif rows.get_child_count() > 1:
			_press(KEY_RIGHT)
			await process_frame
			_check(details.index == 1, "browse live results in place")
			await _capture("neighbour")
			_press(KEY_LEFT)
			await process_frame
		_press(KEY_ESCAPE)
		_check(not details.visible and pane.visible and first.has_focus(), "close detail and restore focus")
		if not live or "--packs" in OS.get_cmdline_user_args():
			await _packs(pane, client, offline)
			if live:
				_press(KEY_ESCAPE)
				print("Download pack checks: %d errors" % errors)
				quit(1 if errors else 0)
				return
		if live and "--games" in OS.get_cmdline_user_args():
			await _games(games, filters, list, rows, client)
			_press(KEY_ESCAPE)
			print("Download catalog checks: %d errors" % errors)
			quit(1 if errors else 0)
			return
		if live and "--layout" in OS.get_cmdline_user_args():
			_click(filters.get_node("%Rating"))
			await process_frame
			await _capture("advanced")
			_press(KEY_ESCAPE)
			_press(KEY_ESCAPE)
			print("Download layout checks: %d errors" % errors)
			quit(1 if errors else 0)
			return
		if live:
			await _catalog_filter(filters, client, rows, false)
		else:
			_click(rows.get_child(1))
			await process_frame
			var mirrors := details.get_node("%Mirrors")
			_check(mirrors.is_visible_in_tree() and mirrors.get_popup().is_item_checked(2), "both selectors agree")
			var option := details.get_node("%Options").get_child(2)
			_click(option)
			_check(option.button_pressed and details.get_node("%Stats").get_child(2).text.contains("1166"), "difficulty stats")
			var balance := details.get_node("%Balance")
			_check(balance.visible and balance._holds == 351 and balance._taps == 815, "selected difficulty note mix")
			await _pick_mirror(mirrors, 3, "detail-mirrors")
			_check(offline.mirror == "Mino" and footer.get_popup().is_item_checked(3), "detail mirror updates quick download")
			await _capture("mirror")
			_click(details.get_node("%Fetch"))
			_check(transfer.active() and details.visible and mirrors.disabled and offline.chosen == Vector2i(1, 2), "selected difficulty and locked mirror")
			await process_frame
			await _capture("transfer-detail")
			_press(KEY_ESCAPE)
			await process_frame
			_check(transfer.active() and query.editable and not footer.disabled, "browse during transfer")
			var failed := offline.chosen
			offline.fail("timeout")
			await process_frame
			var retry: Button = transfer.get_node("%Retry")
			_check(retry.is_visible_in_tree() and not footer.disabled, "choose another mirror on failure")
			await _capture("retry")
			await _pick_mirror(footer, 5)
			offline.chosen = Vector2i(-1, -1)
			_click(retry)
			_check(offline.chosen == failed and transfer.active() and transfer.get_node("%Status").text.begins_with("Nerinyan"),
				"retry uses the current mirror and preserves difficulty")
			await _queue_checks(pane, offline)
			_check(not retry.visible and not transfer.active(), "cancel hides retry")
			await _pick_mirror(footer, 3)
			_click(first)
			await process_frame
			_check(not mirrors.is_visible_in_tree(), "existing work needs no mirror")
			_click(details.get_node("%Fetch"))
			_check(offline.chosen.x == 0 and offline.chosen.y >= 0 and transfer.active(), "specific difficulty")
			_check(transfer.get_node("%Meter").value == 50 and details.visible and
				transfer.get_node("%Status").text.begins_with("Mino"), "mirror and progress")
			offline.Progressed.emit(0, 0, false, "osu.direct")
			_check(transfer.get_node("%Meter").value == 0 and transfer.get_node("%Status").text.begins_with("osu.direct"),
				"switching source resets progress")
			_press(KEY_ESCAPE)
			_click(transfer.get_node("%Cancel"))
			_check(not transfer.active() and query.editable, "cancel restores search")
			await _pick_mirror(footer, 0)
			_check(offline.mirror == "", "back to automatic mirrors")
			_click(first.get_node("Fetch"))
			_check(offline.chosen == Vector2i(0, -1) and not details.visible, "quick action")
			offline.finish()
			_check(pane.get_node("%Library").caption == "download.select", "go to selection after download")
			_check(first.get_node("Fetch").glyph == "check", "installed state")
			await _controls(filters, list, rows)
			_check(not transfer.visible, "a new search reclaims the space used by the last transfer message")
	games.get_popup().index_pressed.emit(1)
	if live:
		var page: Array = await client.Results
		await _wait_for_art(rows, mini(24, page[0].size()))
	_check(not list.mirror_picker.visible, "no osu! mirror picker on BMS")
	_check(games.game == "Bms" and list.get_node("%List").visible, "BMS results " + list.get_node("%Message").text)
	await process_frame
	await _capture("bms")
	if live:
		await _catalog_filter(filters, client, rows, true)
		_submit(query, "https://example.org/fixtures/test.osz")
		var result: Array = await client.Results
		_check(result[0].size() == 1 and result[0][0].file == "example.org" and games.game == "OsuMania",
			"automatic tab switch")
		_check(rows.get_child(0).art() == null, "no stale artwork")
		_submit(query, "file:///invalid.zip")
		result = await client.Results
		_check(result[2] == "link", "unsafe URL rejected")
	else:
		_click(filters.get_node("%Modes").get_child(5))
		_click(filters.get_node("%Rating"))
		await process_frame
		_click(filters.get_node("%Category").get_child(2))
		_check(query.text == "key=14 ext=bme" and not filters.get_node("%Length").visible and
			rows.get_child(0).get_node("Stats/Keys").text == "14K", "BMS double play and file type")
		_click(filters.get_node("%Modes").get_child(3))
		_check(query.text == "key=9" and filters.get_node("%Range").ceiling() == 50 and
			rows.get_child(0).get_node("Stats/Keys").text == "9K", "switch from double play to PMS")
		_click(filters.get_node("%Category").get_child(2))
		_check(query.text == "ext=bme" and filters.get_node("%Range").ceiling() == 15, "exit PMS by file type")
		_submit(query, "key=7 level=6-10")
		_check(rows.get_child(0).get_node("Stats/Keys").text == "7K", "BMS keys and level")
		_press(KEY_ESCAPE)
		_drag(filters.get_node("%Range"), 6, 7.3, query)
		_check(query.text == "key=7 level=7-10", "BMS drag snaps to whole levels")
		games.get_popup().index_pressed.emit(0)
		_check(query.text == "no-match", "osu query retained per source")
		games.get_popup().index_pressed.emit(1)
		_check(query.text == "key=7 level=7-10", "BMS query retained per source")
		await _games(games, filters, list, rows, null)
		await _browser_checks(pane, rows.get_child(0), offline)
		games.get_popup().index_pressed.emit(1)
		await _pages(pane, list, rows)
	_press(KEY_ESCAPE)
	_check(not pane.visible and select.can_process(), "close restores selection")
	select.popups.toggle("Sources")
	select.get_node("Popovers/Sources/Downloads").pressed.emit()
	_check(not select.popups.visible and pane.visible and query.text == "", "sources menu")
	_press(KEY_ESCAPE)
	_check(select.can_process() and not pane.visible, "dismiss pending search")
	if not live:
		await _rapid_switch()
	print("Download scene checks: %d errors" % errors)
	quit(1 if errors else 0)
