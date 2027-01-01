extends SceneTree
## The stock preview has at most four difficulties. Exercise the five-row boundary.

var _errors := 0
var _page: Control
var _launches: Array[int] = []

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _click(row: Control) -> void:
	var point := row.get_global_rect().get_center()
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = point
		event.button_index = MOUSE_BUTTON_LEFT
		event.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
		event.pressed = down
		root.push_input(event, true)

func _visible() -> Array[int]:
	var levels: Array[int] = []
	for row in _page.carousel.get_node("Rows").get_children():
		if row.visible and not row.disabled:
			levels.append(row.level)
	return levels

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not OS.get_user_data_dir().simplify_path().begins_with(profile + "/"):
		push_error("Set APPDATA and NEKO_ISOLATED_LIBRARY to the same temporary directory")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var directory := profile.path_join("charts-%d" % OS.get_process_id())
	DirAccess.make_dir_recursive_absolute(directory)
	FileAccess.open(directory.path_join("blue_signal.ogg"), FileAccess.WRITE).close()
	var template := FileAccess.get_file_as_string("res://assets/audio/blue_signal_4k.osu")
	for i in 8:
		var file := FileAccess.open(directory.path_join("%d.osu" % i), FileAccess.WRITE)
		file.store_string(template.replace("Version:Pulse", "Version:Level %d" % i))
		file.close()
	var catalog := preload("res://bridge/SongCatalog.cs").new()
	root.add_child(catalog)
	catalog.SetDemoFolder(directory)
	_page = preload("res://pages/song_select/song_select.tscn").instantiate()
	root.add_child(_page)
	_page.chosen.connect(func(id: int, _data: Dictionary) -> void: _launches.append(id))
	_page.configure({"motion": false, "gain": 0.0, "muted": true})
	_page.bind(catalog, null, "@builtin")
	var deadline := Time.get_ticks_msec() + 2500
	while _page._busy() and Time.get_ticks_msec() < deadline:
		await process_frame
	if _page._group.get("count") != 8:
		push_error("Expected one set with eight difficulties")
		quit(1)
		return
	var rows := _page.get_node("Surface/Carousel/Rows")
	var fifth := rows.get_child(4)
	var target: int = catalog.Level(0, 4).index
	_page.configure({"motion": true, "gain": 0.0, "muted": true})
	var before := _visible()
	_click(fifth)
	_check(_page._chart.index == target and _visible() == before,
		"Clicking the fifth difficulty changed the list from %s to %s" % [before, _visible()])
	_check(_page.carousel._marked == fifth, "The selection moved away from the pointer")
	_click(fifth)
	_check(_launches == [target], "Second click at the same spot should play the chosen chart")
	_page.carousel.get_node("More").pressed.emit()
	_check(_visible() == [1, 2, 3, 4, 5] and rows.get_child(3) == fifth,
		"Crossing the edge should reuse the four shared buttons")
	_check(rows.get_child(5).disabled and rows.get_child(5).mouse_filter == Control.MOUSE_FILTER_IGNORE,
		"The outgoing difficulty must not accept another click")
	var previous_y: float = fifth.position.y
	for frame in 3:
		await process_frame
	_check(fifth.position.y < previous_y and fifth.position.y > previous_y - fifth.size.y,
		"Crossing the edge should slide the retained buttons")
	var moving_y: float = fifth.position.y
	_page._move(1)
	_check(is_equal_approx(fifth.position.y, moving_y), "A second step should start from the current position")
	_page._move(1)
	_check(is_equal_approx(fifth.position.y, moving_y), "A third step must not truncate the unfinished slide")
	_page._difficulty(3)
	_page._move(-1)
	_check(is_equal_approx(fifth.position.y, moving_y),
		"Changing direction during an unfinished slide should preserve the current position")
	_page._difficulty(6)
	_page._move(1)
	_page._stars_loaded()
	for frame in 3:
		await process_frame
	for i in range(1, 5):
		var distance: float = rows.get_child(i).position.y - rows.get_child(i - 1).position.y
		_check(is_equal_approx(distance, fifth.size.y), "Uneven spacing during fast steps: %s" % distance)
	await create_timer(0.23).timeout
	_check(_visible() == [3, 4, 5, 6, 7] and _page._level == 7 and not rows.get_child(5).visible,
		"Repeated steps and late ratings should settle at the last difficulty")
	_click(rows.get_child(0))
	_check(_visible() == [3, 4, 5, 6, 7] and _page._level == 3, "Top click must stay in place too")
	_page._move(-1)
	_check(_visible() == [2, 3, 4, 5, 6] and rows.get_child(2) == fifth, "Scroll back one row")
	_page.configure({"motion": false, "gain": 0.0, "muted": true})
	_check(not rows.get_child(5).visible and rows.get_child(0).position.y == 0.0,
		"Disabling motion should stop the slide immediately")
	_click(rows.get_child(4))
	_check(_page._level == 6 and _visible() == [2, 3, 4, 5, 6], "Keep the window without motion")
	_click(_page.carousel._active)
	_click(_page.carousel._active)
	_check(_visible() == [2, 3, 4, 5, 6], "Reopening the same song should preserve the window")
	_page._move(1)
	_check(_visible() == [3, 4, 5, 6, 7] and _page._level == 7, "Final difficulty without motion")
	print("Difficulty window checks: ", _errors, " errors")
	quit(int(_errors != 0))
