extends SceneTree
## Real selection, disposable charts and preferences. No audio endpoint.
var _select: Control
var _tools: Control
var _issues := 0
var _end := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(condition: bool, message: String) -> void:
	if not condition:
		_issues += 1
		push_error(message)

func _until(test: Callable, message: String) -> bool:
	while not test.call() and Time.get_ticks_msec() < _end:
		await process_frame
	if test.call():
		return true
	push_error(message)
	quit(1)
	return false

func _capture(label: String) -> void:
	if DisplayServer.get_name() == "headless" or "--capture" not in OS.get_cmdline_user_args():
		return
	await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://" + label + ".png")

func _fixture() -> String:
	var dir := ProjectSettings.globalize_path("user://training-tools/")
	DirAccess.make_dir_recursive_absolute(dir)
	FileAccess.open(dir + "quiet.ogg", FileAccess.WRITE).store_string("OggS")
	var notes := []
	for beat in range(1, 205):
		notes.append({"beat": [beat,0,1], "column": 0 if beat < 60 else 6})
		notes.append({"beat": [beat,1,2], "column": 1 if beat < 100 else 5})
		if beat >= 61 and beat <= 120:
			for part in range(3):
				notes.append({"beat": [beat,part,3], "column": 3})
			notes.append({"beat": [beat,0,1], "column": 2})
		elif beat > 135 and beat % 3 == 0:
			notes.append({"beat": [beat,0,1], "column": 3, "endbeat": [beat + 2,0,1]})
	var meta := {"mode": 0, "mode_ext": {"column": 7}, "version": "7K Hyper",
		"song": {"title": "Lattice", "artist": "Fixture"}, "audio": "quiet.ogg"}
	FileAccess.open(dir + "study.mc", FileAccess.WRITE).store_string(JSON.stringify({
		"meta": meta, "time": [{"beat": [0,0,1], "bpm": 170}], "note": notes}))
	return dir

func _run() -> void:
	var home := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if home.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(home + "/"):
		push_error("Use isolated APPDATA and matching NEKO_ISOLATED_LIBRARY")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	preload("res://app/replay_preferences.gd").new().change(false)
	TranslationServer.set_locale("zh_CN")
	var catalog := preload("res://bridge/SongCatalog.cs").new()
	var mods := preload("res://bridge/ModBridge.cs").new()
	var preview := preload("res://app/WindowsPreview.cs").new()
	for source in [catalog, mods, preview]:
		root.add_child(source)
	_select = preload("res://pages/song_select/song_select.tscn").instantiate()
	root.add_child(_select)
	_tools = _select.get_node("Tools")
	_select.configure({"gain": 0.0, "muted": true, "motion": false})
	_select.exact_rate_requested.connect(func(rate: float) -> void:
		_check(mods.SetExactRate(rate), "apply exact goal rate")
		catalog.SetStarOptions(2, mods, preview)
		_select.show_mods(mods.Summary())
	)
	_end = Time.get_ticks_msec() + 3500
	_select.bind(catalog, null, _fixture())
	if not await _until(func(): return not _select._busy() and _select._count == 1, "7K library"):
		return
	if not await _goals():
		return
	if not await _sections():
		return
	_select.queue_free()
	for source in [catalog, mods, preview]:
		source.queue_free()
	await process_frame
	print("Training panels: ", _issues, " errors")
	quit(int(_issues > 0))

func _find_action(parent: Node, key: String) -> Button:
	for item in parent.find_children("*", "Button", true, false):
		if item.text == key:
			return item
	return null

func _goals() -> bool:
	_shortcut(KEY_G)
	_check(_tools.visible, "Ctrl+G opens personal goals")
	_tools.close()
	_select._options()
	_find_action(_tools.items, "goals.title").pressed.emit()
	var view: Control = _tools.items.get_child(0)
	var editor := view.get_node("Editor")
	var rows := view.get_node("Rows")
	editor.get_node("%Rate").value = 1.15
	editor.get_node("%Save").pressed.emit()
	if not await _until(func(): return rows.get_child_count() == 1, "save a personal goal"):
		return false
	rows.get_child(0).get_node("Actions/Edit").pressed.emit()
	editor.get_node("%Priority").value = 1
	editor.get_node("%Save").pressed.emit()
	if not await _until(func(): return rows.get_child(0)._goal.priority == 1, "edit goal priority"):
		return false
	editor.get_node("%Accuracy").value = 99.25
	editor.get_node("%Save").pressed.emit()
	if not await _until(func(): return rows.get_child_count() == 2, "second goal"):
		return false
	await _capture("goals")
	var original := _tools.size
	_tools.size = Vector2(872, 782)
	await process_frame
	await process_frame
	_check(rows.get_child(0).vertical and rows.size.x < 872 and editor.size.x < 872, "stack goal actions in narrow panels")
	_tools.size = original
	await process_frame
	rows.get_child(1).get_node("Actions/Remove").pressed.emit()
	rows.get_child(1).get_node("Actions/Remove").pressed.emit()
	if not await _until(func(): return rows.get_child_count() == 1, "remove only confirmed goal"):
		return false
	_tools.close()
	_select.bars.query.text = "unmatched_title_xyz"
	_select._filter()
	if not await _until(func(): return not _select._busy() and _select._count == 0, "empty query result"):
		return false
	_select._options()
	_find_action(_tools.actions, "goals.title").pressed.emit()
	view = _tools.items.get_child(0)
	rows = view.get_node("Rows")
	if not await _until(func(): return rows.get_child_count() == 1, "goals remain reachable without matching songs"):
		return false
	_check(not view.get_node("Editor").visible, "no stale goal draft")
	rows.get_child(0).get_node("Actions/Select").pressed.emit()
	if not await _until(func(): return not _select._busy() and _select._chart.title == "Lattice", "find goal chart"):
		return false
	_check(absf(_select._rate - 1.15) < .00001, "goal restores the selected speed")
	_select.exact_rate_requested.emit(1.0)
	return await _until(func(): return not _select._busy(), "restore normal speed")

func _shortcut(key: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = key
	event.ctrl_pressed = true
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _sections() -> bool:
	_shortcut(KEY_J)
	_check(_tools.visible, "Ctrl+J opens a cancellable study")
	_tools.close()
	_select._options()
	_find_action(_tools.items, "sections.title").pressed.emit()
	var view: Control = _tools.items.get_child(0)
	var lanes := view.get_node("Lanes")
	if not await _until(func(): return lanes.visible, "section results"):
		return false
	await process_frame
	_check(view._data["keys"] == 7 and lanes.get_node("Head/Middle").visible, "actual middle column")
	if "--native" in OS.get_cmdline_user_args():
		_check(view.get_node("Hands").visible, "native per-hand section curves")
	var picker := lanes.get_node("Head/Metric") as OptionButton
	picker.select(2)
	picker.item_selected.emit(2)
	view.get_node("Footer/Peak").pressed.emit()
	_check(lanes._bin == lanes.strongest(), "peak follows active metric")
	lanes.get_node("Head/Middle").pressed.emit()
	_check(view._start > 15000 and view._stop < 48000, "jump to middle repeat peak")
	await _capture("sections")
	var plot := lanes.get_node("Plot") as Control
	var initial: int = view._start
	var arrow := InputEventKey.new()
	arrow.keycode = KEY_RIGHT
	arrow.pressed = true
	plot._gui_input(arrow)
	_check(view._start > initial, "keyboard cursor")
	arrow.keycode = KEY_HOME
	plot._gui_input(arrow)
	arrow.keycode = KEY_RIGHT
	arrow.shift_pressed = true
	plot._gui_input(arrow)
	plot._gui_input(arrow)
	_check(plot._start == 0 and plot._stop == 2, "extend from the beginning with Shift")
	for down: bool in [true, false]:
		var event := InputEventScreenTouch.new()
		event.index = 1
		event.position = plot.size * Vector2(0.65 if down else 0.4, 0.5)
		event.pressed = down
		plot._gui_input(event)
	var first: float = view._start / 1000.0
	var last: float = view._stop / 1000.0
	_check(last - first > 12.0, "reverse touch range")
	view.get_node("Footer/Practice").pressed.emit()
	_check(absf(_select._practice._start.value - first) < .001 and absf(_select._practice._stop.value - last) < .001,
		"practice start and end share the plot time axis")
	_check(_select._practice._loop.button_pressed, "selected section defaults to looping")
	_tools.close()
	return true
