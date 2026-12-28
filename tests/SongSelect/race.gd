extends SceneTree
## Two very short takes in an empty, isolated profile. The second should trail the first.

var _page: Control
var _model: Node
var _end := 0

func _initialize() -> void:
	_run.call_deferred()

func _until(condition: Callable, reason: String) -> bool:
	while not condition.call() and Time.get_ticks_msec() < _end and _page._state != "error":
		await process_frame
	if condition.call():
		return true
	push_error(reason + "  " + _page._state + "  " + _page.get_node("Overlay/Card/Details").text)
	quit(1)
	return false

func _tap() -> void:
	var field: Control = _page.get_node("Field")
	for down in [true, false]:
		var event := InputEventScreenTouch.new()
		event.index = 0
		event.pressed = down
		event.position = field.get_global_transform_with_canvas() * Vector2(field.size.x * .5 - 77, field.size.y * .64)
		root.push_input(event, true)

func _run() -> void:
	var profile := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if profile.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(profile + "/"):
		push_error("Use a fresh temporary APPDATA and matching NEKO_ISOLATED_LIBRARY")
		quit(1)
		return
	preload("res://app/replay_preferences.gd").new().change(false)
	root.size = Vector2i(2560, 1440)
	var path := ProjectSettings.globalize_path("user://race.mc")
	var sample := AudioStreamWAV.new()
	var pcm := PackedByteArray()
	pcm.resize(16000)
	sample.mix_rate = 8000
	sample.format = AudioStreamWAV.FORMAT_16_BITS
	sample.data = pcm
	sample.save_to_wav("user://quiet.wav")
	var file := FileAccess.open(path, FileAccess.WRITE)
	file.store_string("""{"meta":{"mode":0,"mode_ext":{"column":4},"version":"4K","song":{"title":"Dawn","artist":"Fixture"},"audio":"quiet.wav"},
		"time":[{"beat":[0,0,1],"bpm":120}],"note":[{"beat":[0,3,10],"column":1},{"beat":[1,0,1],"column":1},{"beat":[1,3,5],"column":1}]}""")
	file.close()
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	await app._enter_play(path)
	_page = app.get_node("Play")
	_model = _page.get_node("Round")
	_end = Time.get_ticks_msec() + 8500
	var selection := _page.get_node("Select")
	var difference: Label = _page.get_node("Field/Difference")
	if not await _until(func(): return not selection._busy() and selection._count, "missing chart"):
		return
	if not await _until(func(): return not selection.bars.player.progress_for(0).is_empty(), "missing progress"):
		return
	_page._begin(selection._chart.index, selection._chart)
	if not await _until(func(): return _page._state == "playing", "start first play"):
		return
	for ms in [150, 500, 800]:
		if not await _until(func(): return _model.Position().at >= ms, "live clock"):
			return
		_tap()
	if difference.visible:
		push_error("No rival should exist before the first recorded take")
		quit(1)
		return
	if not await _until(func(): return _page._state == "results", "no first result"):
		return
	var result: Dictionary = _model.Results()
	if result.score <= 0 or not result.replay or not result.review:
		push_error("Missing recorded PB  " + str([result.score, result.replay, result.failure]))
		quit(1)
		return
	_page._retry()
	if not await _until(func(): return _page._state == "playing" and difference.visible and difference.text.contains("-"),
			"new PB unavailable after immediate retry"):
		return
	print("PB race after first clear ", result.score, "   ", difference.text)
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png("user://race.png")
	_model.Leave()
	if not await _until(func(): return _page._state == "select", "close race"):
		return
	var scores := selection.get_node("Surface/Details/Scores")
	if not await _until(func(): return not selection._busy() and scores._total == 1, "missing local take"):
		return
	scores.score_requested.emit(scores._rows[0])
	var card := selection.get_node("ScoreReport/Overlay/Card")
	if not await _until(func(): return card.get_node("BoardSwitch").visible, "missing local breakdown"):
		return
	if card.get_node("Score").text != "%07d" % result.score or card.get_node("Timing/Plot").histogram != result.histogram \
			or not card.get_node("Continue").visible:
		push_error("Stored local replay does not match the completed take")
		quit(1)
		return
	card.get_node("Return").pressed.emit()
	var records := _page.get_node("Profile")
	var model := records.get_node("Model")
	_page._open_profile(false)
	var first: Array = await model.Loaded
	if first[0].get("plays", 0) != 1:
		push_error("Missing previous score")
		quit(1)
		return
	var next: Array = await model.SkillsLoaded
	var view := records.get_node("View")
	if not next[0].has("skills4") or view.actions.get_child_count() != 1:
		push_error("Missing skill analysis after score summary")
		quit(1)
		return
	view.actions.get_child(0).pressed.emit()
	view.actions.get_child(0).pressed.emit()
	if view.actions.get_child_count() != 1:
		push_error("Returning from skills duplicated actions")
		quit(1)
		return
	view.close()
	print("Profile summary and pattern navigation passed")
	quit(0)
