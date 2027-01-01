extends SceneTree
## Opt-in Windows smoke test. Use a fresh APPDATA and a known, short calibration or silent package.
const SOURCE := "user://song-select"
var _results: Array
var _saved: Array
var _failure := ""
var _progress := 0

func _initialize() -> void:
	_run.call_deferred()

func _fail(message: String) -> void:
	printerr("Live download failed: ", message)
	quit(1)

func _run() -> void:
	if OS.get_environment("NEKO_ISOLATED_ROUND") != "1" or DirAccess.dir_exists_absolute(SOURCE):
		_fail("Use a fresh isolated APPDATA and set NEKO_ISOLATED_ROUND=1")
		return
	var source := OS.get_environment("YOKKO_SOURCE")
	var term := OS.get_environment("YOKKO_TERM")
	var expected := OS.get_environment("YOKKO_EXPECT")
	var sources := ["OsuMania", "OsuPacks", "Bms", "Pms", "Quaver", "Etterna", "StepMania", "Malody"]
	if source not in sources or term.is_empty() or expected.is_empty():
		_fail("Set YOKKO_SOURCE, YOKKO_TERM and YOKKO_EXPECT (exact offer key or title)")
		return
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	var home := app.get_node("Home")
	home._level(0.0, true, false)
	# Start in direct-link mode to avoid an unrelated default directory request.
	home.downloads_opened.connect(func(page: Control) -> void: page.get_node("%Games").present("Malody"))
	home._open_downloads()
	var page := home.get_child(-1)
	var bridge := page.get_child(0)
	page._detected(source)
	bridge.Results.connect(func(rows: Array, _next: int, problem: String): _results = [rows, problem])
	bridge.TransfersChanged.connect(func(rows: Array): _failure = "" if rows.is_empty() else rows[0].problem)
	bridge.Progressed.connect(func(received: int, _total: int, _check: bool, _site: String):
		_progress = maxi(_progress, received)
	)
	bridge.Saved.connect(func(key: String, identity: String, title: String, existing: bool):
		_saved = [key, identity, title, existing]
	)
	var filters := page.get_node("%Filters")
	filters.query.text = term
	filters.submit()
	var limit := Time.get_ticks_msec() + 11000
	while _results.is_empty() and Time.get_ticks_msec() < limit:
		await process_frame
	if _results.is_empty() or _results[1] != "":
		_fail("Search timeout" if _results.is_empty() else _results[1])
		return
	for i in _results[0].size():
		var offer: Dictionary = _results[0][i]
		if offer.game == source and expected in [offer.key, offer.title]:
			if offer.browser or offer.installed:
				_fail("Expected a new direct transfer")
				return
			print("Found ", source, " / ", offer.key, " / ", offer.title)
			page._install(i)
			await _verify_import(app, page, offer.key)
			return
	_fail("Expected offer missing")

func _verify_import(app: Node, page: Node, key: String) -> void:
	var limit := Time.get_ticks_msec() + 23500
	while _saved.is_empty() and _failure.is_empty() and Time.get_ticks_msec() < limit:
		await process_frame
	if _saved.is_empty() or _progress <= 0:
		_fail("No new transfer" if _failure.is_empty() else _failure)
		return
	var registry = JSON.parse_string(FileAccess.get_file_as_string(SOURCE + "/sources.json"))
	if not page.visible or _saved[3] or _saved[0] != key or _saved[1].is_empty() or \
			not registry is Dictionary or registry.get("Focus") != _saved[1]:
		_fail("Selection missing from registry before close")
		return
	print("Registered while open ", _saved[2], " | ", _saved[1])
	await process_frame
	page._close(false)
	limit = Time.get_ticks_msec() + 5500
	while Time.get_ticks_msec() < limit:
		await process_frame
		var select := app.get_node_or_null("Play/Select")
		if select and not select._busy() and not select._chart.is_empty():
			var chart: Dictionary = select._chart.duplicate()
			if chart.get("identity") != _saved[1]:
				_fail("Wrong chart selected")
				return
			print("Selected ", chart.title, " ", chart.layout, " / ", chart.format, " / ", chart.version)
			await _play(select.get_parent(), chart)
			return
	_fail("Selection timeout")

func _play(play: Node, chart: Dictionary) -> void:
	chart.autoplay = true
	play._begin(chart.index, chart)
	var session := play.get_node("Round")
	var limit := Time.get_ticks_msec() + 5000
	while play._state not in ["playing", "results", "error"] and Time.get_ticks_msec() < limit:
		await process_frame
	if play._state != "playing":
		_fail("Could not start autoplay")
		return
	var start: Dictionary = session.Position()
	var short_chart: bool = start.end <= 11500
	limit = Time.get_ticks_msec() + 17000
	while play._state == "playing" and Time.get_ticks_msec() < limit:
		if not short_chart and session.Position().at > 3100:
			session.PauseRound()
			break
		await process_frame
	while play._state in ["playing", "loading"] and Time.get_ticks_msec() < limit:
		await process_frame
	if play._state != "results" and (short_chart or play._state != "paused"):
		_fail("Playback stopped or timed out")
		return
	var score: Dictionary = session.Results() if play._state == "results" else session.Position()
	print(play._state, " combo ", score.get("combo"), " miss ", score.get("miss"), " accuracy ", score.get("accuracy"))
	if int(score.get("combo", 0)) <= 0 or int(score.get("miss", -1)) != 0:
		_fail("Expected judged notes with no misses")
		return
	session.Leave()
	limit = Time.get_ticks_msec() + 2400
	while play._state != "select" and Time.get_ticks_msec() < limit:
		await process_frame
	print("Returned to ", play._state)
	quit(0 if play._state == "select" else 1)
