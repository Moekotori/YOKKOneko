extends SceneTree
## Temporary 4K chart. Exercise F6, drill selection, result review and practice.
var _page: Control
var _select: Control
var _round: Node
var _end := 0
var _issues := 0

func _initialize() -> void:
	_run.call_deferred()

func _check(condition: bool, reason: String) -> void:
	if not condition:
		push_error(reason)
		_issues += 1

func _until(condition: Callable, reason: String) -> bool:
	while not condition.call() and Time.get_ticks_msec() < _end and _page._state != "error":
		await process_frame
	if condition.call():
		return true
	print("Count ", _select._count, " Query ", _select.bars.query.text, " Selected ", _select._chart.get("title", ""))
	push_error("%s  %s  %s" % [reason, _page._state, _page.get_node("Overlay/Card/Details").text])
	quit(1)
	return false

func _capture(label: String) -> void:
	if DisplayServer.get_name() == "headless" or "--capture" not in OS.get_cmdline_user_args():
		return
	print("Capture ", label)
	await process_frame
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png("user://" + label + ".png")

func _fixture() -> String:
	var folder := ProjectSettings.globalize_path("user://o2-drill/")
	DirAccess.make_dir_recursive_absolute(folder)
	var sound := AudioStreamWAV.new()
	var pcm := PackedByteArray()
	pcm.resize(32000)
	sound.mix_rate = 8000
	sound.format = AudioStreamWAV.FORMAT_16_BITS
	sound.data = pcm
	sound.save_to_wav(folder + "quiet.wav")
	var notes := []
	for i in range(1, 12):
		notes.append({"beat":[floori(i / 4.0),i % 4,4],"column":(i * 3) % 4})
	var meta := {"mode":0,"mode_ext":{"column":4},"version":"4K Drift",
		"song":{"title":"Sixteenth","artist":"YOKKO"},"audio":"quiet.wav"}
	var file := FileAccess.open(folder + "pulse.mc", FileAccess.WRITE)
	file.store_string(JSON.stringify({"meta":meta,"time":[{"beat":[0,0,1],"bpm":120},{"beat":[1,0,1],"bpm":144}],"note":notes}))
	file.close()
	return folder

func _key(code: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = code
	event.physical_keycode = code
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)

func _run() -> void:
	var home := OS.get_environment("NEKO_ISOLATED_LIBRARY").replace("\\", "/").simplify_path()
	if home.is_empty() or not ProjectSettings.globalize_path("user://").simplify_path().begins_with(home + "/"):
		push_error("Use a fresh temporary APPDATA and matching NEKO_ISOLATED_LIBRARY")
		quit(1)
		return
	preload("res://app/replay_preferences.gd").new().change(false)
	var path := _fixture()
	var app := load("res://app/windows.tscn").instantiate() as Node
	root.add_child(app)
	app.get_node("Home")._level(0.0, true, false)
	await app._enter_play(path)
	root.mode = Window.MODE_WINDOWED
	root.size = Vector2i(2560,1440)
	TranslationServer.set_locale("zh_CN")
	_page = app.get_node("Play")
	_page.notification(Node.NOTIFICATION_APPLICATION_FOCUS_IN)
	_page._motion = false
	_select = _page.get_node("Select")
	_select._set_motion(false, false)
	_round = _page.get_node("Round")
	_end = Time.get_ticks_msec() + 14500
	if not await _until(func(): return not _select._busy() and _select._count > 0, "library did not open"):
		return
	_key(KEY_F6)
	await process_frame
	var panel := _page.get_node("Judgement")
	panel.get_node("Body/Tabs").get_child(panel.TABS.keys().find("O2Jam")).pressed.emit()
	await process_frame
	_check(panel.caption() == "O2Jam Normal" and panel.get_node("Body/Variants").get_child_count() == 3,
		"O2Jam defaults to Normal")
	panel.get_node("Body/Variants").get_child(2).pressed.emit()
	for language in ["en", "ja", "ko", "zh_CN"]:
		TranslationServer.set_locale(language)
		await _capture("o2-" + language)
	panel.get_node("Body/Apply").pressed.emit()
	await process_frame
	_check(panel.caption() == "O2Jam Hard", "gauge selection")
	_page._open_mods(false)
	await process_frame
	var mods := _page.get_node("Mods")
	var picker := mods.get_node("Body/Drills")
	_check(picker.item_count == 5, "four practice conversions plus off")
	for i in range(1, 5):
		picker.item_selected.emit(i)
		_check(picker.selected == i and mods.summary().drill != "", "switch practice " + str(i))
	await _capture("patterns")
	mods.get_node("Body/Done").pressed.emit()
	await process_frame
	if not await _until(func(): return not _select._busy(), "refresh converted preview"):
		return
	_select._confirm(false)
	if not await _until(func(): return _page._state == "playing", "start converted chart"):
		return
	if not await _until(func(): return _round.Position().at >= 200, "live judge"):
		return
	_check(_page.get_node("Field/Health/Pills").is_visible_in_tree(), "pills shown on active gauge")
	await _capture("o2-play")
	if not await _until(func(): return _page._state == "results", "finish practice"):
		return
	var result: Dictionary = _round.Results()
	_check(result.practice and result.review and result.by_bpm and result.holds > 0 and result.mods.contains("LN")
		and result.total == result.holds + result.objects and result.judgement == "O2Jam Hard", "drill, gauge, body and tail totals")
	_check(not result.replay and _page.get_node("Catalog").Scores(0, false, 0, 10).total == 0, "unranked conversion")
	var card := _page.get_node("Overlay/Card")
	card.get_node("BoardSwitch").pressed.emit()
	card.get_node("Board/Header/Edit").pressed.emit()
	_key(KEY_ESCAPE)
	_check(_page._state == "results" and not card.editing_layout(), "cancel edit does not leave results")
	await _capture("drill-result")
	var curve := card.get_node("Board/Canvas/History")
	_check(curve.get_node("Watch").visible and curve.get_node("Loop").visible, "in-memory study available")
	curve.get_node("Watch").pressed.emit()
	if not await _until(func(): return _page._state == "playing" and _round.Position().clip, "curve to replay"):
		return
	var controls := _page.get_node("ReplayControls")
	controls.toggle()
	if not await _until(func(): return _page._state == "replay_paused", "freeze selected segment"):
		return
	controls.get_node("%Practice").pressed.emit()
	if not await _until(func(): return _page._state == "playing" and _round.Position().loop, "curve into looping practice"):
		return
	_check(_round.ManualInput() and not _round.Position().watch, "loop takes live inputs")
	_round.Leave()
	if not await _until(func(): return _page._state == "select", "exit loop"):
		return
	print("O2Jam + converted practice + chart review: ", _issues, " errors")
	quit(int(_issues > 0))
