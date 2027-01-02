extends SceneTree
## A silent, two-stage BMS course. The second stage is in the managed ZIP store
## but has not been registered. No HTTP request is needed for this test.

var loose := ""
var archive := ""
var page: Node
var limit := 0

func _initialize() -> void:
	_run.call_deferred()

func _wait(predicate: Callable, reason: String) -> bool:
	while not predicate.call() and Time.get_ticks_msec() < limit and page._state != "error":
		await process_frame
	if predicate.call():
		return true
	push_error("%s / %s / %s / %s" % [reason, page._state, page.get_node("Dan/Frame/Status").text,
		page.get_node("Overlay/Card/Details").text])
	quit(1)
	return false

func _click(button: Control) -> void:
	for down in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = button.get_global_transform() * (button.size * 0.5)
		event.pressed = down
		event.button_index = MOUSE_BUTTON_LEFT
		root.push_input(event, true)

func _capture(name: String) -> void:
	if "--capture" in OS.get_cmdline_user_args() and DisplayServer.get_name() != "headless":
		await create_timer(0.25).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://bms-" + name + ".png")

func _tap(model: Node, key: Key, at: int) -> bool:
	if not await _wait(func(): return model.Position().at >= at - 7, "input window"): return false
	for down in [true, false]:
		var event := InputEventKey.new()
		event.physical_keycode = key
		event.pressed = down
		root.push_input(event, true)
		if down:
			var field := page.get_node("Field")
			print("BMS tap ", key, " at ", model.Position().at, " lane ", field.LanePressed(0 if key == KEY_Z else 7),
				" raw mask ", field.RawLaneMask())
		await process_frame
	return true

func _fixture() -> String:
	var source := OS.get_user_data_dir().path_join("bms-source")
	DirAccess.make_dir_recursive_absolute(source)
	var sample := AudioStreamWAV.new()
	var pcm := PackedByteArray()
	pcm.resize(3200)
	sample.format = AudioStreamWAV.FORMAT_16_BITS
	sample.mix_rate = 8000
	sample.data = pcm
	sample.save_to_wav(source.path_join("quiet.wav"))
	var text := "#TITLE %s\n#ARTIST YOKKO Test\n#PLAYER 1\n#BPM 240\n#RANK %d\n#WAV01 quiet.wav\n#00016:01\n#00019:0001\n"
	var first := text % ["Quiet Coast", 3]
	var second := text % ["Sunlit Water", 1]
	var file := FileAccess.open(source.path_join("a.bme"), FileAccess.WRITE)
	file.store_string(first)
	file.close()
	var base := OS.get_user_data_dir().path_join("song-select")
	var tables := base.path_join("tables")
	DirAccess.make_dir_recursive_absolute(tables)
	file = FileAccess.open(tables.path_join("table-0.json"), FileAccess.WRITE)
	file.store_string(JSON.stringify({"name":"Test SP", "course":[[{"name":"初段",
		"md5":[first.md5_text(), second.md5_text()]}]],"folders":[{"name":"SP", "songs":[
		{"title":"Quiet Coast", "md5":first.md5_text()}, {"title":"Sunlit Water", "md5":second.md5_text()}]}]}))
	file.close()
	var folder := base.path_join("Downloads/bms-" + second.md5_text())
	if "--import" in OS.get_cmdline_user_args():
		folder = OS.get_user_data_dir().path_join("manual")
		DirAccess.make_dir_recursive_absolute(folder)
		loose = folder.path_join("sabun.bme")
		file = FileAccess.open(loose, FileAccess.WRITE)
		file.store_string(second)
		file.close()
		second = text % ["Sunlit Water [NORMAL]", 3]
	archive = folder.path_join("stage.zip")
	DirAccess.make_dir_recursive_absolute(folder)
	var zip := ZIPPacker.new()
	zip.open(archive)
	zip.start_file("b.bme")
	zip.write_file(second.to_utf8_buffer())
	zip.close_file()
	zip.start_file("quiet.wav")
	zip.write_file(FileAccess.get_file_as_bytes(source.path_join("quiet.wav")))
	zip.close_file()
	zip.close()
	return source

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_DAN") or OS.get_environment("NEKO_ISOLATED_DAN") != OS.get_environment("APPDATA"):
		push_error("Set NEKO_ISOLATED_DAN to a fresh temporary APPDATA")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	TranslationServer.set_locale("zh_CN")
	var audio := load("res://app/WindowsAudio.cs").new() as Node
	root.add_child(audio)
	audio.SetGain(0)
	page = load("res://pages/play/play.tscn").instantiate()
	root.add_child(page)
	page.open(audio, {"mode":0,"id":"","hz":48000,"frames":0}, {}, _fixture())
	page.tuning.write({"raw":0,"music":0,"hits":0},"")
	var picker := page.get_node("Select")
	var model := page.get_node("Round")
	model.RawInputEnabled = false
	var dan := page.get_node("Dan")
	var list := dan.get_node("Frame/Courses")
	var header := dan.get_node("Frame/Header")
	var menu := header.get_node("Series") as OptionButton
	var packs := dan.get_node("Frame/Packs")
	var detail := dan.get_node("Frame/Detail")
	limit = Time.get_ticks_msec() + 5000
	if not await _wait(func(): return not picker._busy() and picker._chart.has("index"), "source"): return
	picker.dan_requested.emit(-1, false)
	if not await _wait(func(): return packs.browsing(), "open"): return
	_click(header.get_node("Keys/Bms"))
	if not await _wait(func(): return header._series.has("BMS · Test SP") and not header._series.has("REFORM"), "BMS filter"): return
	await _capture("grades")
	_click(packs.get_node("Shelf/Rows").get_child(0).get_node("Contents"))
	if not await _wait(func(): return packs.get_node("BmsSongs").visible, "song list"): return
	await _capture("songs")
	_click(packs.get_node("BmsSongs/Back"))
	menu.select(header._series.find("BMS · YOKKO SP") + 1)
	menu.item_selected.emit(menu.selected)
	if dan.get_node("Bridge").MissingPackageCount() != 12:
		push_error("24 charts should require 12 different works")
		quit(1)
		return
	menu.select(header._series.find("BMS · GENOSIDE 2018 発狂") + 1)
	menu.item_selected.emit(menu.selected)
	await process_frame
	var mixed := packs.get_node("Shelf/Rows").get_child(0)
	if mixed._keys.size() != 1:
		push_error("Three sabun must not enqueue their base works")
		quit(1)
		return
	_click(mixed.get_node("Contents"))
	if not await _wait(func(): return packs.get_node("BmsSongs").visible, "sabun list"): return
	await _capture("differences")
	_click(packs.get_node("BmsSongs/Back"))
	menu.select(header._series.find("BMS · Test SP") + 1)
	menu.item_selected.emit(menu.selected)
	await process_frame
	var row := packs.get_node("Shelf/Rows").get_child(0)
	if packs._total != 1 or list._count != 0 or row.id >= 0 or row._keys.size() != 1:
		push_error("Only the missing work should be requested")
		quit(1)
		return
	if "--archives" in OS.get_cmdline_user_args():
		_click(row.get_node("Contents"))
		var path := ProjectSettings.globalize_path("res://../tests/Dans/fixtures/mixed.rar").simplify_path()
		root.files_dropped.emit(PackedStringArray([path, path]))
		limit = Time.get_ticks_msec() + 4500
		if not await _wait(func(): return detail.visible and list._count == 1 and header.keys == 0, "4K RAR from BMS filter"): return
		if not detail.get_node("Name").text.contains("Aurora"):
			push_error("Did not focus the imported non-BMS course")
			quit(1)
			return
		await _capture("rar")
		_click(detail.get_node("Start"))
		if not await _wait(func(): return page._state == "playing", "RAR nested OSZ play"): return
		print("RAR nested OSZ started ", model.Position().title)
		model.Leave()
		quit(0)
		return
	if loose:
		_click(row.get_node("Contents"))
		var panel := packs.get_node("BmsSongs")
		var importer := dan.get_node("Frame/Import")
		_click(importer)
		if not await _wait(func(): return importer.busy(), "import menu"): return
		await _capture("import")
		importer.get_popup().hide()
		await process_frame
		root.files_dropped.emit(PackedStringArray([archive + ".rar"]))
		if not await _wait(func(): return panel.visible and importer.get_node("Report").visible, "invalid drop"): return
		if panel._grade.installed != 1 or not importer.get_node("Report").text.contains("RAR"):
			push_error("Failed import lost progress or format hint")
			quit(1)
			return
		root.files_dropped.emit(PackedStringArray([loose]))
		if not await _wait(func(): return panel.visible and panel._grade.stages[1].missing_samples, "missing samples"): return
		if panel._grade.installed != 1 or list._count != 0:
			push_error("A silent sabun must not unlock a course")
			quit(1)
			return
		await _capture("partial")
		if "--7z" in OS.get_cmdline_user_args():
			var path := ProjectSettings.globalize_path("res://../tests/Dans/fixtures/mixed.7z").simplify_path()
			root.files_dropped.emit(PackedStringArray([path]))
		else:
			importer.get_node("Choose").files_selected.emit(PackedStringArray([archive]))
	else:
		_click(row.get_node("Get"))
	limit = Time.get_ticks_msec() + 5000
	if not await _wait(func(): return detail.visible and list._count == 1 and packs._total == 0, "activate installed ZIP"): return
	if loose:
		var importer := dan.get_node("Frame/Import")
		await _capture("ready")
		importer.get_popup().index_pressed.emit(3)
		if not await _wait(func(): return detail.visible and list._count == 1 and importer.get_node("Report").visible, "rescan"): return
		if not importer.get_node("Report").text.contains("没有新增"):
			push_error("Rescan counted an installed chart again")
			quit(1)
			return
	print("BMS imported ", detail.get_node("Name").text)
	if not loose:
		await _capture("ready")
	# Listening to a later stage must not let a challenge skip the opener.
	detail.get_node("Tracks").move(1)
	_click(detail.get_node("Start"))
	if not await _wait(func(): return page._state == "playing", "stage 1"): return
	var first: Dictionary = model.Position()
	if first.title != "Quiet Coast" or first.layout != "7K+1S" or first.dan.stages != 2 or first.dan.gauge != 100.0:
		push_error("Incorrect first stage " + str(first))
		quit(1)
		return
	print("Stage 1 ", first.layout, " ", first.dan.judge, " gauge ", first.dan.gauge)
	await _capture("playing")
	var manual := "--tap" in OS.get_cmdline_user_args()
	limit = Time.get_ticks_msec() + 6800
	if manual and not await _tap(model, KEY_L, 500): return
	if not await _wait(func(): return page._state == "playing" and model.Position().title == "Sunlit Water", "continuous stage 2"): return
	var second: Dictionary = model.Position()
	if second.dan.gauge >= 100 or second.dan.gauge <= 0 or second.dan.songs[0].number != 2 or first.dan.judge == second.dan.judge:
		push_error("Missing gauge, stage or rank change " + str(second))
		quit(1)
		return
	print("Stage 2 ", second.layout, " ", second.dan.judge, " gauge ", second.dan.gauge)
	if "--finish" in OS.get_cmdline_user_args():
		limit = Time.get_ticks_msec() + 6400
		if manual:
			if not await _tap(model, KEY_Z, 0): return
			if not await _tap(model, KEY_L, 500): return
		if not await _wait(func(): return page._state == "results", "final verdict"): return
		var result: Dictionary = model.Results().dan
		var expected: bool = (result.songs[0].miss == 1 and result.songs[1].miss == 0 and result.gauge > 97.0) \
				if manual else is_equal_approx(result.gauge, 88.0)
		if not result.passed or result.songs.size() != 2 or not expected \
				or result.songs[0].title != first.title or result.songs[1].title != second.title:
			push_error("Incorrect grade results " + str(result))
			quit(1)
			return
		print("Full BMS course ", result.verdict, " ", result.songs.size(), " songs gauge ", result.gauge)
		await _capture("results")
	else:
		page._retry()
		if not await _wait(func(): return page._state == "playing" and model.Position().title == "Quiet Coast", "retry entire course"): return
	model.Leave()
	if not await _wait(func(): return not dan.returning and detail.is_visible_in_tree(), "return to course"): return
	print("BMS grade import, scratch, gauge carry and return passed")
	quit(0)
