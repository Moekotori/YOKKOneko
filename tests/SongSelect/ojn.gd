extends SceneTree

func _initialize() -> void:
	_run.call_deferred()

func _fixture() -> String:
	var path := ProjectSettings.globalize_path("user://native.ojn")
	var chart := FileAccess.open(path, FileAccess.WRITE)
	chart.store_buffer(_zeros(300))
	chart.seek(4)
	chart.store_string("ojn")
	chart.seek(16)
	chart.store_float(150.0)
	chart.seek(24)
	chart.store_16(17)
	chart.seek(72)
	chart.store_32(3)
	chart.seek(108)
	chart.store_string("7K Test")
	chart.seek(236)
	chart.store_string("native.ojm")
	chart.seek(284)
	for offset in [300, 300, 300, 360]:
		chart.store_32(offset)
	for channel in [9, 5, 8]:
		chart.store_32(0)
		chart.store_16(channel)
		chart.store_16(3)
		for value in {9:[1, 0, 0], 5:[0, 0x02000001, 0x03000001], 8:[0, 0, 1]}[channel]:
			chart.store_32(value)
	chart.close()
	var bank := FileAccess.open("user://native.ojm", FileAccess.WRITE)
	bank.store_buffer("OJM".to_ascii_buffer())
	bank.store_8(0)
	for value in [1, 20, 32076, 32076]:
		bank.store_32(value)
	bank.store_buffer(_zeros(32))
	for value in [65537, 8000, 16000, 1048578, 0, 32000]:
		bank.store_32(value)
	bank.store_buffer(_zeros(32000))
	bank.close()
	return path

func _zeros(length: int) -> PackedByteArray:
	var bytes := PackedByteArray()
	bytes.resize(length)
	return bytes

func _run() -> void:
	var home := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if home.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(home + "/"):
		push_error("Isolate APPDATA and NEKO_ISOLATED_LIBRARY first")
		quit(1)
		return
	root.size = Vector2i(2560, 1440)
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	await app._enter_play(_fixture())
	var page := app.get_node("Play")
	page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	var selection := page.get_node("Select")
	var limit := Time.get_ticks_msec() + 8500
	while (selection._chart.is_empty() or selection._busy()) and Time.get_ticks_msec() < limit:
		await process_frame
	var chart: Dictionary = selection._chart.duplicate()
	var panel := page.get_node("Judgement")
	if chart.get("format") != "O2Jam" or chart.lanes != 7 or chart.holds != 1 or chart.taps != 1 \
			or panel.caption() != "O2Jam Normal" or panel.model.Probe(50) != "COOL" or panel.model.Probe(51) != "GOOD":
		printerr("OJN selection failed ", chart, " ", panel.caption())
		quit(1)
		return
	chart.autoplay = true
	page._begin(chart.index, chart)
	var pills := false
	while page._state not in ["results", "error"] and Time.get_ticks_msec() < limit:
		await process_frame
		if page._state == "playing":
			pills = pills or page.get_node("Field/Health/Pills").is_visible_in_tree()
	if page._state != "results":
		printerr("OJN play failed ", page._state, " ", page.get_node("Overlay/Card/Details").text)
		quit(1)
		return
	var result: Dictionary = page.get_node("Round").Results()
	var passed: bool = pills and result.judgement == "O2Jam Normal" and result.total == 3 and result.max_jam == 0
	var card := page.get_node("Overlay/Card")
	passed = passed and result.o2_score == 600 and result.perfect == 3 and result.score != result.o2_score \
			and card.get_node("Score").text == "0000600" and card.get_node("Metrics/ScoreLabel").text == "O2Jam"
	print("OJN default judge, pills, split hold and score ", passed, " points=", result.o2_score, " YOKKO=", result.score)
	quit(0 if passed else 1)
