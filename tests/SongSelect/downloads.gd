extends SceneTree
## Offline selection preview by default. --catalog reads only public listing metadata, never a package.
var errors := 0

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
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://" + name + ".png")

func _click(control: Control, fraction := Vector2(0.5, 0.5)) -> void:
	var point := control.get_global_transform_with_canvas() * (control.size * fraction)
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = point
		event.pressed = pressed
		root.push_input(event, true)

func _submit(query: LineEdit, text: String) -> void:
	query.text = text
	query.text_submitted.emit(text)

func _controls(pane: Node, rows: VBoxContainer) -> void:
	var query: LineEdit = pane.get_node("%Query")
	var filters := pane.get_node("%Filters")
	var keys := filters.get_node("%Modes")
	var bands := filters.get_node("%Bands")
	_submit(query, "Yokko key=4 stars>=3 stars<5")
	_check(keys.get_child(1).button_pressed and filters.get_node("%Minimum").text == "3" and
		filters.get_node("%Maximum").text == "4.99", "text updates key and star controls")
	_check(rows.get_child(0).get_node("Line/Text/Title").text == "Aurora" and not rows.get_child(1).visible,
		"combined search in preview")
	_click(keys.get_child(2))
	_check(query.text == "Yokko key=7 stars=3-4.99", "mouse key selection preserves terms")
	_click(bands.get_child(3))
	_check(query.text == "Yokko key=7 stars=4" and bands.get_child(3).button_pressed and
		rows.get_child(0).get_node("Line/Text/Title").text == "Night Tide", "click star bucket")
	_click(bands.get_child(3))
	_check(query.text == "Yokko key=7", "click active bucket to remove it")
	_click(filters.get_node("%Range"), Vector2(0.3, 0.3))
	_check(query.text.contains("stars>="), "slider changes lower bound")
	var high: LineEdit = filters.get_node("%Maximum")
	high.grab_focus()
	_submit(high, "5.25")
	_check(query.text.contains("key=7 stars>=") and query.text.ends_with("5.25") and
		filters.get_node("%Maximum").text == "5.25", "commit exact upper bound " + query.text)
	_click(filters.get_node("%Reset"))
	_check(query.text == "Yokko" and keys.get_child(0).button_pressed, "reset preserves keywords")
	_click(filters.get_node("%Example"))
	_check(query.text == "Yokko key=4 stars>=3 stars<5", "example applies to current keyword")
	_submit(query, "key=6")
	_check(pane.get_node("%Message").text == "download.osu_keys", "invalid filter feedback")
	_submit(query, "waterfall")
	_check(rows.get_child(0).get_node("Line/Text/Title").text == "Waterfall" and not rows.get_child(1).visible, "row reuse")
	_submit(query, "no-match")
	_check(pane.get_node("%Message").visible and not pane.get_node("%List").visible, "no results")

func _catalog_filter(pane: Node, client: Node, bms: bool) -> void:
	var text := "key=7 level=6-10" if bms else "key=4 stars>=3 stars<5"
	var filters := pane.get_node("%Filters")
	_click(filters.get_node("%Modes").get_child(1))
	_click(filters.get_node("%Example"))
	if pane.get_node("%Query").text != text:
		_check(false, "quick successive filter changes")
		return
	var result: Array = await client.Results
	_check(result[2] == "" and result[0].size() > 0, "filtered catalog " + result[2])
	for item: Dictionary in result[0]:
		_check(not item.maps.is_empty(), "filtered results have difficulty metadata")
		for map: Dictionary in item.maps:
			_check((map.keys == 7 and map.rating >= 6 and map.rating <= 10) if bms else
				(map.keys == 4 and map.rating >= 3 and map.rating < 5), "filtered difficulty")
	await process_frame
	await _capture("level" if bms else "stars")

func _run() -> void:
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("en" if "--english" in OS.get_cmdline_user_args() else "zh_CN")
	var live := "--catalog" in OS.get_cmdline_user_args()
	var fixture := preload("res://dev/song_select_preview.tscn").instantiate()
	root.add_child(fixture)
	var pane := fixture.get_node("Downloads")
	var select := fixture.get_node("Select")
	var client: Node
	if live:
		# Exercise the shipped adapter without restoring or changing the player's selected library.
		client = load("res://app/ChartDownloader.cs").new()
		fixture.add_child(client)
		pane.bind(client)
	select._set_motion(false, false)
	await process_frame
	var button := select.get_node("Surface/Bars/Header/Downloads") as BaseButton
	_check(button.is_visible_in_tree(), "header entry")
	await _capture("select")
	button.pressed.emit()
	_check(pane.visible and not select.can_process(), "opens above selection")
	if live:
		await client.Results
	var rows: VBoxContainer = pane.get_node("%Rows")
	_check(pane.get_node("%List").visible and rows.get_child_count() > 0, "osu! results " + pane.get_node("%Message").text)
	await process_frame
	await _capture("osu")
	if rows.get_child_count() > 0:
		var list: ScrollContainer = pane.get_node("%List")
		if rows.get_child_count() > 7:
			_check(list.get_v_scroll_bar().size.x >= 6, "visible scrollbar")
		var first := rows.get_child(0)
		var menu: MenuButton = first.get_node("Line/Rating")
		_click(menu)
		await process_frame
		_check(menu.get_popup().visible and menu.get_popup().item_count > 2, "difficulty picker opens")
		await _capture("picker")
		menu.get_popup().id_pressed.emit(1)
		menu.get_popup().hide()
		_check(first._choice >= 0 and menu.tooltip_text != "download.choose", "chooses a difficulty")
		if live:
			await _catalog_filter(pane, client, false)
		else:
			_controls(pane, rows)
	pane.get_node("%Bms").pressed.emit()
	if live:
		await client.Results
	_check(pane.get_node("%Bms").button_pressed and pane.get_node("%List").visible, "BMS results " + pane.get_node("%Message").text)
	await process_frame
	await _capture("bms")
	if live:
		await _catalog_filter(pane, client, true)
		var entry: LineEdit = pane.get_node("%Query")
		entry.text = "https://example.org/fixtures/test.osz"
		entry.text_submitted.emit(entry.text)
		var result: Array = await client.Results
		_check(result[0].size() == 1 and result[0][0].file == "example.org" and pane.get_node("%Osu").button_pressed,
			"direct URL resolved locally with automatic tab switch")
		entry.text = "file:///invalid.zip"
		entry.text_submitted.emit(entry.text)
		result = await client.Results
		_check(result[2] == "link", "unsafe URL rejected")
	else:
		var query: LineEdit = pane.get_node("%Query")
		var filters := pane.get_node("%Filters")
		_click(filters.get_node("%Example"))
		_check(query.text == "key=7 level=6-10" and rows.get_child(0).get_node("Line/Key").text == "7K",
			"BMS keys and level")
		_click(pane.get_node("%Osu"))
		_check(query.text == "no-match", "osu query retained per source")
		_click(pane.get_node("%Bms"))
		_check(query.text == "key=7 level=6-10", "BMS query retained per source")
		pane._lock(true)
		pane._fetching = 0
		pane._progress(524288, 1048576, false)
		_check(pane.get_node("%Meter").value == 50 and pane.get_node("%Cancel").visible, "progress")
		_check(filters.get_node("%Range").disabled and filters.get_node("%Reset").disabled, "lock filters during transfer")
		pane._progress(0, 0, true)
		_check(pane.get_node("%Meter").value == 100, "checking")
		pane._saved("", "", false, "canceled")
		_check(not pane.get_node("%Cancel").visible and pane.get_node("%Query").editable, "cancel restores search")
	_press(KEY_ESCAPE)
	_check(not pane.visible and select.can_process(), "close restores selection")
	select.popups.toggle("Sources")
	select.get_node("Popovers/Sources/Downloads").pressed.emit()
	_check(not select.popups.visible and pane.visible, "sources menu")
	_press(KEY_ESCAPE)
	_check(select.can_process() and not pane.visible, "dismiss pending search")
	print("Download scene checks: %d errors" % errors)
	quit(1 if errors else 0)
