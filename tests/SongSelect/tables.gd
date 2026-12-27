extends SceneTree

var _errors := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, reason: String) -> void:
	if not ok:
		push_error(reason)
		_errors += 1

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Use a fresh temporary APPDATA and matching NEKO_ISOLATED_LIBRARY")
		quit(1)
		return
	_check(preload("res://app/replay_preferences.gd").new().change(false), "isolated replay library")
	root.size = Vector2i(2560, 1440)
	var network := "--online" in OS.get_cmdline_user_args()
	create_timer(25 if network else 6).timeout.connect(func() -> void: quit(1))
	var path := ProjectSettings.globalize_path("user://fixture.bme")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("#TITLE Before Dawn\n#ARTIST Sample\n#BPM 130\n#WAV01 fixture.wav\n#00111:0101\n#00118:01\n")
	file.close()
	var sample := AudioStreamWAV.new()
	var pcm := PackedByteArray()
	pcm.resize(1024)
	sample.data = pcm
	sample.save_to_wav("user://fixture.wav")
	var table := ProjectSettings.globalize_path("user://table.json")
	var rows := [{"title": "Before Dawn", "artist": "Sample", "level": "★1", "md5": FileAccess.get_md5(path)}]
	for i in 10:
		rows.append({"title": "Untitled %02d" % i, "artist": "Example", "level": "★1" if i < 8 else "★2",
			"md5": "%032x" % (i + 1)})
	file = FileAccess.open(table, FileAccess.WRITE)
	file.store_string(JSON.stringify(rows))
	file.close()
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	await app._enter_play(path)
	var page := app.get_node("Play")
	var select := page.get_node("Select")
	select.get_node("Listen").paused = true
	var end := Time.get_ticks_msec() + 2400
	while (select._busy() or not select._count) and Time.get_ticks_msec() < end:
		await process_frame
	if not select._count:
		push_error("BMS fixture not selected")
		quit(1)
		return
	select._motion = false
	select.navigation.set_keys(4)
	while select._busy():
		await process_frame
	select.get_node("Popovers/Sources/Tables").pressed.emit()
	var sheet := select.get_node("Tools")
	var tables := select.get_node("Tables")
	var bridge := tables.get_node("Source")
	_check(sheet.visible, "source menu did not open the BMS table")
	tables._import_file(table)
	var reply: Array = await bridge.ReadyTable
	_check(reply[1] == "" and reply[0].total == 11 and reply[0].missing == 10, "installed MD5 match")
	_check(tables._levels.item_count == 2 and tables._after.visible, "two levels and multiple pages")
	_check(bridge.ReadPage(0, true, 0, 7).size == 8 and bridge.ReadPage(1, true, 0, 7).size == 2, "missing per level")
	tables._after.pressed.emit()
	_check(tables._after.disabled and tables._offset == 7, "last page")
	tables._filter.pressed.emit()
	_check(tables._offset == 0 and tables._missing, "missing only")
	tables._filter.pressed.emit()
	await process_frame
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://tables.png")
	var go := tables._songs.get_child(1).get_child(2) as Button
	if go:
		go.pressed.emit()
		while select._busy():
			await process_frame
		_check(not sheet.visible and select.navigation.mode == 0 and select._chart.index == 0, "clear filters and locate")
	else:
		_check(false, "installed song not selectable")
		sheet.close()
	if network:
		select._browse(6)
		for id in [1, 2]:
			tables._load(id)
			reply = await bridge.ReadyTable
			_check(reply[1].is_empty() and reply[0].get("total", 0) > 0, "online table " + str(id))
			print("table ", id, " levels ", tables._levels.item_count, " rows ", reply[0].get("total", 0), " ", reply[1])
		sheet.close()
	print("BMS table browser checks: ", _errors, " errors")
	quit(int(_errors != 0))
