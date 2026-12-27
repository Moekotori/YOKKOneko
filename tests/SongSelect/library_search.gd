extends SceneTree
## Measure input through the picker list callback with a copy of a mounted index.

var _published := 0

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var temp := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if temp.is_empty() or not OS.get_user_data_dir().simplify_path().begins_with(temp + "/") \
			or not FileAccess.file_exists("user://song-select/sources.json"):
		push_error("Copy song-select to an isolated APPDATA matching NEKO_ISOLATED_LIBRARY.")
		quit(1)
		return
	create_timer(6.0).timeout.connect(quit.bind(1))
	root.size = Vector2i(2560, 1440)
	Engine.max_fps = 160
	var catalog: Node = preload("res://bridge/SongCatalog.cs").new()
	root.add_child(catalog)
	catalog.Listed.connect(func(_count: int, _selected: int) -> void: _published = Time.get_ticks_usec())
	var page: Control = preload("res://pages/song_select/song_select.tscn").instantiate()
	root.add_child(page)
	page.configure({"gain": 0.0, "muted": true, "motion": true})
	page.bind(catalog, null, "@restore")
	await catalog.Listed
	if catalog.LibraryPartial() or page._count == 0:
		push_error("A complete cached library is required")
		quit(1)
		return
	var total: int = page._count
	var query: LineEdit = page.bars.query
	query.grab_focus()
	var times := PackedInt64Array()
	for text in ["m", "ma", "man", "mani", "mania", "mani", "ma", "", "夜", "夜空", "夜", "",
			"keys=4", "keys=7", "keys=7 ma", "keys=7 bpm>=150", "bpm>=150", "bpm>=150 length>=1:30",
			"format=osu!mania", "format=osu!mania keys=4", "artist=a", "title=star", "diff=hard",
			"mapper=a", "tag=original", "id=12345", "zzmissing", ""]:
		await process_frame
		var start := Time.get_ticks_usec()
		query.text = text
		query.text_changed.emit(text)
		var listed: Array = await catalog.Listed
		times.append(Time.get_ticks_usec() - start)
		if times[-1] > 20000:
			print("  '%s'  %.2f ms to signal, %.2f ms total, %d rows" %
					[text, (_published - start) / 1000.0, times[-1] / 1000.0, listed[0]])
		if listed[0] != page._count or page._busy() or (text == "" and page._count != total):
			push_error("List did not settle for " + text)
			quit(1)
			return
	times.sort()
	var middle := times.size() >> 1
	print("Library search: %d songs, %d charts, %d edits, median/P95/max %.2f/%.2f/%.2f ms" %
			[total, catalog.LibrarySummary().charts, times.size(), (times[middle - 1] + times[middle]) / 2000.0,
			times[ceili(times.size() * 0.95) - 1] / 1000.0, times[-1] / 1000.0])
	quit()
