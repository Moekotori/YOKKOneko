extends SceneTree
## Windows silent round with an eight-second empty intro. Use isolated APPDATA.
var _page: Control
var _deadline: int

func _initialize() -> void:
	_run.call_deferred()

func _chart() -> String:
	var data := PackedByteArray()
	data.resize(160000)
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = 8000
	wav.data = data
	wav.save_to_wav(OS.get_user_data_dir().path_join("silent.wav"))
	var path := OS.get_user_data_dir().path_join("intro.osu")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("""osu file format v14
[General]
Mode: 3
AudioFilename: silent.wav
[Metadata]
Artist: Test
Title: Intro
Creator: Test
Version: 7K
[Difficulty]
CircleSize: 7
[TimingPoints]
0,500,4,1,0,100,1,0
[HitObjects]
256,192,8000,1,0,0:0:0:0:
""")
	file.close()
	return path

func _playing() -> bool:
	while _page._state not in ["playing", "error"] and Time.get_ticks_msec() < _deadline:
		await process_frame
	if _page._state == "playing":
		return true
	push_error("Could not start intro fixture: " + _page._state)
	quit(1)
	return false

func _space(down: bool) -> void:
	var key := InputEventKey.new()
	key.keycode = KEY_SPACE
	key.physical_keycode = KEY_SPACE
	key.pressed = down
	root.push_input(key, true)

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
	var skip := _page.get_node("RoundControls/IntroSkip") as BaseButton
	model.RawInputEnabled = false
	_deadline = Time.get_ticks_msec() + 6000
	while (picker._chart.is_empty() or picker._busy()) and Time.get_ticks_msec() < _deadline:
		await process_frame
	if picker._chart.is_empty():
		quit(1)
		return
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_page._begin(picker._chart.index, picker._chart)
	for source in ["space", "click", "touch", "mouse-forward"]:
		if source != "space":
			_page._motion = source != "mouse-forward"
			_page._retry()
		if not await _playing():
			return
		if not skip.is_visible_in_tree() or skip.disabled or model.IntroSkipMs() < 3000:
			push_error("Expected an available skip after start or retry")
			quit(1)
			return
		if source == "space":
			await create_timer(0.42).timeout
			if DisplayServer.get_name() != "headless":
				await RenderingServer.frame_post_draw
				root.get_texture().get_image().save_png("user://intro.png")
		var point := skip.get_global_transform_with_canvas() * (skip.size / 2)
		if source == "space":
			_space(true)
			_space(false)
		elif source == "touch":
			var touch := InputEventScreenTouch.new()
			touch.position = point
			touch.pressed = true
			root.push_input(touch, true)
			touch.pressed = false
			root.push_input(touch, true)
		else:
			var mouse := InputEventMouseButton.new()
			mouse.position = point
			mouse.button_index = MOUSE_BUTTON_LEFT if source == "click" else MOUSE_BUTTON_XBUTTON2
			mouse.pressed = true
			root.push_input(mouse, true)
			mouse.pressed = false
			root.push_input(mouse, true)
		if _page._state != "skipping" or not field.visible or not skip.disabled or model.SkipIntro():
			push_error("Skip must keep the field and reject a duplicate: " + source)
			quit(1)
			return
		if not await _playing():
			return
		if model.Position().at < 5999 or model.Position().at > 6550 or model.IntroSkipMs() > 0 or model.SkipIntro():
			push_error("Wrong seek position or available twice: " + source)
			quit(1)
			return
		_space(true)
		if not field.LanePressed(3):
			push_error("Space did not return to the centre lane")
			quit(1)
			return
		_space(false)
		if source == "space":
			await create_timer(0.26).timeout
		if source in ["space", "mouse-forward"] and skip.visible:
			push_error("Skip did not finish its exit")
			quit(1)
			return
	model.Leave()
	while _page._state != "select" and Time.get_ticks_msec() < _deadline:
		await process_frame
	print("Intro skip: keyboard, mouse, touch, retry, reduced motion and 7K passed")
	quit(int(_page._state != "select"))
