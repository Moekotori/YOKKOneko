extends SceneTree
## Run against a temporary copy of the mounted sources and index. No gameplay or score writes.

var _app: Node
var _page: Control
var _catalog: Node
var _preview: Node
var _errors := 0
var _uploads := 0
var _backgrounds := 0
var _details := 0
var _ratings := 0
var _patterns := 0
var _listens := 0
var _pattern_chart := -1
var _events := ""

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		push_error(message)
		_errors += 1

func _key(code: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _cover(_index: int, full: bool, art: Texture2D) -> void:
	if not art:
		return
	_uploads += 1
	if full:
		_backgrounds += 1
	_events += " full" if full else " thumb"

func _timing(values: PackedInt64Array) -> String:
	values.sort()
	var n := values.size()
	return "%.2f/%.2f/%.2f" % [values[ceili(n * 0.95) - 1] / 1000.0,
		values[ceili(n * 0.99) - 1] / 1000.0, values[-1] / 1000.0]

func _measure(label: String, codes: Array[Key], stride: int) -> bool:
	var frames := PackedInt64Array()
	var inputs := PackedInt64Array()
	var over_budget := 0
	var worst := ""
	var peak := 0
	var covers := _uploads
	var full := _backgrounds
	var details := _details
	var ratings := _ratings
	var patterns := _patterns
	var listens := _listens
	var requests := PackedInt64Array()
	var positions := PackedInt64Array()
	await process_frame
	var previous := Time.get_ticks_usec()
	for code in codes:
		_events = ""
		var before: int = _page._chart.index
		var previous_listens := _listens
		var requested := false
		var sampled := false
		var begin := Time.get_ticks_usec()
		_key(code)
		inputs.append(Time.get_ticks_usec() - begin)
		_check(_page._chart.index != before, "Ignored navigation in " + label)
		for i in stride:
			await process_frame
			var now := Time.get_ticks_usec()
			if not requested and previous_listens != _listens:
				requests.append(now - begin)
				requested = true
			if requested and not sampled and _page.bars.player._position >= 0:
				positions.append(now - begin)
				sampled = true
			if not root.has_focus():
				push_error("Window lost focus. Discarding the throttled sample.")
				quit(1)
				return false
			var elapsed := now - previous
			previous = now
			frames.append(elapsed)
			if elapsed > 12500:
				over_budget += 1
				print("  ", _page._chart.title, " +", i, " ", elapsed, "us ", _events, " busy=", _preview.Busy())
			if elapsed > peak:
				peak = elapsed
				worst = "%s +%d%s" % [_page._chart.title, i, _events]
			_events = ""
	if label in ["preview", "playback"]:
		_check(_listens - listens == codes.size(), "Some selections never triggered a preview")
		print("Input to request P95/P99/max ms=", _timing(requests) if requests else "none",
			" first clock sample n=", positions.size(), " ms=", _timing(positions) if positions else "none")
	print("%s frames=%d P95/P99/max ms=%s >12.5ms=%d inputs=%s covers=%d full=%d details=%d ratings=%d patterns=%d listens=%d worst=%s" %
		[label, frames.size(), _timing(frames), over_budget, _timing(inputs), _uploads - covers,
		_backgrounds - full, _details - details, _ratings - ratings, _patterns - patterns, _listens - listens, worst])
	return true

func _run() -> void:
	var temp := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if temp.is_empty() or not OS.get_user_data_dir().simplify_path().begins_with(temp + "/") \
			or not FileAccess.file_exists("user://song-select/sources.json") or DisplayServer.get_name() == "headless":
		push_error("Use a window and copy song-select into an isolated APPDATA matching NEKO_ISOLATED_LIBRARY.")
		quit(1)
		return
	var cfg := ConfigFile.new()
	cfg.set_value("ui", "muted", true)
	cfg.set_value("ui", "gain", 0.0)
	if cfg.save("user://home.cfg") != OK:
		quit(1)
		return
	create_timer(19.0).timeout.connect(quit.bind(1))
	# Load after the language autoload is initialized, just like normal startup.
	_app = load("res://app/windows.tscn").instantiate()
	root.add_child(_app)
	await process_frame
	if not _app.get_node("Home").player.muted:
		push_error("Expected the isolated profile to mute playback")
		quit(1)
		return
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560, 1440)
	var opened := Time.get_ticks_usec()
	await _app._enter_play()
	_page = _app.get_node("Play/Select")
	_preview = _app.get_node("Play/Preview")
	_catalog = _app.get_node("Play/Catalog")
	_page.get_node("Listen").timeout.connect(func() -> void: _listens += 1; _events += " listen")
	_catalog.CoverLoaded.connect(_cover)
	_catalog.DetailsLoaded.connect(func(_index: int) -> void: _details += 1; _events += " detail")
	_catalog.StarsLoaded.connect(func() -> void: _ratings += 1; _events += " stars")
	_preview.PatternReady.connect(func(index: int, _lanes: Array, _density: PackedByteArray, _scroll: RefCounted) -> void:
		_check(index == _page._chart.index, "Stale pattern published during navigation")
		_pattern_chart = index
		_patterns += 1
		_events += " pattern")
	var deadline := Time.get_ticks_msec() + 8000
	while (_page._busy() or _page._count == 0 or _catalog.LibraryPartial()) and Time.get_ticks_msec() < deadline:
		await process_frame
	print("Open to usable list ms=", (Time.get_ticks_usec() - opened) / 1000.0)
	print("Window ", root.size, " refresh=", DisplayServer.screen_get_refresh_rate(), " vsync=", DisplayServer.window_get_vsync_mode(),
		" library=", _catalog.LibrarySummary(), " mode=", _catalog.ActiveSource(), " partial=", _catalog.LibraryPartial())
	if _catalog.ActiveSource() == "@builtin" or _page._count < 3 or not _app.get_node("Home").player.muted:
		push_error("No usable mounted library or preview not muted")
		quit(1)
		return
	var start: int = _page._position
	var many := start
	var maximum := 0
	for offset in mini(500, _page._count):
		var row := posmod(start + offset, _page._count)
		var count: int = _catalog.Row(row).count
		if count > maximum:
			many = row
			maximum = count
			if count >= 10:
				break
	print("Start ", start, " ", _page._chart.title, " long group ", many, " ", _catalog.Row(many).title, " (", maximum, ")")
	await create_timer(0.6).timeout
	print("Initial audio=", _preview.Duration(), " playing=", _app.get_node("Audio").Running(), " error=", _preview.ErrorMessage())
	var songs: Array[Key] = []
	for i in 24:
		songs.append(KEY_RIGHT if i < 18 else KEY_LEFT)
	if not await _measure("songs", songs, 8): return
	_check(_page._position == posmod(start + 12, _page._count), "Final song after reversing")
	_page._select(many, 0)
	await create_timer(0.35).timeout
	var levels: Array[Key] = []
	for i in 2:
		for direction in [KEY_DOWN, KEY_UP]:
			for j in mini(maximum - 1, 9):
				levels.append(direction)
	if levels:
		if not await _measure("levels", levels, 5): return
		_check(_page._position == many and _page._level == 0, "Final difficulty after reversing")
	songs.resize(9)
	if not await _measure("preview", songs, 25): return
	if not await _measure("playback", songs, 42): return
	await create_timer(1.1).timeout
	_check(_pattern_chart == _page._chart.index, "Missing pattern after settling on a preview")
	print("Resume with library checking=", _catalog.LibraryChecking())
	if not await _measure("resume", songs, 8): return
	_check(_page._position == posmod(many + 27, _page._count), "Final song after resuming")
	await create_timer(0.5).timeout
	deadline = Time.get_ticks_msec() + 1200
	while (_preview.Busy() or _pattern_chart != _page._chart.index) and Time.get_ticks_msec() < deadline:
		await process_frame
	print("Final chart ", _page._chart.title, " audio=", _preview.Duration(), " playing=", _app.get_node("Audio").Running(), " busy=", _preview.Busy(), " error=", _preview.ErrorMessage(), " patterns=", _patterns,
		" thumbnails=", _uploads - _backgrounds, " backgrounds=", _backgrounds, " checking=", _catalog.LibraryChecking())
	var marked: Control = _page.carousel._marked
	var selected: bool = marked != null and marked.level == _page._level
	if _page._group.count == 1:
		selected = marked == null and _page.carousel._active.chart == _page._chart.index
	_check(_page.bars.player._chart == _page._chart.index and selected,
		"Preview and difficulty must follow the last key")
	_check(_uploads > 0 and _patterns > 0, "Expected actual artwork and preview data")
	_check(_pattern_chart == _page._chart.index, "Final pattern did not follow the last key")
	_check(not _preview.Busy() and _preview.ErrorMessage().is_empty(), "Final preview did not settle")
	print("Library motion checks: ", _errors, " errors")
	_app.queue_free()
	await process_frame
	quit(int(_errors != 0))
