extends SceneTree
## Short Windows smoke test in an empty profile. No client discovery or music.
var _deadline: int
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, reason: String) -> void:
	if not ok:
		_errors += 1
		push_error(reason)

func _edge(key: Key, pressed: bool, ctrl := false) -> void:
	var event := InputEventKey.new()
	event.keycode = key
	event.physical_keycode = key
	event.pressed = pressed
	event.ctrl_pressed = ctrl
	event.shift_pressed = key == KEY_SHIFT and pressed
	root.push_input(event, true)

func _tap(key: Key, ctrl := false) -> void:
	_edge(key, true, ctrl)
	_edge(key, false, ctrl)

func _pointer(slider: Control, fraction: float, pressed: bool) -> void:
	var event := InputEventMouseButton.new()
	event.button_index = MOUSE_BUTTON_LEFT
	event.position = slider.get_global_transform_with_canvas() * (slider.size * Vector2(fraction, .5))
	event.pressed = pressed
	root.push_input(event, true)

func _controls(page: Node) -> bool:
	# A windowed preview may open behind another app. Drive focus explicitly.
	page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	var bridge := page.get_node("Round")
	var field := page.get_node("Field")
	var controls := page.get_node("ReplayControls")
	_check(controls.visible and controls.get_node("%Mini").visible, "Compact replay controls")
	_check(is_equal_approx(bridge.ReplaySpeed, 1.0), "Opening controls must preserve the initial speed")
	_tap(KEY_DOWN)
	_check(is_equal_approx(bridge.ReplaySpeed, .95), "Down decreases the selected rate")
	_edge(KEY_SHIFT, true)
	_check(is_equal_approx(bridge.ReplayRate, 1.9), "Shift doubles the selected playback rate")
	_edge(KEY_SHIFT, false)
	_check(is_equal_approx(bridge.ReplayRate, .95), "Shift release restores speed")
	_edge(KEY_SHIFT, true)
	page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_OUT)
	_check(is_equal_approx(bridge.ReplayRate, .95), "Focus loss cancels temporary fast-forward")
	_tap(KEY_UP)
	_check(is_equal_approx(bridge.ReplaySpeed, .95), "Ignore replay shortcuts in the background")
	page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_tap(KEY_SPACE)
	if not await _until(func(): return page._state == "replay_paused", "Replay did not freeze on the field"):
		return false
	_check(field.visible and not field.is_processing() and not page.get_node("PauseMenu").visible, "Pause leaves lanes visible")
	_check(controls.get_node("%Panel").is_visible_in_tree(), "Show controls on pause")
	_tap(KEY_H, true)
	_check(not controls.visible, "Hide replay controls")
	_tap(KEY_H, true)
	_check(controls.visible, "Restore replay controls")
	_tap(KEY_RIGHT)
	_tap(KEY_LEFT)
	_tap(KEY_PERIOD)
	if not await _until(func(): return page._state == "replay_paused", "Queued replay steps"):
		return false
	_check(bridge.Position().at == 100 and field.LanePressed(0), "First replay frame has a held key")
	_tap(KEY_PERIOD)
	if not await _until(func(): return page._state == "replay_paused", "Next replay frame"):
		return false
	_check(bridge.Position().at == 400 and not field.LanePressed(0), "Next frame releases the lane")
	_tap(KEY_COMMA)
	if not await _until(func(): return page._state == "replay_paused", "Previous replay frame"):
		return false
	_check(bridge.Position().at == 100 and field.LanePressed(0), "Rewinding restores held lane")
	_check(controls.get_node("%Time").text == "0:00.100   /   0:00.400", "Show milliseconds on short replays")
	_check(controls.get_node("%Panel").get_global_rect().end.y <= controls.get_global_rect().end.y, "Panel fits the safe area")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://replay-controls.png")
	var seek: HSlider = controls.get_node("%Seek")
	_pointer(seek, 0.5, true)
	_check(page._state == "replay_paused" and bridge.Position().at == 100, "Dragging only previews the time")
	_pointer(seek, 0.5, false)
	if not await _until(func(): return page._state == "replay_paused", "Slider release should seek"):
		return false
	_check(absf(bridge.Position().at - 200) <= 2 and field.LanePressed(0), "Slider seeks once and stays paused")
	controls.get_node("%Speed").value = .75
	_check(page._state == "replay_paused" and is_equal_approx(bridge.ReplaySpeed, .75), "Slider preserves paused state")
	controls.get_node("%Rate").pressed.emit()
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_MIDDLE
	for pressed in [true, false]:
		click.pressed = pressed
		root.push_input(click, true)
	if not await _until(func(): return page._state == "playing", "Middle click should resume playback"):
		return false
	_check(not field.get_node("Countdown").visible and is_equal_approx(bridge.ReplayRate, 1.0), "Replay resumes without count-in")
	controls.get_node("%Menu").pressed.emit()
	return true

func _until(condition: Callable, reason: String) -> bool:
	while not condition.call() and Time.get_ticks_msec() < _deadline:
		await process_frame
	if condition.call():
		return true
	push_error(reason)
	quit(1)
	return false

func _text(file: FileAccess, value: String) -> void:
	file.store_32(value.to_utf8_buffer().size())
	file.store_string(value)

func _malody(path: String, hash: String, date: int, flags := 0, level := 2) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	_text(file, "mr format head")
	file.store_32(1)
	for field in [hash, "4K", "Sundial", "Test"]:
		_text(file, field)
	file.store_32(900000 + date % 100000)
	file.store_32(1)
	for i in 5:
		file.store_32(0)
	file.store_32(flags)
	file.store_32(level)
	_text(file, "mr data")
	file.store_32(1)
	file.store_32(2)
	file.store_8(0)
	file.store_32(date)
	file.store_32(0)
	for event in [[100, 1], [400, 2]]:
		file.store_32(event[0])
		file.store_8(event[1])
		file.store_8(0)
	file.close()

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Use fresh temporary APPDATA and matching NEKO_ISOLATED_LIBRARY")
		quit(1)
		return
	_deadline = Time.get_ticks_msec() + 8500
	create_timer(9).timeout.connect(func() -> void: quit(1))
	var preferences := preload("res://app/replay_preferences.gd").new()
	_check(preferences.change(false), "Cannot isolate local game discovery")
	root.size = Vector2i(2560, 1440)
	var folder := profile.path_join("Replays")
	DirAccess.make_dir_recursive_absolute(folder)
	var chart := profile.path_join("demo.mc")
	var pcm := PackedByteArray()
	pcm.resize(12800)
	var sample := AudioStreamWAV.new()
	sample.format = AudioStreamWAV.FORMAT_16_BITS
	sample.mix_rate = 8000
	sample.data = pcm
	sample.save_to_wav(profile.path_join("quiet.wav"))
	FileAccess.open(chart, FileAccess.WRITE).store_string("""{"meta":{"mode":0,"mode_ext":{"column":4},"version":"Another","song":{"title":"Sundial","artist":"Demo"},"audio":"quiet.wav"},
		"time":[{"beat":[0,0,1],"bpm":120}],"note":[{"beat":[0,1,5],"column":0,"endbeat":[0,4,5]}]}""")
	var hash := FileAccess.get_md5(chart)
	for i in 7:
		_malody(folder.path_join("take-%d.mr" % i), hash, 1765000000 + i * 6203,
				[0, 256, 8, 16, 64, 32, 0][i], [2, 0, 1, 2, 3, 2, 2][i])
	_malody(folder.path_join("another.mr"), "a".repeat(32), 1765000000)
	_malody(folder.path_join("duplicate.mr"), hash, 1765000000)
	FileAccess.open(folder.path_join("broken.qr"), FileAccess.WRITE).store_string("invalid")
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	root.files_dropped.emit(PackedStringArray([chart, folder.path_join("take-0.mr"), folder.path_join("take-1.mr")]))
	if not await _until(func(): return app._play != null, "No home drop"):
		return
	var page := app.get_node("Play")
	var selection := page.get_node("Select")
	selection.get_node("Listen").paused = true
	var panel := selection.get_node("Replays")
	var sync := panel.get_node("Sync")
	if not await _until(func(): return panel.visible and panel._total == 2, "Paired batch didn't reach replay library"):
		print(page._state, " ", panel.visible, " ", sync.report)
		return
	_check(not sync.preferences.automatic, "Device preference ignored")
	var folders := panel.get_node("Folders")
	panel.get_node("%Sources").pressed.emit()
	_check(folders.visible, "Open replay folder settings")
	folders.get_node("Choose").dir_selected.emit(folder)
	folders.get_node("Choose").dir_selected.emit(folder)
	preferences.load_device()
	_check(preferences.folders.size() == 1 and not preferences.automatic, "Persist and deduplicate a custom folder")
	folders.items.get_child(0).get_child(1).pressed.emit()
	preferences.load_device()
	_check(preferences.folders.is_empty() and panel._total == 2, "Forget source without dropping copies")
	folders.close()
	root.files_dropped.emit(PackedStringArray([folder]))
	if not await _until(func(): return panel._total == 8, "Folder drop lost replays"):
		print(sync.report)
		return
	_check(sync.report.ready == 7 and sync.report.duplicates == 3 and sync.report.skipped == 1, "Bad import counts")
	_check(panel.get_node("%Rows").get_child_count() == 6, "Expected only one page of controls")
	panel.get_node("%Next").pressed.emit()
	if not await _until(func(): return panel.get_node("%Next").disabled, "Next replay page"):
		return
	panel.get_node("%Tabs/Pending").pressed.emit()
	if not await _until(func(): return panel._total == 1, "Pending chart filter"):
		return
	_check(panel.get_node("%Rows").get_child(0).disabled, "Unmatched replay must stay disabled")
	panel.close()
	var button := selection.get_node("Surface/Details/Scores/Replays")
	_check(button.visible, "Missing per-chart replay entry")
	button.pressed.emit()
	if not await _until(func(): return panel.visible and panel._total == 7, "Chart replay filter"):
		return
	panel.get_node("%Search").text = "Sundial Malody"
	panel._reset()
	if DisplayServer.get_name() != "headless":
		await create_timer(.32).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(profile.path_join("replays.png"))
		if "--preview" in OS.get_cmdline_user_args():
			quit(_errors)
			return
	var first := panel.get_node("%Rows").get_child(0)
	_check(not first.disabled and first.get_node("%Song").text == "Sundial", "Wrong chart in first row")
	_check(first.get_node("%Score").text == "937218", "Missing source score")
	_check(not first._file.begins_with(folder) and FileAccess.file_exists(first._file), "Import did not preserve a private copy")
	var opponent: Button = first.get_node("%Rival")
	_check(opponent.visible and opponent.text == "race.choose", "Imported rival action")
	for label in ["race.selected", "race.choose"]:
		opponent.pressed.emit()
		if not await _until(func(): return opponent.text == label, "Toggle imported rival"):
			return
	await process_frame
	for pressed in [true, false]:
		var click := InputEventMouseButton.new()
		click.position = first.get_global_rect().get_center()
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = pressed
		root.push_input(click, true)
	if not await _until(func(): return page._state == "playing", "Replay did not start"):
		return
	if not await _controls(page):
		return
	if not await _until(func(): return page._state == "paused", "Replay did not pause"):
		return
	page.get_node("PauseMenu").replay_speed_requested.emit()
	var sheet := page.get_node("Sheet")
	var timeline: Control = sheet.items.get_child(0)
	timeline.get_node("%Seek").value = 225
	timeline.get_node("%Play").pressed.emit()
	if not await _until(func(): return page._state == "playing", "Seek did not resume"):
		return
	_check(page.get_node("Round").Position().at >= 225.0, "Replay did not seek into the hold")
	if not await _until(func(): return page._state in ["results", "error"], "Replay did not finish"):
		print(page._state)
		return
	if page._state == "error":
		push_error(page.get_node("Overlay/Card/Details").text)
		quit(1)
		return
	var result: Dictionary = page.get_node("Round").Results()
	_check(page._watching and result.judgement.contains("Malody") and result.accuracy == 100.0, "Wrong replay rules or judgement")
	_check(not result.replay and page.get_node("Catalog").Scores(0, false, 0, 10).total == 0, "Replay wrote a personal score")
	await _check_trial(page, result)
	page.get_node("Overlay/Card/Continue").pressed.emit()
	if not await _until(func(): return page._state == "playing", "Replay again"):
		return
	page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	page._device_command("pause")
	if not await _until(func(): return page._state == "replay_paused", "Controller pause should freeze the replay"):
		return
	_tap(KEY_RIGHT)
	_tap(KEY_ESCAPE)
	if not await _until(func(): return page._state == "select" and not selection._busy(), "Return from replay"):
		return
	selection._browse(3)
	if not await _until(func(): return panel.visible and panel._total == 8, "Replay library not restored"):
		return
	print("Replay selection, import, watch and return: %d errors" % _errors)
	quit(0 if _errors == 0 else 1)

func _check_trial(page: Node, result: Dictionary) -> void:
	var sheet := page.get_node("Sheet")
	var studio := page.get_node("Studio")
	studio.report(result, false)
	for button in sheet.actions.get_children():
		if button.text == "trial.title":
			button.pressed.emit()
			break
	if not studio.trial_active():
		push_error("Missing replay simulation")
		quit(1)
		return
	var trial: Control = studio._trial
	var original_text: String = trial.get_node("%Original/Score").text
	_check(trial.rules.item_count >= 6 and trial.tails.visible, "rule presets and LN simulation")
	trial.offset.value = 10
	trial.offset.value = 200
	var simulated: Dictionary = await trial.get_node("Review").Evaluated
	_check(simulated.score < result.score and trial.get_node("%Original/Score").text == original_text, "recalculate only the copy")
	_check(page.get_node("Round").Results().score == result.score and page.get_node("Catalog").Scores(0, false, 0, 10).total == 0,
		"trial left the replay and score history unchanged")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://review.png")
	trial.reset()
	_check(trial.offset.value == 0 and trial.get_node("%Original/Score").text == trial.get_node("%Simulated/Score").text, "trial reset")
	var fnex := trial._options.labels.find("EZ2AC FNEX") as int
	_check(fnex >= 0, "FNEX is available in the trial")
	if fnex >= 0:
		trial.rules.select(fnex)
		trial.offset.value = 1
		var arcade: Dictionary = await trial.get_node("Review").Evaluated
		_check(not trial.tails.visible and arcade.grades.size() == 5 and arcade.grades[0].grade == "KOOL"
			and arcade.grades[0].count == 1 and arcade.combo == 3 and arcade.score == 1000000
			and Array(arcade.score_details) == [300, 300, 2]
			and page.get_node("Round").Results().score == result.score, "FNEX hold combo without changing the take")
		if DisplayServer.get_name() != "headless":
			await RenderingServer.frame_post_draw
			root.get_texture().get_image().save_png("user://ez2ac-review.png")
		trial.reset()
		_check(trial.tails.visible, "reset returns to the original hold options")
	sheet.close()
	_check(not studio.trial_active(), "closing releases the analysis")
