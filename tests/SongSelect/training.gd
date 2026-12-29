extends SceneTree
## A silent, disposable library. Exercise selection, a two-song rotation and
## an in-place switch from the second result to replay and looped practice.
var _page: Control
var _select: Control
var _round: Node
var _tools: Control
var _end := 0
var _issues := 0
var _original := -1

func _initialize() -> void:
	_run.call_deferred()

func _check(condition: bool, reason: String) -> void:
	if not condition:
		push_error(reason)
		_issues += 1

func _until(condition: Callable, reason: String) -> bool:
	while not condition.call() and Time.get_ticks_msec() < _end and _page._state != "error":
		await process_frame
	if condition.call():
		return true
	print("Count ", _select._count, " Query ", _select.bars.query.text, " Selected ", _select._chart.get("title", ""))
	push_error("%s  %s  %s" % [reason, _page._state, _page.get_node("Overlay/Card/Details").text])
	quit(1)
	return false

func _capture(label: String) -> void:
	if DisplayServer.get_name() == "headless" or "--capture" not in OS.get_cmdline_user_args():
		return
	print("Capture ", label)
	await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://" + label + ".png")

func _fixture() -> String:
	var folder := ProjectSettings.globalize_path("user://training/")
	DirAccess.make_dir_recursive_absolute(folder)
	var sound := AudioStreamWAV.new()
	var pcm := PackedByteArray()
	pcm.resize(16000 * 67)
	sound.mix_rate = 8000
	sound.format = AudioStreamWAV.FORMAT_16_BITS
	sound.data = pcm
	sound.save_to_wav(folder + "long.wav")
	pcm.resize(22400)
	sound.data = pcm
	sound.save_to_wav(folder + "quiet.wav")
	var names := ["Lattice", "Drill A", "Drill B", "Drill C", "Drill D"]
	for i in names.size():
		var notes := []
		if i == 0:
			for beat in range(1, 181):
				var lane := (beat * 3) % 4
				var item := {"beat": [beat, 0, 1], "column": lane}
				if beat % 5 != 0:
					item.endbeat = [beat + 1, beat % 3, 3]
				notes.append(item)
				if beat % 3 == 0:
					notes.append({"beat": [beat, 1, 2], "column": (lane + 2) % 4})
		else:
			notes = [{"beat": [0,1,2], "endbeat": [2,0,1], "column": 1},
					{"beat": [1,1,2], "column": 0}, {"beat": [2,1,2], "column": 2},
					{"beat": [3,1,2], "column": 3}]
		var meta := {"mode": 0, "mode_ext": {"column": 4}, "version": "Normal",
			"song": {"title": names[i], "artist": "Fixture"}, "audio": "long.wav" if i == 0 else "quiet.wav"}
		var file := FileAccess.open(folder + str(i) + ".mc", FileAccess.WRITE)
		file.store_string(JSON.stringify({"meta": meta, "time": [{"beat": [0,0,1], "bpm": 170}], "note": notes}))
		file.close()
	return folder

func _point(node: Control, fraction: Vector2, down: bool) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.position = node.get_global_transform_with_canvas() * (node.size * fraction)
	event.pressed = down
	root.push_input(event, true)

func _key(code: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _touch(down: bool) -> void:
	var field := _page.get_node("Field")
	var event := InputEventScreenTouch.new()
	event.index = 0
	event.pressed = down
	event.position = field.get_global_transform_with_canvas() * Vector2(field.size.x * .5 - 77, field.size.y * .64)
	root.push_input(event, true)

func _run() -> void:
	var home := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if home.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(home + "/"):
		push_error("Use a fresh temporary APPDATA and matching NEKO_ISOLATED_LIBRARY")
		quit(1)
		return
	preload("res://app/replay_preferences.gd").new().change(false)
	var path := _fixture()
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	await app._enter_play(path)
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560,1440)
	TranslationServer.set_locale("zh_CN")
	_page = app.get_node("Play")
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_page._motion = false
	_select = _page.get_node("Select")
	_select._set_motion(false, false)
	_round = _page.get_node("Round")
	_tools = _select.get_node("Tools")
	_end = Time.get_ticks_msec() + 14500
	if not await _until(func(): return not _select._busy() and _select._count > 0, "library did not open"):
		return
	_check(_select._count == 5, "five indexed songs")
	if not await _overview():
		return
	if not await _rotation():
		return
	if not await _review():
		return
	print("Selection, rotation, replay and Miss practice checks: ", _issues, " errors")
	quit(int(_issues > 0))

func _find_action(parent: Node, key: String) -> Button:
	for item in parent.find_children("*", "Button", true, false):
		if item.text == key:
			return item
	return null

func _overview() -> bool:
	var skills := _page.get_node("Profile")
	var profile := {"star_system": "Neko", "skills7": [], "skills4": [
		{"name": "LN", "highlight": -1, "charts": 4, "plays": 8, "accuracy": 92.12, "rating": 2.15,
			"latest": "Lattice", "trend": PackedFloat64Array([1.68, 1.83, 2.21, 2.15])}]}
	_select.bars.query.text = "bpm>=160"
	_select.process_mode = Node.PROCESS_MODE_DISABLED
	skills._skills(profile, "", 4)
	var find: Button = skills.get_node("View").items.get_child(1).get_child(-1)
	_check(find.text == "skills.find", "profile search button")
	find.pressed.emit()
	_check(_select.bars.query.text.contains("bpm>=160") and _select.bars.query.text.contains("pattern=LN"),
		"profile→selection preserves BPM query")
	if not await _until(func(): return not _select._busy() and _select._count == 1, "LN query"):
		return false
	_check(_select._chart.title == "Lattice", "search returns the hold chart")
	_select._options()
	var pattern_filter := _find_action(_tools.items, "patterns.filter")
	if not pattern_filter:
		push_error("No pattern menu")
		quit(1)
		return false
	pattern_filter.pressed.emit()
	await _capture("patterns")
	_tools.close()
	_select._open_overview()
	var view: Control = _tools.items.get_child(0)
	if not await _until(func(): return view.get_node("Body").visible, "overview"):
		return false
	await process_frame
	await process_frame
	var strips: Control = view.get_node("Body/Strips")
	var notes: Control = view.get_node("Body/LongNotes")
	_check(notes.visible and notes.get_node("Alternate").visible, "long note analysis")
	_check(strips.size.x > 600 and strips.size.y >= 500, "overview has drawing space")
	notes.get_node("Busy").pressed.emit()
	_check(strips._target > 0, "jump to peak")
	await _capture("overview")
	_point(strips, Vector2(.22, .75), true)
	_point(strips, Vector2(.62, .4), false)
	await process_frame
	_check(_tools.visible and _select._practice._start and _select._practice._start.value > 0 and
		_select._practice._stop.value > _select._practice._start.value, "drag selects a practice range")
	_tools.close()
	return true

func _rotation() -> bool:
	_select.bars.query.text = "Drill"
	_select._filter()
	if not await _until(func(): return not _select._busy() and _select._count == 4, "Drill query"):
		return false
	_select.popups.toggle("Scroll")
	await process_frame
	var bpm := _select.get_node("Popovers/Scroll/Bpm/Target") as LineEdit
	bpm.grab_focus()
	bpm.text = "180"
	bpm.text_changed.emit(bpm.text)
	_select.chart_changed.emit(_select._chart)
	_check(bpm.text == "180", "late metadata preserves pending BPM")
	_key(KEY_ENTER)
	_check(absf(_select._rate * 170 - 180) < .0001, "exact UI rate " + str(_select._rate))
	await _capture("bpm")
	_select.popups.close()
	if not await _until(func(): return not _select._busy(), "refresh after change"):
		return false
	_original = _select._chart.index
	_select._open_goals()
	var goals: Control = _tools.items.get_child(0)
	goals.get_node("Editor/%Accuracy").value = 10
	goals.get_node("Editor/%Save").pressed.emit()
	if not await _until(func(): return goals.get_node("Rows").get_child_count() == 1, "set exact BPM target"):
		return false
	_tools.close()
	_select._options()
	await _capture("options")
	for button in _tools.items.get_children():
		if button is Button and button.text == "rotation.start":
			button.pressed.emit()
			break
	var rotation_row := _page.get_node("Overlay/Rotation")
	for count in [3, 2]:
		if not await _until(func(): return _page._state == "playing", "rotation start"):
			return false
		if not await _until(func(): return _round.Position().at >= 175, "press"):
			return false
		_touch(true)
		if not await _until(func(): return _round.Position().at >= 430, "release"):
			return false
		_touch(false)
		_check(_page.get_node("Field/Ceiling").visible == (count == 2), "MAX is opt-in")
		if count == 2:
			if not await _until(func(): return _page.get_node("Field/Ceiling").text != "MAX  100.00%", "HUD ceiling"):
				return false
			await _capture("ceiling")
		if not await _until(func(): return _page._state == "results" and rotation_row._rows.size() > 0, "rotation offer"):
			return false
		_check(rotation_row._rows.size() == count, "rotation pool " + str(rotation_row._rows.size()))
		for option in rotation_row._rows:
			_check(option.title.begins_with("Drill") and option.index != _round.Results().index, "filtered candidates")
		if count == 3:
			_check(_round.Results().get("goal_reached", 0.0) == 10, "first target clear on result")
			await _capture("rotation")
			_check(_page.tuning.hud.save({4: {"Ceiling": {"visible": true}}}) == OK, "enable MAX for the next song")
			_key(KEY_1)
			_check(_page._state != "results", "number key starts the first candidate")
	return true

func _review() -> bool:
	var result: Dictionary = _round.Results()
	_check(not result.sections.is_empty() and result.review, "reviewable misses")
	_page.card.analysis_requested.emit()
	var misses := _page.get_node("Overlay/Report").get_node("%Misses") as Control
	await _capture("misses")
	await process_frame
	var rail: Control = misses.get_node("Rail")
	_point(rail, Vector2(.5,.5), true)
	_point(rail, Vector2(.5,.5), false)
	if not await _until(func(): return _page._state == "playing" and _round.Position().clip, "jump from red segment"):
		return false
	var controls := _page.get_node("ReplayControls")
	controls.toggle()
	if not await _until(func(): return _page._state == "replay_paused", "freeze replay"):
		return false
	var trace := controls.get_node("%Trace") as CheckButton
	trace.button_pressed = false
	_check(not _round.ShowPresses, "hide real keys on frozen frame")
	trace.button_pressed = true
	_check(_round.ShowPresses and controls.get_node("%Practice").is_visible_in_tree(), "show trace and shortcut")
	var offsets := controls.get_node("%Offsets") as CheckButton
	_check(offsets.is_visible_in_tree() == _round.Position().has_offsets, "only show timing for real hits")
	offsets.button_pressed = false
	_check(not _round.ShowReplayOffsets and _round.ShowPresses, "independent replay markers")
	offsets.button_pressed = true
	_check(_round.ShowReplayOffsets, "restore offsets while paused")
	await _capture("presses")
	controls.get_node("%Practice").pressed.emit()
	if not await _until(func(): return _page._state == "playing" and _round.Position().loop, "direct practice"):
		return false
	_check(not _round.Position().watch and _round.ManualInput(), "returned control to player")
	_round.Leave()
	if not await _until(func(): return _page._state == "select" and not _select._busy(), "return to original list"):
		return false
	_check(_select.bars.query.text == "Drill" and _select._count == 4 and _select._chart.index == _original,
		"original filters and focus")
	_select._open_goals()
	var rows: Control = _tools.items.get_child(0).get_node("Rows")
	if not await _until(func(): return rows.get_child_count() == 1, "read completed goal"):
		return false
	var target: Dictionary = rows.get_child(0)._goal
	_check(target.achieved > 0 and not target.date.is_empty() and target.best >= 10, "dated goal from history")
	_tools.close()
	_select._open_sections()
	var study: Control = _tools.items.get_child(0)
	if not await _until(func(): return study.get_node("Lanes").visible, "recover the last local mistakes"):
		return false
	var next: Button = study.get_node("Footer/Misses")
	_check(next.visible and not next.disabled and not study._data.misses.is_empty(), "last matching take on chart")
	if next.visible and not next.disabled:
		next.pressed.emit()
		var first: Vector3i = study._data.misses[0]
		_check(study._start <= first.x and study._stop >= first.y, "miss shortcut includes the whole phrase")
	_tools.close()
	return true
