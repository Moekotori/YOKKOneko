extends SceneTree
## Silent 7K autoplay. Exercise the actual scene, keyboard and pause menu with isolated APPDATA.
const FirstChord := preload("res://../tests/SongSelect/first_chord.gd")
var _profile_chord := "--first-chord" in OS.get_cmdline_user_args()
var _momo := "--momo" in OS.get_cmdline_user_args()
var _page: Control
var _deadline: int
var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _chart() -> String:
	var silence := PackedByteArray()
	silence.resize(160000)
	var audio := AudioStreamWAV.new()
	audio.format = AudioStreamWAV.FORMAT_16_BITS
	audio.mix_rate = 8000
	audio.data = silence
	audio.save_to_wav(OS.get_user_data_dir().path_join("silent.wav"))
	var path := OS.get_user_data_dir().path_join("first-chord.osu" if _profile_chord else "autoplay.osu")
	var chart := FileAccess.open(path, FileAccess.WRITE)
	var keys := 4 if _momo and "--four" in OS.get_cmdline_user_args() else 7
	chart.store_string("""osu file format v14
[General]
Mode: 3
AudioFilename: silent.wav
[Metadata]
Artist: Test
Title: Autoplay
Creator: Test
Version: %dK
[Difficulty]
CircleSize: %d
[TimingPoints]
0,500,4,1,0,100,1,0
[HitObjects]
""" % [keys, keys])
	chart.store_string(FirstChord.NOTES if _profile_chord else """32,192,8000,1,0,0:0:0:0:
256,192,8000,128,0,9500:0:0:0:0:
480,192,9000,1,0,0:0:0:0:
""")
	chart.close()
	return path

func _state(expected: String) -> bool:
	while _page._state not in [expected, "error"] and Time.get_ticks_msec() < _deadline:
		await process_frame
	if _page._state == expected:
		return true
	push_error("Expected %s, got %s. %s" % [expected, _page._state, _page.get_node("Overlay/Card/Details").text])
	quit(1)
	return false

func _key(key: Key, ctrl := false) -> void:
	_edge(key, true, ctrl)
	_edge(key, false, ctrl)

func _edge(key: Key, pressed: bool, ctrl := false) -> void:
	var event := InputEventKey.new()
	event.pressed = pressed
	event.keycode = key
	event.physical_keycode = key
	event.ctrl_pressed = ctrl
	root.push_input(event, true)

func _mouse(button: MouseButton) -> void:
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.pressed = pressed
		event.button_index = button
		event.position = root.size * .5
		root.push_input(event, true)

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND"):
		quit(1)
		return
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var audio := load("res://app/WindowsAudio.cs").new() as Node
	root.add_child(audio)
	audio.SetGain(0.0)
	_page = load("res://pages/play/play.tscn").instantiate()
	root.add_child(_page)
	_page.open(audio, {"mode": 0, "id": "", "hz": 48000, "frames": 0}, {}, _chart())
	var picker := _page.get_node("Select")
	var model := _page.get_node("Round")
	var field := _page.get_node("Field")
	var controls := _page.get_node("ReplayControls")
	var mods := _page.get_node("Mods/Model")
	_deadline = Time.get_ticks_msec() + (9500 if _momo else 6500)
	while (picker._chart.is_empty() or picker._busy()) and Time.get_ticks_msec() < _deadline:
		await process_frame
	if picker._chart.is_empty():
		quit(1)
		return
	var index: int = picker._chart.index
	mods.ResetMods()
	if not _momo:
		mods.ToggleMod("autoplay")
	_page._begin(index, picker._chart)
	if not await _state("playing"):
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_check(model.IntroSkipMs() > 0, "Skippable intro")
	if _momo:
		var live: Dictionary = model.Position()
		_check(live.momo and not live.watch and not live.automatic and not _page._watching,
				"Model uses a solo round without replay or Auto")
		_mouse(MOUSE_BUTTON_LEFT)
		_check(not controls.visible and not controls._active, "No replay mouse controls")
		_key(KEY_SPACE)
		if not await _state("playing"):
			return
		_check(model.Position().at >= 5900 and not controls.visible, "Space skips the intro")
		while _page._state == "playing" and model.Position().at < 8300 and Time.get_ticks_msec() < _deadline:
			await process_frame
		var held_lane := 2 if live.keys == 4 else 3
		var holding: bool = field.LanePressed(held_lane)
		_key(KEY_ESCAPE)
		if not await _state("paused"):
			return
		var menu := _page.get_node("PauseMenu")
		_check(menu.get_node("%Preparation").visible and not menu._replay and model.Position().pauses == 1,
				"Normal pause menu, count-in and pause counter")
		menu.preparation_changed.emit(500)
		menu.get_node("%Continue").pressed.emit()
		if not await _state("playing"):
			return
		_check(model.Position().countdown_ms > 0 and not controls.visible, "Resume countdown")
		_check(not holding or field.LanePressed(held_lane), "Restore the model's held lane during countdown")
		if not await _state("results"):
			return
		var summary: Dictionary = model.Results()
		var status: Label = _page.get_node("Overlay/Card/Chart/Status")
		_check(summary.momo and not status.visible and status.text.is_empty() and status.tooltip_text.is_empty(),
				"No performer subtitle on local model results")
		_check(not summary.watched and not summary.from_replay and not summary.replay and not summary.review and
				_page.get_node("Catalog").Scores(index, false, 0, 5).total == 0, "No personal score")
		_page.get_node("Overlay/Card/Continue").pressed.emit()
		if not await _state("playing"):
			return
		_check(model.Position().momo and not model.Position().watch and model.Position().at < 3000, "Solo retry")
		print("Model solo · ", summary.accuracy, "% · held across pause ", holding, " · errors ", _errors)
		quit(int(_errors != 0))
		return
	_check(controls.get_node("%Mini").text.contains(tr("mods.AD")), "Autoplay badge")
	_key(KEY_SPACE)
	if not await _state("replay_paused"):
		return
	_check(model.Position().at < 3000 and not audio.Running() and field.visible and not field.is_processing(),
		"Space freezes the intro without skipping it or hiding the lanes")
	_check(controls.get_node("%Panel").is_visible_in_tree() and not controls.get_node("%Trace").is_visible_in_tree(),
		"Autoplay does not offer recorded traces")
	if _profile_chord:
		var probe := FirstChord.new()
		_check(await probe.measure(model, field, controls, _state), "Measure a first chord and its repeat")
		_key(KEY_ESCAPE)
		if await _state("select"):
			quit(int(_errors != 0))
		return
	_key(KEY_PERIOD)
	if not await _state("replay_paused"):
		return
	_check(model.Position().at == 8000 and field.LanePressed(0) and field.LanePressed(3), "Step to a chord")
	_key(KEY_LEFT)
	if not await _state("replay_paused"):
		return
	_check(model.Position().at == 3000 and not field.LanePressed(3), "Rewind clears the held lane")
	_key(KEY_RIGHT)
	controls.get_node("%AheadOne").pressed.emit()
	if not await _state("replay_paused"):
		return
	_check(model.Position().at == 9000 and field.LanePressed(3) and field.LanePressed(6), "Queue relative seeks")
	_key(KEY_COMMA)
	if not await _state("replay_paused"):
		return
	_check(model.Position().at == 8045 and not field.LanePressed(0) and field.LanePressed(3), "Back to tap release")
	controls.get_node("%Speed").value = .75
	_check(is_equal_approx(model.ReplayRate, .75) and not audio.Running(), "Adjust speed while paused")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://autoplay-controls.png")
	_mouse(MOUSE_BUTTON_MIDDLE)
	if not await _state("playing"):
		return
	_check(not field.get_node("Countdown").visible and model.Position().at >= 8045, "Immediate autoplay resume")
	_key(KEY_UP)
	_check(is_equal_approx(model.ReplayRate, .8), "Live rate adjustment")
	controls.get_node("%Menu").pressed.emit()
	if not await _state("paused"):
		return
	var menu := _page.get_node("PauseMenu")
	_check(not menu.get_node("%Preparation").visible and not menu.get_node("%Offset").visible,
		"No manual preparation or offset editing")
	menu.get_node("%Options").pressed.emit()
	var timeline: Control = _page.get_node("Sheet").items.get_child(0)
	_check(not timeline.get_node("%Trace").is_visible_in_tree() and
		not timeline.get_node("%Offsets").is_visible_in_tree() and model.Position().replay_density.size() > 0,
		"Autoplay timeline uses generated input density")
	timeline.get_node("%Seek").value = 9300
	timeline.get_node("%Play").pressed.emit()
	if not await _state("playing"):
		return
	_check(model.Position().at >= 9300 and is_equal_approx(model.ReplaySpeed, .8), "Seek via full pause menu")
	if not await _state("results"):
		return
	var result: Dictionary = model.Results()
	_check(_page.get_node("Overlay/Card/Chart/Status").text == tr("mods.AD"), "Builtin autoplay subtitle")
	_check(result.accuracy == 100.0 and not result.from_replay and result.watched and not result.review and not result.replay,
		"Generated input gets its own result without a saved replay")
	_check(_page.get_node("Overlay/Card/Heading").text == "play.results" and
		_page.get_node("Catalog").Scores(index, false, 0, 5).total == 0, "Autoplay never records a personal score")
	_page.get_node("Overlay/Card/Continue").pressed.emit()
	if not await _state("playing"):
		return
	_check(model.Position().at < 3000 and is_equal_approx(model.ReplaySpeed, .8), "Retry from the beginning")
	# The offscreen window may lose focus during the results animation.
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_edge(KEY_SHIFT, true)
	_mouse(MOUSE_BUTTON_XBUTTON2)
	if not await _state("playing"):
		return
	_check(model.Position().at >= 4799 and model.Position().at < 5800 and is_equal_approx(model.ReplayRate, 1.6),
		"Skip preserves temporary fast-forward and two seconds of approach")
	_edge(KEY_SHIFT, false)
	_check(is_equal_approx(model.ReplayRate, .8), "Release Shift after intro skip")
	_key(KEY_ESCAPE)
	_check(_page._state == "loading", "Esc leaves the restarted autoplay round")
	if not await _state("select"):
		return
	while picker._busy() and Time.get_ticks_msec() < _deadline:
		await process_frame
	mods.ToggleMod("cinema")
	_page._begin(index, picker._chart)
	if not await _state("playing"):
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_check(model.Cinema() and not controls.visible and is_equal_approx(model.ReplaySpeed, 1.0),
		"Cinema starts clean with a new viewing rate")
	_mouse(MOUSE_BUTTON_LEFT)
	_check(controls.visible, "Click to show cinema controls")
	_key(KEY_H, true)
	_check(not controls.visible, "Hide cinema controls")
	_key(KEY_H, true)
	_check(controls.visible, "Restore cinema controls")
	_key(KEY_SPACE)
	if not await _state("replay_paused"):
		return
	_key(KEY_SPACE)
	if not await _state("playing"):
		return
	_check(not controls.visible, "Cinema hides the panel on resume")
	for pressed in [true, false]:
		var tap := InputEventScreenTouch.new()
		tap.pressed = pressed
		tap.position = root.size * .5
		root.push_input(tap, true)
	_check(controls.visible, "Touch to show cinema controls")
	controls.get_node("%Menu").pressed.emit()
	if not await _state("paused"):
		return
	_key(KEY_SPACE)
	if not await _state("playing"):
		return
	_check(not controls.visible and not field.get_node("Countdown").visible,
		"Cinema also hides the panel when resuming from the full pause menu")
	_key(KEY_RIGHT)
	_check(_page._state == "seeking", "Cinema can jump while playing")
	_key(KEY_ESCAPE)
	if not await _state("select"):
		return
	print("Autoplay playback controls: %d errors" % _errors)
	quit(int(_errors != 0))
