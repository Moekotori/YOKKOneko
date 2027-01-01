extends SceneTree
## Exercise the real bridge and native DLL with a deliberately invalid output.
## Loading an unavailable device would fail, so the first pause proves cancellation.

var _deadline: int
var _state := ""
var _message := ""
var _lose_focus := true

func _initialize() -> void:
	_run.call_deferred()

func _expect(state: String) -> bool:
	while _state != state and _state != "error" and Time.get_ticks_msec() < _deadline:
		await process_frame
	if _state == state:
		return true
	push_error("Expected %s, got %s (%s)" % [state, _state, _message])
	quit(1)
	return false

func _run() -> void:
	if not OS.has_environment("NEKO_ISOLATED_ROUND") or not OS.has_feature("windows"):
		push_error("Use an isolated Windows APPDATA and NEKO_ISOLATED_ROUND.")
		quit(1)
		return
	_deadline = Time.get_ticks_msec() + 4000
	create_timer(4.5).timeout.connect(quit.bind(1))
	var audio := load("res://app/WindowsAudio.cs").new() as Node
	var catalog := load("res://bridge/SongCatalog.cs").new() as Node
	var model := load("res://app/WindowsRound.cs").new() as Node
	root.add_child(audio)
	root.add_child(catalog)
	root.add_child(model)
	audio.SetGain(0.0)
	catalog.Scan("@builtin", "")
	var warning: String = await catalog.Scanned
	if not warning.is_empty():
		push_error(warning)
		quit(1)
		return
	model.StateChanged.connect(func(state: String, message: String) -> void:
		_state = state
		_message = message
		if state == "loading" and _lose_focus:
			model.LostFocus()
	)
	model.Configure(0, 0, 0, 0, 0, 0, 3900, 8400, false)
	model.StartChart(audio, catalog, 0, 1, "invalid-exclusive-test", 48000, 0, "", false, false, false, null)
	if not await _expect("paused"):
		return
	if model.Position().at != 3900 or audio.Running() or not _message.is_empty():
		push_error("Cancelled first open lost the practice position or retained output")
		quit(1)
		return
	_lose_focus = false
	model.Restart(true, 0)
	if not await _expect("paused"):
		return
	if not _message.contains(model.tr("audio.exclusive_unavailable")) or model.Position().at != 3900:
		push_error("Failed resume lost the round or did not explain the unavailable output")
		quit(1)
		return
	model.Leave()
	if not await _expect("select"):
		return
	print("Cancelled exclusive open and retry after device loss passed")
	quit()
