extends SceneTree
## Use synthetic silent OSZs already in the download store. No network is needed.
var _end := 0
var _failed := false
var _page: Node

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_failed = true
		push_error(message)

func _wait(ready: Callable, message: String) -> bool:
	while not ready.call() and Time.get_ticks_msec() < _end:
		await process_frame
	if ready.call():
		return true
	push_error(message + " / " + _page.get_node("Dan/Frame/Status").text)
	quit(1)
	return false

func _click(button: Control) -> void:
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.position = button.get_global_transform() * (button.size * 0.5)
		event.pressed = pressed
		event.button_index = MOUSE_BUTTON_LEFT
		root.push_input(event, true)

func _capture(file: String) -> void:
	if "--capture" in OS.get_cmdline_user_args() and DisplayServer.get_name() != "headless":
		await create_timer(0.22).timeout
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://" + file + ".png")

func _write_pack(folder: String, set_id: int, entries: Dictionary) -> void:
	var dest := OS.get_user_data_dir().path_join("song-select/Downloads/osu-%d" % set_id)
	DirAccess.make_dir_recursive_absolute(dest)
	var zip := ZIPPacker.new()
	zip.open(dest.path_join("test.osz"))
	zip.start_file("probe.wav")
	zip.write_file(FileAccess.get_file_as_bytes(folder.path_join("probe.wav")))
	zip.close_file()
	for id in entries:
		var version := "%dth Dan (Marathon)" % entries[id]
		var title := "Test Series"
		preload("courses.gd")._write(OS.get_user_data_dir(), title, version, 7)
		var path := OS.get_user_data_dir().path_join((title + " " + version).validate_filename() + ".osu")
		var src := FileAccess.get_file_as_string(path).replace("[Metadata]", "[Metadata]\nBeatmapSetID:%d\nBeatmapID:%d" % [set_id, id])
		zip.start_file("%d.osu" % id)
		zip.write_file(src.to_utf8_buffer())
		zip.close_file()
	zip.close()

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_DAN") or OS.get_environment("NEKO_ISOLATED_DAN") != OS.get_environment("APPDATA"):
		push_error("Use an empty temporary APPDATA, also set NEKO_ISOLATED_DAN to it.")
		quit(1)
		return
	TranslationServer.set_locale("zh_CN")
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var audio := load("res://app/WindowsAudio.cs").new() as Node
	root.add_child(audio)
	audio.SetGain(0.0)
	_page = load("res://pages/play/play.tscn").instantiate()
	root.add_child(_page)
	var folder := preload("courses.gd").make()
	_page.open(audio, {"mode": 0, "id": "", "hz": 48000, "frames": 0}, {}, folder)
	var picker := _page.get_node("Select")
	var browser := _page.get_node("Dan")
	var list := browser.get_node("Frame/Courses")
	var header := browser.get_node("Frame/Header")
	var detail := browser.get_node("Frame/Detail")
	var packs := browser.get_node("Frame/Packs")
	var menu := header.get_node("Series") as OptionButton
	_end = Time.get_ticks_msec() + 6500
	if not await _wait(func(): return not picker._busy() and picker._chart.has("index"), "library"):
		return
	picker.dan_requested.emit(-1, false)
	if not await _wait(func(): return detail.is_visible_in_tree(), "local course"):
		return
	_check(not packs.browsing() and header.get_node("Title/Toggle").visible, "Open on local courses")
	_click(header.get_node("Title/Toggle"))
	_check(packs.browsing() and packs._total > 70 and not detail.visible, "Show missing packs")
	await _capture("all-packs")
	_click(packs.get_node("Shelf/Next"))
	_check(packs._first == 6, "Paged download list")
	_click(header.get_node("Keys/Seven"))
	_check(header._series.has("DIADIA Beginner") and not header._series.has("REFORM"), "Key-specific offline series")
	menu.select(header._series.find("DIADIA Beginner") + 1)
	menu.item_selected.emit(menu.selected)
	if not await _wait(func(): return packs.browsing() and packs._total == 3, "no installed series"):
		return
	_check(list._count == 0 and not detail.visible and packs.get_node("Shelf/All").visible, "Download the whole series")
	await process_frame
	await _capture("missing-series")
	_write_pack(folder, 2609448, {5900474: 8})
	var row := packs.get_node("Shelf/Rows").get_child(2)
	if row.id != 2609448 or not FileAccess.file_exists("user://song-select/Downloads/osu-2609448/test.osz"):
		push_error("Missing local archive")
		quit(1)
		return
	_click(row.get_node("Get"))
	if not await _wait(func(): return detail.visible and list._count == 1, "import in place"):
		return
	_check(header.selected_series() == "DIADIA Beginner" and header.keys == 7 and packs._total == 2,
		"Preserve key and series, remove downloaded pack")
	_check(detail.get_node("Target").text == "96%" and detail.get_node("Tracks")._count == 4,
		"Recognize a translated set by ID")
	await _capture("downloaded-course")
	_click(header.get_node("Title/Toggle"))
	_write_pack(folder, 2606682, {5833316: 1, 5837188: 2, 5896369: 3})
	_write_pack(folder, 2615763, {5865068: 5, 5916076: 7, 5980959: 4})
	if packs._batch != PackedInt32Array([2606682, 2615763]):
		push_error("Unexpected batch")
		quit(1)
		return
	_click(packs.get_node("Shelf/All"))
	if not await _wait(func(): return detail.visible and list._count == 7, "batch import"):
		return
	_check(not header.get_node("Title/Toggle").visible and packs._total == 0, "No redundant download")
	_check(_page.get_node("Downloads")._identity.is_empty(), "Inactive download page ignores Dan jobs")
	_click(detail.get_node("Start"))
	if not await _wait(func(): return _page._state == "playing", "challenge downloaded course"):
		return
	_check(_page.get_node("Round").Position().has("dan"), "Challenge ticket")
	_page.get_node("Round").Leave()
	if not await _wait(func(): return not browser.returning and detail.is_visible_in_tree(), "back to course"):
		return
	_click(header.get_node("Keys/Four"))
	_check(list._count > 0 and header.selected_series().is_empty(), "Original mounted courses remain")
	browser.close()
	if not await _wait(func(): return picker.visible and not picker._busy(), "return to selection"):
		return
	print("Dan downloads: ", "failed" if _failed else "passed")
	quit(1 if _failed else 0)
