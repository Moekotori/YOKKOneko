extends SceneTree
## Real Windows drawer and built-in short round. Temporary APPDATA only.
var _app: Node
var _page: Control
var _output: Node
var _limit: int
var _errors := 0
var _browser := false

func _initialize() -> void:
	_run.call_deferred()

func _check(ok: bool, message: String) -> void:
	if not ok:
		_errors += 1
		push_error(message)

func _snap(label: String) -> void:
	if DisplayServer.get_name() != "headless" and OS.get_environment("NEKO_TEST_OUT"):
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(OS.get_environment("NEKO_TEST_OUT").path_join(label + ".png"))

func _strike(field: Control) -> void:
	var rect: Rect2 = field.HudBounds("PlayArea")
	var touch := InputEventScreenTouch.new()
	touch.position = field.get_global_transform_with_canvas() * (rect.position + rect.size * Vector2(.06, .78))
	touch.index = 1
	touch.pressed = true
	root.push_input(touch, true)
	touch.pressed = false
	root.push_input(touch, true)

func _state(target: String) -> bool:
	while _page._state != target and _page._state != "error" and Time.get_ticks_msec() < _limit:
		await process_frame
	if _page._state == target:
		return true
	push_error("Broadcast expected %s, got %s" % [target, _page._state])
	quit(1)
	return false

func _request(state: String) -> Dictionary:
	var http := HTTPRequest.new()
	root.add_child(http)
	http.timeout = 3.0
	_check(http.request(_output.Url + "api/v1/state") == OK, "start local request")
	var response: Array = await http.request_completed
	http.queue_free()
	if response[1] != 200:
		_check(false, "HTTP failed %s, result %s" % [response[1], response[0]])
		quit(1)
		return {}
	var payload: Dictionary = JSON.parse_string(response[3].get_string_from_utf8())
	_check(payload.state == state, "broadcast expected %s, got %s" % [state, payload.state])
	return payload

func _run() -> void:
	if not OS.has_feature("windows") or OS.get_environment("NEKO_ISOLATED_ROUND") != "1" or FileAccess.file_exists("user://broadcast.cfg"):
		printerr("Use Windows with fresh APPDATA and NEKO_ISOLATED_ROUND=1")
		quit(1)
		return
	TranslationServer.set_locale("zh_CN")
	root.size = Vector2i(2560, 1440)
	_app = load("res://app/windows.tscn").instantiate()
	root.add_child(_app)
	_app.get_node("Home")._level(0.0, true, false)
	_output = _app._broadcast
	var drawer: Control = _app.get_node("Home").settings
	drawer.open(0.0, true, false, true, 0.68, 0.68, 0.55)
	await process_frame
	var search: LineEdit = drawer.get_node("%Search")
	search.text = "OBS"
	search.text_changed.emit(search.text)
	await process_frame
	var row: Control = drawer.get_node("%BroadcastRow")
	var toggle: CheckButton = row.get_node("Enable")
	var port: SpinBox = row.get_node("Port")
	_check(row.is_visible_in_tree() and not _output.Running and not toggle.button_pressed and port.value == 24056, "discoverable, opt-in")
	_browser = "--browser" in OS.get_cmdline_user_args()
	var actual := 24056 if _browser else 30000 + OS.get_process_id() % 15000
	port.get_line_edit().text = str(actual)
	toggle.button_pressed = true
	await process_frame
	if not _output.Running:
		push_error("broadcast start failed " + _output.Issue)
		quit(1)
		return
	_check(row.get_node("Actions").is_visible_in_tree() and not port.editable and _output.Port == actual, "actions and live port")
	var initial := await _request("idle")
	_check(not initial.has("song"), "idle is redacted")
	await _snap("broadcast-settings")
	if _browser:
		await create_timer(1.0).timeout
	drawer.close()
	_limit = Time.get_ticks_msec() + 6000
	await _app._enter_play("@builtin")
	_page = _app.get_node("Play")
	var select := _page.get_node("Select")
	while (select._chart.is_empty() or select._busy()) and Time.get_ticks_msec() < _limit:
		await process_frame
	var chart: Dictionary = select._chart.duplicate()
	if chart.is_empty():
		push_error("no built-in chart")
		quit(1)
		return
	var layout := {"Target":{"visible":true}, "Run":{"visible":true}, "Load":{"visible":true},
		"Bias":{"visible":true}, "Curve":{"visible":true}, "Text":{"visible":true,"template":"{Attempts} · {PeakKPS}"}}
	_check(_page.tuning.hud.save({chart.keys:layout}) == OK, "save actual training widgets")
	if "--full-start" not in OS.get_cmdline_user_args():
		chart.merge({"from":0,"to":3600,"loop":false})
	_page._begin(chart.index, chart)
	if not await _state("playing"):
		return
	await process_frame
	var playing := await _request("playing")
	_check(playing.song.keys == chart.keys and playing.play.mode == "manual" and playing.curve.values.size() == 112
		and playing.training.attempts == 1 and playing.keys.lanes.size() == chart.keys, "round frame and real curve")
	var field: Control = _page.get_node("Field")
	for id in layout:
		_check(field.get_node(id).visible, "live widget " + id)
	_check(field.get_node("Text").text == "1 · 0", "live tokens")
	_strike(field)
	await create_timer(.08).timeout
	var tapped := await _request("playing")
	_check(tapped.keys.peak == 1 and tapped.keys.edgeCount == 2 and tapped.keys.downMask == 0
		and field.get_node("Text").text == "1 · 1", "a complete inter-frame press reaches the stream and HUD")
	if _browser:
		await create_timer(.35).timeout
	_page.get_node("Round").PauseRound()
	if not await _state("paused"):
		return
	var paused := await _request("paused")
	_check(paused.song.title == playing.song.title, "pause retains chart")
	if _browser:
		await create_timer(.3).timeout
	_page._continue()
	if not await _state("playing"):
		return
	var resumed := await _request("playing")
	_check(resumed.training.attempts == 1 and resumed.generation > playing.generation, "resume without a new attempt")
	_page._retry()
	if not await _state("playing"):
		return
	var retry := await _request("playing")
	_check(retry.training.attempts == 2 and retry.training.retries == 1 and retry.keys.peak == 0, "retry counts exactly once")
	if _browser:
		await create_timer(.25).timeout
	_page.get_node("Round").Leave()
	if not await _state("select"):
		return
	var idle := await _request("idle")
	_check(not idle.has("play") and not idle.has("keys"), "leaving clears public frame")
	if _browser:
		await create_timer(.15).timeout
	var prefs := ConfigFile.new()
	_check(prefs.load("user://broadcast.cfg") == OK and prefs.get_value("local","enabled") and prefs.get_value("local","port") == actual, "opt-in remembered")
	toggle.button_pressed = false
	_check(not _output.Running and port.editable and not row.get_node("Actions").visible, "stop")
	row._reset()
	_check(_output.Port == 24056 and not _output.Running and prefs.load("user://broadcast.cfg") == OK
		and not prefs.get_value("local","enabled"), "persist off and restore default port")
	print("Broadcast drawer and short round: %d errors" % _errors)
	quit(int(_errors != 0))
