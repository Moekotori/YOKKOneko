extends SceneTree
## Use an empty APPDATA. Exercise the Windows player with a silent virtual track.
func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	if OS.get_environment("NEKO_ISOLATED_ROUND") != "1" or DirAccess.dir_exists_absolute("user://song-select"):
		quit(1)
		return
	var width := int(OS.get_environment("NEKO_KEYS")) if OS.has_environment("NEKO_KEYS") else 20
	var path := ProjectSettings.globalize_path("user://test.osu")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("""osu file format v14
[General]
Mode: 3
AudioFilename: virtual
[Metadata]
Title:Silent Mania
Artist:Fixture
Version:Wide
[Difficulty]
CircleSize:%d
[TimingPoints]
0,500,4,2,1,50,1,0
[HitObjects]
""" % width)
	for i in width:
		file.store_line("%d,192,%d,1,0,0:0:0:0:" % [floori((i + 0.5) * 512 / width), 1500 + i * 60])
	file.close()
	root.size = Vector2i(2560, 1440)
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	await app._enter_play(path)
	var play := app.get_node("Play")
	var select := play.get_node("Select")
	var deadline := Time.get_ticks_msec() + 4500
	while (select._chart.is_empty() or select._busy()) and Time.get_ticks_msec() < deadline:
		await process_frame
	if select._chart.get("keys", 0) != width:
		printerr("Selection mismatch: ", select._chart.get("layout"))
		quit(1)
		return
	var chart: Dictionary = select._chart.duplicate()
	play.get_node("Studio").settings.write({"raw": 0}, chart.identity)
	await play._begin(chart.index, chart)
	while play._state not in ["playing", "error"] and Time.get_ticks_msec() < deadline:
		await process_frame
	if play._state != "playing":
		printerr("Open failed: ", play._state, play.get_node("Overlay/Card/Details").text)
		quit(1)
		return
	var field := play.get_node("Field")
	var keys: PackedInt32Array = play.shortcuts.lanes(width, true)
	for down in [true, false]:
		for code in keys:
			var event := InputEventKey.new()
			event.keycode = code
			event.physical_keycode = code
			event.pressed = down
			root.push_input(event, true)
		await create_timer(0.045).timeout
		for i in width:
			if field.LanePressed(i) != down:
				printerr("Lane mismatch: ", i, " down=", down, " raw=", field.RawLaneMask())
				quit(1)
				return
	if DisplayServer.get_name() != "headless":
		await create_timer(1.58).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://mania.png")
	print("Mania ", width, "K passed selection, launch and all simulated presses/releases")
	quit()
