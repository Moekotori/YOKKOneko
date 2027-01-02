extends SceneTree
## Disposable 4K or centre-heavy 7K take. Check search, timing data and persisted
## ratings together without touching the player's profile or opening an endpoint.
var _page: Control
var _round: Node
var _select: Control
var _errors := 0
var _end := 0
var _keys := 7 if "--seven" in OS.get_cmdline_user_args() else 4
var _first_lane := 3 if _keys == 7 else 1

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _until(condition: Callable, message: String) -> bool:
	while not condition.call() and Time.get_ticks_msec() < _end and _page._state != "error":
		await process_frame
	if condition.call():
		return true
	push_error(message + "   " + _page._state + "   " + _select.bars.query.text)
	quit(1)
	return false

func _fixture() -> String:
	var sample := AudioStreamWAV.new()
	var pcm := PackedByteArray()
	pcm.resize(16000 * 4)
	sample.mix_rate = 8000
	sample.format = AudioStreamWAV.FORMAT_16_BITS
	sample.data = pcm
	sample.save_to_wav("user://quiet.wav")
	var notes := []
	for i in 36:
		var item := {"beat": [0, i + 2, 5], "column": _first_lane + i % 2}
		if i % 6 == 0:
			item.endbeat = [0, i + 3, 5]
		notes.append(item)
	var meta := {"mode": 0, "mode_ext": {"column": _keys}, "version": "%dK" % _keys, "audio": "quiet.wav",
		"song": {"title": "Skyline", "artist": "Fixture"}}
	var file := FileAccess.open("user://study.mc", FileAccess.WRITE)
	file.store_string(JSON.stringify({"meta": meta, "time": [{"beat": [0,0,1], "bpm": 120}], "note": notes}))
	file.close()
	return ProjectSettings.globalize_path("user://study.mc")

func _capture(label: String) -> void:
	await process_frame
	await process_frame
	if DisplayServer.get_name() != "headless" and "--capture" in OS.get_cmdline_user_args():
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://" + label + ".png")

func _touch(lane: int, down: bool) -> void:
	var field: Control = _page.get_node("Field")
	var edge := InputEventScreenTouch.new()
	edge.index = lane
	edge.pressed = down
	var stage: Rect2 = field.HudBounds("PlayArea")
	var fraction := (_first_lane + lane + .5) / _keys
	edge.position = field.get_global_transform_with_canvas() * (stage.position + stage.size * Vector2(fraction, .64))
	root.push_input(edge, true)

func _click(control: Control, x: float, down: bool) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.pressed = down
	event.position = control.get_global_transform_with_canvas() * (control.size * Vector2(x, 0.5))
	root.push_input(event, true)

func _button(parent: Node, caption: String) -> bool:
	for item in parent.find_children("*", "Button", true, false):
		if item.text.begins_with(caption):
			item.pressed.emit()
			return true
	push_error("Action missing: " + caption)
	quit(1)
	return false

func _filters() -> bool:
	var tools := _select.get_node("Tools")
	_select.bars.query.text = "bpm>=100"
	_select._options()
	if not _button(tools.items, "patterns.filter"):
		return false
	var form: Control = tools.items.get_node("SkillRanges")
	form._fields[10].text = "9"
	form._fields[11].text = "5"
	form.apply()
	_check(tools.visible and form._fields[10].has_focus(), "reject reversed Jack range")
	form._fields[10].text = "0"
	form._fields[11].text = "40"
	form._fields[16].text = "1.025"
	form._fields[17].text = "1.1"
	tools.status("")
	await _capture("skill-filters")
	form.apply()
	if not await _until(func(): return not _select._busy() and _select._count == 1, "skill + speed"):
		return false
	var match_rate: Button = _select.info.get_node("Info/MatchRate")
	_check(match_rate.visible and is_equal_approx(_select._chart.get("matched_rate", 0.0), 1.025), "matching rate badge")
	await _capture("skill-match")
	match_rate.pressed.emit()
	if not await _until(func(): return not _select._busy() and absf(_select._rate - 1.025) < .00001, "exact match rate"):
		return false
	_select._apply_ranges("bpm>=100 rate=1.025005")
	if not await _until(func(): return not _select._busy() and _select._count == 1, "nearby exact rate"):
		return false
	_check(not match_rate.disabled and "1.025005" in match_rate.text, "distinct rate within one displayed tick")
	_select._apply_ranges("bpm>=100 acc>=98")
	if not await _until(func(): return not _select._busy() and _select._count == 0, "unplayed accuracy"):
		return false
	_select._options()
	var empty_form: Control = tools.items.get_node("SkillRanges")
	_check(empty_form._fields[18].text.to_float() == 98, "reopen empty search")
	if not _button(tools.actions, "ranges.clear"):
		return false
	if not await _until(func(): return not _select._busy() and _select._count == 1, "reset ranges"):
		return false
	_check(_select.bars.query.text == "bpm>=100", "retain existing search")
	return true

func _play() -> bool:
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_page._begin(_select._chart.index, _select._chart)
	if not await _until(func(): return _page._state == "playing", "start"):
		return false
	for i in 36:
		var at := 200 + i * 100 + roundi(24 * sin(i * 1.4))
		if not await _until(func(): return _page._state != "playing" or _round.Position().at >= at, "input"):
			return false
		if _page._state != "playing":
			push_error("Take ended before note %d (%s)" % [i, _page._state])
			quit(1)
			return false
		if i % 6 == 1:
			_touch(0, false)
		_touch(i % 2, true)
		if i == 0 and not _page.get_node("Field").LanePressed(_first_lane):
			push_error("First touch did not reach lane %d" % (_first_lane + 1))
			quit(1)
			return false
		if i % 6 != 0:
			_touch(i % 2, false)
	return await _until(func(): return _page._state == "results", "finish")

func _review() -> bool:
	var result: Dictionary = _round.Results()
	_check(result.get("ssr", []).size() == 8 and result.has_offsets, "saved SSR and timing")
	print("Take ", result.accuracy, "   ", result.get("ssr"))
	_page.card.analysis_requested.emit()
	var sheet := _page.get_node("Sheet")
	var report := _page.get_node("Overlay/Report")
	var history := report.get_node("%History")
	var cursor: int = history.selected
	if not _button(report.actions, "scatter.title"):
		return false
	await process_frame
	await process_frame
	var plot: Control = report.get_node("OffsetPlot")
	_check(not sheet.visible and not report.get_node("%Scroll").visible and not report.actions.is_visible_in_tree(),
		"standalone scatter page")
	var graph: Control = plot.get_node("%Graph")
	await _capture("scatter-all")
	var n: int = plot._values[0].text.to_int()
	_check(n >= 20 and plot.kind.visible, "offset samples and tails")
	var hover := InputEventMouseMotion.new()
	hover.position = graph.get_global_transform_with_canvas() * graph._area().get_center()
	root.push_input(hover, true)
	_check(not graph.get_node("Guide")._caption.is_empty() and graph._mark.is_empty() and
		plot._values[0].text.to_int() == n, "hover reads axes without selecting a hit or changing the range")
	await _capture("scatter-hover")
	hover.position = Vector2(8, 8)
	root.push_input(hover, true)
	_check(graph.get_node("Guide")._caption.is_empty(), "scatter hover clears on exit")
	var batches: Array = plot._data.Marks(-1, 0, graph._area(), graph._limit)
	for batch: PackedVector2Array in batches:
		if batch.size() >= 2:
			var at := (batch[0] + batch[1]) * 0.5
			for pressed: bool in [true, false]:
				var event := InputEventScreenTouch.new()
				event.pressed = pressed
				event.position = graph.get_global_transform_with_canvas() * at
				root.push_input(event, true)
			_check(not graph._mark.is_empty(), "touch an individual offset")
			await _capture("scatter-point")
			break
	_click(graph, .78, true)
	_check(not graph._drag and not graph._pending and not graph._mark.is_empty(),
		"holding a click keeps the prior hit and schedules no empty range")
	_click(graph, .25, false)
	await _capture("skill-plot")
	var partial: int = plot._values[0].text.to_int()
	_check(partial > 0 and partial < n, "reverse range drag")
	plot.lane.select(_first_lane + 1)
	plot.lane.item_selected.emit(_first_lane + 1)
	plot.kind.select(2)
	plot.kind.item_selected.emit(2)
	_check(plot._values[0].text.to_int() < partial, "lane and tail filter")
	plot.get_node("%Reset").pressed.emit()
	_check(plot._values[0].text.to_int() > 0, "all tails")
	if not _button(plot, "trial.return"):
		return false
	_check(report.visible and report.get_node("%Scroll").visible and not report.has_node("OffsetPlot"),
		"back restores analysis")
	for keyboard in [true, false]:
		if not _button(report.actions, "scatter.title"):
			return false
		await process_frame
		if keyboard:
			root.size = Vector2i(1280,720)
			TranslationServer.set_locale("en")
			await _capture("scatter-small")
			var key := InputEventKey.new()
			key.keycode = KEY_ESCAPE
			key.pressed = true
			root.push_input(key, true)
			key.pressed = false
			root.push_input(key, true)
		else:
			var mouse := InputEventMouseButton.new()
			mouse.button_index = MOUSE_BUTTON_XBUTTON1
			mouse.pressed = true
			root.push_input(mouse, true)
			mouse.pressed = false
			root.push_input(mouse, true)
		_check(report.visible and not report.has_node("OffsetPlot") and history.selected == cursor,
			"return from scatter keeps the analysis cursor")
	root.size = Vector2i(2560,1440)
	TranslationServer.set_locale("zh_CN")
	if not _button(report.actions, "SSR"):
		return false
	await _capture("skill-round")
	_check(sheet.items.get_child_count() >= 8, "score axes")
	sheet.close()
	_round.Leave()
	return await _until(func(): return _page._state == "select" and not _select._busy(), "return to selection")

func _profile() -> void:
	_select._apply_ranges("acc>=0 rate=1.025 jack>=0")
	if not await _until(func(): return not _select._busy() and _select._count == 1, "saved accuracy"):
		return
	var profile := _page.get_node("Profile")
	_page._open_profile(false)
	var response: Array = await profile.get_node("Model").SkillsLoaded
	var data: Dictionary = response[0]
	var other := "rating4" if _keys == 7 else "rating7"
	_check(data.get("rating%d" % _keys, {}).get("rows", []).size() == 7 and not data.has(other),
		"persisted seven axes")
	var view := profile.get_node("View")
	if not _button(view.actions, "%dK" % _keys):
		return
	await _capture("skill-rating")
	_check(view.items.get_child_count() >= 8, "player rating rows")
	for locale in ["en", "ja", "ko", "zh_CN"]:
		TranslationServer.set_locale(locale)
		await process_frame
		_check(view.items.size.x <= view.get_node("Panel").size.x, "player rating width " + locale)
	view.close()
	print("Skill study UI: ", _errors, " errors")
	quit(int(_errors > 0))

func _run() -> void:
	var home := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if home.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(home + "/"):
		push_error("Use isolated temporary APPDATA and NEKO_ISOLATED_LIBRARY")
		quit(1)
		return
	preload("res://app/replay_preferences.gd").new().change(false)
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	await app._enter_play(_fixture())
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	_page = app.get_node("Play")
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_page._motion = false
	_select = _page.get_node("Select")
	_select._set_motion(false, false)
	_round = _page.get_node("Round")
	_end = Time.get_ticks_msec() + 14000
	if not await _until(func(): return not _select._busy() and _select._count == 1, "fixture"):
		return
	if await _filters() and await _play() and await _review():
		await _profile()
