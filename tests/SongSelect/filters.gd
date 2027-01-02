extends SceneTree
## Exercise the actual toolbar and popup hit areas using the offline song fixture.

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, label: String) -> void:
	if not ok:
		_errors += 1
		push_error(label)

func _click(at: Vector2) -> void:
	for down in [true, false]:
		_mouse(at, down)

func _mouse(at: Vector2, down: bool) -> void:
	var event := InputEventMouseButton.new()
	event.position = at
	event.button_index = MOUSE_BUTTON_LEFT
	event.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
	event.pressed = down
	root.push_input(event, true)

func _stars(page: Control) -> void:
	var slider: Control = page.bars.search.stars
	var reset: Button = slider.get_node("Reset")
	var query: LineEdit = page.bars.query
	var middle := slider.global_position + Vector2(0, slider.size.y * 0.5)
	_check(slider.mouse_default_cursor_shape == Control.CURSOR_POINTING_HAND
			and reset.mouse_default_cursor_shape == Control.CURSOR_ARROW, "Only the active star rail shows a hand")
	var upper_x: float = slider._center(1) - slider._travel() * 0.38
	_mouse(middle + Vector2(upper_x + 12 * slider.Face.SLOPE, -12), true)
	_check(page.navigation.star_limits == Vector2i(0, 63), "Clicking the slanted rail lines up with 6.3")
	_mouse(middle + Vector2(upper_x + 12 * slider.Face.SLOPE, 12), false)
	_check(page.navigation.star_limits == Vector2i(0, 63), "Vertical pointer motion leaves the value alone")
	_check(not page._browser.has_queued_filter(), "Releasing the handle submits the last range immediately")
	_click(reset.get_global_rect().get_center())
	_check(not page._browser.has_queued_filter() and page._count == 9, "Reset clears the range immediately")
	query.text = "Blue"
	page._filter()
	_mouse(middle + Vector2(slider._center(0), 0), true)
	var move := InputEventMouseMotion.new()
	move.button_mask = MOUSE_BUTTON_MASK_LEFT
	move.position = middle + Vector2(slider._center(0) + slider._travel() * 0.35, 0)
	root.push_input(move, true)
	await create_timer(0.06).timeout
	_check(page.navigation.star_limits == Vector2i(35, 101) and page._group.count == 2,
			"Dragging updates the list before mouse-up")
	_mouse(move.position, false)
	var finger := InputEventScreenTouch.new()
	finger.index = 2
	finger.pressed = true
	finger.position = middle + Vector2(slider._center(1), 0)
	root.push_input(finger, true)
	var drag := InputEventScreenDrag.new()
	drag.index = finger.index
	drag.position = finger.position - Vector2(slider._travel() * 0.46, 0)
	root.push_input(drag, true)
	finger.position = drag.position
	finger.pressed = false
	root.push_input(finger, true)
	_check(page.navigation.star_limits == Vector2i(35, 55) and page._group.count == 1
			and page._chart.index == 31, "Touch trims only difficulties outside 3.5 to 5.5")
	var grab := middle + Vector2((slider._center(0) + slider._center(1)) * 0.5, 0)
	var one_star := Vector2(slider._travel() * 0.1, 0)
	_mouse(grab, true)
	_check(page.navigation.star_limits == Vector2i(35, 55), "Grabbing the band leaves both ends in place")
	move.position = grab + one_star
	root.push_input(move, true)
	await create_timer(0.06).timeout
	_check(page.navigation.star_limits == Vector2i(45, 65) and page._chart.get("index") == 32
			and query.text == "Blue", "Sliding to 4.5–6.5 filters the list during the drag")
	move.position = grab + one_star * 10
	root.push_input(move, true)
	_check(page.navigation.star_limits == Vector2i(80, 100), "Band stops at 10 without becoming unlimited")
	move.position = grab - one_star * 10
	root.push_input(move, true)
	_check(page.navigation.star_limits == Vector2i(0, 20), "Band keeps its width at zero")
	_mouse(grab + one_star, false)
	_check(page.navigation.star_limits == Vector2i(45, 65), "Returning from either edge keeps the grab offset")
	finger.position = grab + one_star
	finger.pressed = true
	root.push_input(finger, true)
	drag.position = grab
	root.push_input(drag, true)
	finger.position = grab
	finger.pressed = false
	root.push_input(finger, true)
	_check(page.navigation.star_limits == Vector2i(35, 55), "Touch slides both handles back by one star")
	_check(reset.mouse_default_cursor_shape == Control.CURSOR_POINTING_HAND, "Active reset uses the rail cursor")
	var edge := middle + Vector2(reset.size.x, 0)
	_click(edge + Vector2(-1, 12))
	_check(page.navigation.star_limits == Vector2i(0, 55), "The lower slanted edge belongs to the rail, not reset")
	page.popups.keys_changed.emit(7)
	_check(page._count == 0 and query.text == "Blue", "Keys, text and range intersect")
	_click(edge + Vector2(1, -12))
	await create_timer(0.06).timeout
	_check(page.navigation.star_limits == Vector2i(0, 101) and page._chart.get("index") == 32
			and query.text == "Blue" and page.navigation.mode == 7,
			"Range reset keeps the search and keys")
	page.navigation.reset()

func _key(code: Key) -> void:
	for down in [true, false]:
		var event := InputEventKey.new()
		event.keycode = code
		event.pressed = down
		root.push_input(event, true)

func _check_dropdown(menu: Control, anchor: Control, count: int) -> void:
	var rows := menu.find_children("*", "Button", true, false)
	_check(rows.size() == count and menu.size.x >= anchor.size.x
			and menu.get_global_rect().end.x == anchor.get_global_rect().end.x,
			"%s follows its anchor and fits its labels" % menu.name)
	var scroll := menu.get_node_or_null("Scroll") as ScrollContainer
	if scroll:
		_check(scroll.get_v_scroll_bar().visible == (count > 6), "%s scrolls only when needed" % menu.name)
	for i in rows.size():
		var row := rows[i] as Button
		_check(row.icon_alignment == HORIZONTAL_ALIGNMENT_RIGHT and row.has_theme_icon("icon")
				and row.size.y == 30 and row.position.x == rows[0].position.x
				and row.position.y == i * 32, "%s compact row %d" % [menu.name, i])

func _chart_filters(page: Control) -> void:
	var strip: Control = page.bars.search
	var menu := page.popups.get_node("Filters") as Control
	_click(strip.filter_button.get_global_rect().get_center())
	await process_frame
	_check(menu.is_visible_in_tree() and strip.filter_button.expanded, "Open chart filters")
	_check_dropdown(menu, strip.filter_button, 5)
	var all := menu.get_node("Rows/All") as Button
	_check(all.button_pressed, "All is selected by default")
	for field in ["Storyboard", "SV", "Video", "Dan"]:
		var choice := menu.get_node("Rows/" + field) as Button
		_click(choice.get_global_rect().get_center())
		await process_frame
		_check(menu.visible and choice.button_pressed and not all.button_pressed, "Combine " + field)
	_check(strip.filter_button.selected == 4 and page._count == 1 and page._chart.index == 50,
			"All flags must match one difficulty")
	_check(strip.query.text.is_empty(), "Toolbar keeps generated terms out of the text box")
	_click(menu.get_node("Rows/Dan").get_global_rect().get_center())
	_check(strip.filter_button.selected == 3 and not page.navigation.search_text().contains("dan="), "Toggle off")
	strip.query.text = "Blue"
	page.navigation.set_keys(4)
	_check(page._count == 0, "Empty combined search")
	_click(all.get_global_rect().get_center())
	_check(page._count == 1 and all.button_pressed and strip.filter_button.selected == 0
			and strip.query.text == "Blue" and page.navigation.mode == 4, "All keeps the title and keys")
	_key(KEY_ESCAPE)
	_check(not menu.visible, "Dismiss chart filters")
	page.navigation.reset()

func _formats(page: Control, demo: Node) -> void:
	var nav = page.navigation
	for id in range(1, nav.FORMATS.size()):
		var source: String = nav.FORMATS[id]
		nav.set_format(id)
		_check(page._count > 0, "Missing preview difficulties for " + source)
		for row in page._count:
			for level in demo.Row(row).count:
				var chart: Dictionary = demo.Level(row, level)
				_check(chart.has_sv if source == "SV" else chart.format == source,
						"Unexpected difficulty in " + source)
	page.bars.query.text = "format=quaver"
	nav.set_format(nav.FORMATS.find("SV"))
	_check(page._count == 1 and page._group.count == 2 and page._chart.format == "Quaver",
			"SV mode narrows Quaver to its marked 4K and 7K difficulties")
	nav.set_keys(7)
	_check(page._group.count == 1 and page._chart.keys == 7 and page._chart.has_sv, "Quaver 7K SV")
	nav.reset()

func _run() -> void:
	TranslationServer.set_locale("zh_CN")
	var demo := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(demo)
	var page := demo.get_node("Select")
	page.back.disconnect(quit)
	page.configure({"gain": 0.0, "muted": true, "motion": false})
	var strip := page.bars.search as Control
	var query := page.bars.query as LineEdit
	var sort := strip.get_node("Sort") as BaseButton
	var group := strip.get_node("Group") as BaseButton
	var options := strip.get_node("Options") as BaseButton
	var matches := query.get_node("Matches") as Label
	var menu := page.popups.get_node("Group") as Control
	await process_frame
	var header := page.bars.get_node("Header") as Control
	_check(not header.has_node("Collections"), "Collections are available through Group")
	var captions := {"All": "ALL", "Favourites": "收藏", "Recent": "最近"}
	for id in captions:
		var tab := header.get_node(id) as BaseButton
		_check(tr(tab.caption) == captions[id] and not tab.accessibility_name.is_empty()
				and not tab.tooltip_text.is_empty()
				and tab.size.x >= tab.label_width() + tab.pixels + tab.GAP,
				"Desktop shelf fits its icon and visible label: " + id)
	_check(strip.get_global_rect().end.y < page.carousel.global_position.y, "Filters stay clear of song cards")
	_check(matches.text == tr("select.result_count") % 9, "Initial result count")
	_check(tr(strip.key_button.items[0]) == "全部" and tr(strip.format_button.caption) == "模式",
			"Key and mode filter labels")
	_check(not strip.scratch_button.visible and strip.stars.offset_right == strip.filter_button.offset_left - 6
			and strip.filter_button.offset_right == strip.key_button.offset_left - 6,
			"The star range expands when all modes are selected")
	await _chart_filters(page)
	await _stars(page)
	_click(sort.get_global_rect().get_center())
	await process_frame
	_check(sort.expanded and not page.carousel.is_processing_input(), "Sort captures navigation")
	_check_dropdown(page.popups.get_node("Sort"), sort, sort.items.size())
	var current := root.gui_get_focus_owner() as Button
	_check(current.button_pressed and not current.has_focus(true), "Selection opens without a focus highlight")
	_key(KEY_DOWN)
	_check(current.button_pressed and root.gui_get_focus_owner() != current
			and root.gui_get_focus_owner().has_focus(true), "Keyboard focus moves without changing selection")
	_key(KEY_ENTER)
	_check(page.navigation.order == 1 and sort.selected == 1 and not page.popups.visible,
		"Selecting the next order by keyboard updates the header")
	_click(sort.get_global_rect().get_center())
	_click(group.get_global_rect().get_center())
	await process_frame
	_check(menu.is_visible_in_tree() and not sort.expanded, "One click switches the open dropdown")
	_check_dropdown(menu, group, group.items.size())
	_check(menu.global_position.y >= group.get_global_rect().end.y, "Menu opens below its button")
	_click(group.get_global_rect().get_center())
	_check(not page.popups.visible, "Click the same selector to dismiss")
	_click(group.get_global_rect().get_center())
	_key(KEY_ESCAPE)
	_check(not menu.visible and page.carousel.is_processing_input(), "Escape releases focus and drag")
	_click(strip.key_button.get_global_rect().get_center())
	await process_frame
	var keys := page.popups.get_node("Keys") as Control
	var scroll := keys.get_node("Scroll") as ScrollContainer
	var rows := keys.find_children("*", "Button", true, false)
	_check_dropdown(keys, strip.key_button, 21)
	_check(keys.size.y == 200 and rows[0].button_pressed, "Key menu opens on All with six rows")
	var wheel := InputEventMouseButton.new()
	wheel.position = scroll.get_global_rect().get_center()
	wheel.button_index = MOUSE_BUTTON_WHEEL_DOWN
	for i in 32:
		wheel.pressed = true
		root.push_input(wheel, true)
		wheel.pressed = false
		root.push_input(wheel, true)
	await process_frame
	_check(keys.visible and scroll.scroll_vertical > 0 and page.navigation.mode == 0
			and scroll.get_global_rect().encloses(rows[20].get_global_rect()), "Wheel reaches 20K without selecting")
	_click(rows[20].get_global_rect().get_center())
	_check(page.navigation.mode == 20 and not keys.visible, "Click a scrolled key count")
	_click(strip.key_button.get_global_rect().get_center())
	await process_frame
	_check(rows[20].has_focus() and scroll.get_global_rect().encloses(rows[20].get_global_rect()),
			"Reopen at the selected key count")
	for i in 16:
		_key(KEY_UP)
	await process_frame
	_check(scroll.get_global_rect().encloses(rows[4].get_global_rect()), "Scroll follows keyboard focus")
	_key(KEY_ENTER)
	_check(page.navigation.mode == 4 and page._count == 8, "Key filter")
	_click(query.global_position + Vector2(query.size.x - 28, 25))
	_check(query.has_focus(), "Search icon focuses the input")
	query.text = "Blue"
	page._filter()
	_check(matches.text == tr("select.result_count") % 1, "Search within a key filter")
	_click(strip.format_button.get_global_rect().get_center())
	await process_frame
	_check_dropdown(page.popups.get_node("Format"), strip.format_button, strip.format_button.items.size())
	_key(KEY_DOWN)
	_key(KEY_DOWN)
	_key(KEY_ENTER)
	_check(strip.format_button.items[strip.format_button.selected] == "SV" and query.text == "Blue"
			and page.navigation.search_text() == "sv=yes Blue" and page._count == 1
			and page._group.count == 1 and page._chart.index == 30 and page._chart.has_sv,
			"SV below osu!mania filters individual difficulties with the current keys and text")
	_click(strip.format_button.get_global_rect().get_center())
	await process_frame
	_key(KEY_DOWN)
	_key(KEY_ENTER)
	_check(page._count == 0 and query.text == "Blue" and strip.format_button.items[strip.format_button.selected] == "BMS"
			and page.navigation.search_text() == "format=BMS Blue", "BMS excludes the osu!mania fixture")
	_check(strip.scratch_button.visible and strip.stars.offset_right == strip.scratch_button.offset_left - 6,
			"BMS makes room for the scratch filter")
	_click(strip.scratch_button.get_global_rect().get_center())
	await process_frame
	_check_dropdown(page.popups.get_node("Scratch"), strip.scratch_button, 3)
	_key(KEY_DOWN)
	_key(KEY_ENTER)
	_check(page.navigation.search_text() == "format=BMS scratch=yes Blue" and strip.scratch_button.selected == 1,
			"Scratch filter is independent of format and query")
	_click(strip.key_button.get_global_rect().get_center())
	await process_frame
	_key(KEY_DOWN)
	_key(KEY_ENTER)
	_check(page.navigation.mode == 5 and strip.key_button.items[5] == "5K" and strip.key_button.items[7] == "7K"
			and page.navigation.scratch == 1, "Select 5K with scratch separately from 7K")
	page.navigation.set_keys(4)
	_click(strip.format_button.get_global_rect().get_center())
	await process_frame
	_key(KEY_UP)
	_key(KEY_UP)
	_key(KEY_ENTER)
	_check(page._count == 1 and page.navigation.mode == 4 and page._group.count == 2
			and page._chart.keys == 4 and page._chart.format == "osu!mania" and page.navigation.scratch == 0
			and not strip.scratch_button.visible,
			"Format, keys and search apply to the same chart")
	page.navigation.set_format(page.navigation.FORMATS.find("BMSON"))
	page.navigation.set_scratch(2)
	_check(strip.scratch_button.visible and page.navigation.search_text() == "format=BMSON scratch=no Blue",
			"BMSON also supports scratch filtering")
	page.navigation.set_format(0)
	_check(not strip.scratch_button.visible and page.navigation.search_text() == "Blue"
			and strip.stars.offset_right == strip.filter_button.offset_left - 6,
			"Returning to all modes clears scratch and restores the full star range width")
	query.grab_focus()
	var action := query.get_node("Action") as BaseButton
	_check(action.glyph == "x" and action.size.x >= 40 and action.get_rect().position.x >= matches.get_rect().end.x,
			"Clear stays to the right of the result count")
	_click(matches.get_global_rect().get_center())
	_check(query.text == "Blue", "Clicking the count does not clear the query")
	_click(query.global_position + Vector2(query.size.x - 28, 25))
	_check(query.text.is_empty() and query.has_focus() and action.glyph == "search",
			"Clear restores the magnifier in place and keeps typing focus")
	page._filter()
	_click(options.get_global_rect().get_center())
	_check(page.get_node("Tools").visible, "Beatmap options")
	_key(KEY_ESCAPE)
	var width := query.size.x
	_click(group.get_global_rect().get_center())
	await process_frame
	var collection := root.gui_get_focus_owner() as Button
	_check(collection != null and collection.text == "select.none", "Focus starts on the current group")
	if collection:
		_key(KEY_DOWN)
		_key(KEY_ENTER)
	_check(page.navigation.browsing() and group.selected == 3 and not sort.visible and not options.visible
			and query.size.x > width, "Collection browsing expands the field and hides song-only actions")
	_check(not header.get_node("All").active, "The grouping filter owns the current list")
	_key(KEY_ESCAPE)
	_check(header.get_node("All").active, "Leaving grouping restores the shelf")
	_check(sort.visible and options.visible and query.size.x == width and page.navigation.mode == 4,
			"Return restores layout and key filter")
	page.bars.shelf_changed.emit(2)
	page.navigation.set_sort(0)
	_check(sort.items[0] == "select.source_order", "Recent list shows its default order")
	TranslationServer.set_locale("en")
	query.text = "artist=YOKKO title=Blue mapper=YOKKO stars>3 bpm>120 length>2:00"
	strip.listed(1234567)
	await process_frame
	var input_style := query.get_theme_stylebox("normal")
	_check(matches.position.x >= query.size.x - input_style.content_margin_right
			and matches.get_rect().end.x <= action.position.x and action.glyph == "x"
			and matches.get_rect().get_center().y == query.size.y * 0.5
			and input_style.content_margin_top == input_style.content_margin_bottom,
			"Large counts stay inline between a long search and the clear button")
	page.navigation.reset()
	_check(strip.format_button.selected == 0 and strip.key_button.selected == 0
			and page.navigation.search_text().is_empty(), "Reset restores all formats and keys")
	_formats(page, demo)
	demo.free()
	print("Song filter checks: ", _errors, " errors")
	quit(int(_errors != 0))
