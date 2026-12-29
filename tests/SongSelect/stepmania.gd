extends SceneTree
## Isolated, silent 8-column simfile. Run with a temporary APPDATA and NEKO_ISOLATED_LIBRARY.

var _issues := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(condition: bool, reason: String) -> void:
	if not condition:
		push_error(reason)
		_issues += 1

func _fixture() -> String:
	var folder := ProjectSettings.globalize_path("user://double/")
	DirAccess.make_dir_recursive_absolute(folder)
	var sound := AudioStreamWAV.new()
	var pcm := PackedByteArray()
	pcm.resize(96000)
	sound.mix_rate = 8000
	sound.format = AudioStreamWAV.FORMAT_16_BITS
	sound.data = pcm
	sound.save_to_wav(folder + "silent.wav")
	var file := FileAccess.open(folder + "steps.ssc", FileAccess.WRITE)
	file.store_string("""#TITLE:Double;#MUSIC:silent.wav;#BPMS:0=120;#OFFSET:-0.75;
#NOTEDATA:;#STEPSTYPE:dance-double;#DIFFICULTY:Hard;#METER:9;
#NOTES:
20000001
00000100
00001000
30010000,
00100000
01000000
10000000
00000001;
""")
	file.close()
	return folder

func _capture(name: String) -> void:
	if DisplayServer.get_name() == "headless" or "--capture" not in OS.get_cmdline_user_args():
		return
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://" + name + ".png")

func _run() -> void:
	var home := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if home.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(home + "/"):
		push_error("Use isolated APPDATA")
		quit(1)
		return
	var folder := _fixture()
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	app.get_node("Home").settings.tuning.write({"raw": 0}, "")
	await app._enter_play(folder)
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	var page := app.get_node("Play")
	page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	page._motion = false
	var picker := page.get_node("Select")
	picker._set_motion(false, false)
	var limit := Time.get_ticks_msec() + 6000
	while (picker._busy() or picker._count == 0) and Time.get_ticks_msec() < limit:
		await process_frame
	if picker._count != 1:
		push_error("Missing 8K chart")
		quit(1)
		return
	var option := picker.speed.get_node("%Direction") as OptionButton
	var pause := page.get_node("PauseMenu").speed.get_node("%Direction") as OptionButton
	var lanes := picker.info.get_node("Scores/Keys/Lanes") as Control
	_check(option.selected == 0, "Default follows skin")
	picker.get_node("Surface/Bars/Footer/Speed").pressed.emit()
	option.item_selected.emit(2)
	await process_frame
	await process_frame
	_check(pause.selected == 2 and lanes.upscroll, "Song selection updates pause and preview")
	await _capture("settings")
	picker.get_node("Surface/Bars/Footer/Speed").pressed.emit()
	picker._confirm(false)
	while page._state not in ["playing", "error"] and Time.get_ticks_msec() < limit:
		await process_frame
	if page._state != "playing":
		push_error(page._state + ": " + page.get_node("Overlay/Card/Details").text)
		quit(1)
		return
	var field := page.get_node("Field")
	var round_node := page.get_node("Round")
	_check(round_node.Position().keys == 8 and round_node.ChartFormatName == "Etterna", "8K live session")
	var error_bar := field.get_node("HitError") as Control
	await process_frame
	_check(error_bar.get_rect().get_center().y < field.size.y / 2, "Upscroll hit error placement")
	var key := InputEventKey.new()
	key.keycode = page.shortcuts.lanes(8, true)[0]
	key.physical_keycode = key.keycode
	var tap := InputEventScreenTouch.new()
	var area: Rect2 = field.HudBounds("PlayArea")
	tap.position = field.get_global_transform_with_canvas() * (area.position + area.size * Vector2(0.94, 0.20))
	for pressed in [true, false]:
		key.pressed = pressed
		tap.pressed = pressed
		root.push_input(key, true)
		root.push_input(tap, true)
		_check(field.LanePressed(0) == pressed and field.LanePressed(7) == pressed, "8K keyboard and touch")
	if "--capture" in OS.get_cmdline_user_args():
		while round_node.Position().at < 360 and Time.get_ticks_msec() < limit:
			await process_frame
	await _capture("up")
	if "--capture" in OS.get_cmdline_user_args():
		option.item_selected.emit(1)
		await process_frame
		await _capture("down")
		option.item_selected.emit(2)
	round_node.PauseRound()
	await process_frame
	pause.item_selected.emit(1)
	await process_frame
	_check(option.selected == 1 and not lanes.upscroll, "Pause updates song selection")
	_check(error_bar.get_rect().get_center().y > field.size.y / 2, "Downscroll hit error placement")
	var settings := ConfigFile.new()
	_check(settings.load("user://mania-scroll.cfg") == OK and settings.get_value("display", "direction") == 1, "Saved direction")
	round_node.Leave()
	print("StepMania 8K + scroll direction: ", _issues, " errors")
	quit(int(_issues > 0))
