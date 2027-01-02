extends SceneTree
## Silent shared-output fixture. Use a temporary APPDATA and NEKO_ISOLATED_ROUND.

var _page: Control
var _deadline: int

func _initialize() -> void:
	_run.call_deferred()

func _fixture() -> String:
	var silent := PackedByteArray()
	silent.resize(96000)
	var wav := AudioStreamWAV.new()
	wav.mix_rate = 8000
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.data = silent
	wav.save_to_wav(OS.get_user_data_dir().path_join("silent.wav"))
	var path := OS.get_user_data_dir().path_join("failure.osu")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("""osu file format v14
[General]
Mode: 3
AudioFilename: silent.wav
[Metadata]
Artist: Test
Title: Last chord
Creator: Test
Version: 7K
[Difficulty]
CircleSize: 7
HPDrainRate: 10
[TimingPoints]
0,500,4,1,0,100,1,0
[HitObjects]
""")
	for row in 14:
		for lane in 7:
			if row == 5 and lane == 1:
				file.store_line("109,192,490,128,0,900:0:0:0:0:")
			elif lane == 1 and row in [8, 11]:
				continue
			elif row < 2 or (row + lane) % 3 == 0:
				file.store_line("%d,192,%d,1,0,0:0:0:0:" % [36 + lane * 73, 100 + row * 78])
	file.close()
	return path

func _state(target: String) -> bool:
	while _page._state not in [target, "error"] and Time.get_ticks_msec() < _deadline:
		await process_frame
	if _page._state == target:
		return true
	push_error("Expected %s, got %s (%s)" % [target, _page._state, _page.get_node("Round").Position().get("at", "—")])
	quit(1)
	return false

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
	_page.open(audio, {"mode": 0, "id": "", "hz": 48000, "frames": 0}, {}, _fixture())
	var picker := _page.get_node("Select")
	var model := _page.get_node("Round")
	var field := _page.get_node("Field")
	var overlay := _page.get_node("Overlay")
	var player := overlay.get_node("Entrance") as AnimationPlayer
	model.RawInputEnabled = false
	_deadline = Time.get_ticks_msec() + 7000
	while (picker._chart.is_empty() or picker._busy()) and Time.get_ticks_msec() < _deadline:
		await process_frame
	if picker._chart.is_empty():
		quit(1)
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_page._begin(picker._chart.index, picker._chart)
	if not await _state("playing") or not await _state("results"):
		return
	var result: Dictionary = model.Results()
	player.advance(0.18)
	if player.current_animation != "fall" or overlay.get_node("Failure").visible or overlay.get_node("Card/Heading").text != "play.results":
		push_error("Health should go straight from the field to results")
		quit(1)
		return
	if result.failure != "Health" or not field.HasFall() or field.get_scale().x >= 1.0 or not field.visible or not audio.Running():
		push_error("Missing health outro %s field=%s scale=%s audio=%s" % [result.failure, field.visible, field.get_scale(), audio.Running()])
		quit(1)
		return
	player.seek(0.8, true)
	if not is_equal_approx(player.current_animation_length, 1.5) or not field.HasFall() or \
			not field.visible or overlay.get_node("Card").modulate.a > 0.0:
		push_error("Expected a 1.5 s fall transition with the score sheet still hidden at 0.8 s")
		quit(1)
		return
	var directory := OS.get_environment("NEKO_HP_DIR")
	if directory and DisplayServer.get_name() != "headless":
		player.pause()
		for time in [0.18, 0.63, 1.04, 1.44]:
			player.seek(time, true)
			await RenderingServer.frame_post_draw
			var image := root.get_texture().get_image()
			image.resize(960, 540)
			image.save_png(directory.path_join("fall-%03d.png" % roundi(time * 100)))
		player.play()
	if model.Results().judged != result.judged or model.Results().score != result.score:
		push_error("Judgement advanced during outro")
		quit(1)
		return
	_deadline = Time.get_ticks_msec() + 5000
	_page._retry()
	if not await _state("playing"):
		return
	if field.HasFall() or field.get_scale() != Vector2.ONE or field.rotation != 0 or not field.visible or not audio.Running():
		push_error("Retry leaked the previous field or audio")
		quit(1)
		return
	if not await _state("results"):
		return
	var key := InputEventKey.new()
	key.pressed = true
	key.keycode = KEY_SPACE
	root.push_input(key, true)
	key.pressed = false
	root.push_input(key, true)
	if field.HasFall() or field.visible or overlay.get_node("Failure").visible or overlay.report.visible or _page.get_node("Sheet").visible or overlay.get_node("Card").modulate.a < 1.0:
		push_error("Space should finish the fall without opening analysis")
		quit(1)
		return
	var report := _page.get_node("Overlay/Report")
	overlay.get_node("Card/Analysis").pressed.emit()
	await process_frame
	if not report.visible or report.get_node("%Timing/Bars").visible or not report.get_node("%Timing/Empty").visible:
		push_error("No timing samples on a completely missed chart")
		quit(1)
		return
	if not _press(report, "take.failed"):
		return
	_deadline = Time.get_ticks_msec() + 6000
	while not model.Results().get("replay", "") and Time.get_ticks_msec() < _deadline:
		await process_frame
	await process_frame
	_deadline = Time.get_ticks_msec() + 5000
	if not _press(report, "studio.watch"):
		return
	if not await _state("playing") or not await _state("results"):
		return
	var replay: Dictionary = model.Results()
	if not replay.watched or replay.judged != result.judged or replay.score != result.score:
		push_error("Failed replay advanced past failure %s vs %s" % [replay.judged, result.judged])
		quit(1)
		return
	model.Leave()
	if not await _state("select"):
		return
	print("Health failure: frozen judgement, falling field, retry, skip, manual save, replay cutoff and exit passed")
	quit()

func _press(report: Node, caption: String) -> bool:
	for button: Button in report.actions.get_children():
		if button.text == caption:
			button.pressed.emit()
			return true
	push_error("Missing action " + caption)
	quit(1)
	return false
