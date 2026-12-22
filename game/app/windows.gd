extends Node
## Adapts the home preview controls to the Windows transport.
signal finished
signal state_changed

const PREFS := "user://audio.cfg"
var stream: AudioStream
var playing := false
var _paused := false
var stream_paused: bool:
	get: return _paused
	set(value):
		if value != stream_paused and not _working:
			$Audio.SetPaused(value)
			_wait()
var volume_db := -80.0:
	set(value):
		volume_db = value
		if not _working:
			$Audio.SetGain(_gain())

var _working := false
var _queued_start := -1.0
var _output := {"mode": 0, "id": "", "hz": 48000, "frames": 0}
var _candidate: Dictionary = {}
var _live_status := false

func _ready() -> void:
	set_process(false)
	var prefs := ConfigFile.new()
	if prefs.load(PREFS) == OK:
		for key in _output:
			var value: Variant = prefs.get_value("output", key, _output[key])
			if typeof(value) == typeof(_output[key]):
				_output[key] = value
	$Home.bind_output(self, _open)
	_update_summary()
	$Home.bind_skins($Skins.open)
	$Skins.library.MenuLoaded.connect($Home.apply_menu_skin)
	$Skins.library.RefreshMenu()
	$Skins.visibility_changed.connect(_skin_visibility)
	get_window().files_dropped.connect(_drop_file)
	$Home.play_requested.connect(_enter_play)
	$Audio.DevicesReady.connect($Output.show_devices)
	$Output.apply_requested.connect(_apply)
	$Watch.timeout.connect(_watch)

func _skin_visibility() -> void:
	$Home.process_mode = Node.PROCESS_MODE_DISABLED if $Skins.visible else Node.PROCESS_MODE_INHERIT
	if not $Skins.visible:
		$Skins.library.RefreshMenu()

func _drop_file(paths: PackedStringArray) -> void:
	if paths.size() != 1 or not $Home.visible or $Output.visible:
		return
	if $Skins.visible:
		$Skins.import_skin(paths[0])
		return
	if not $Home.can_process():
		return
	var path := paths[0]
	if $Home.drop_shortcuts(path):
		return
	# ZIP, SMZIP and folders can contain skins. PLAY accepts them as chart sources.
	if path.get_extension().to_lower() in ["osu", "osz", "mc", "mcz", "qua", "qp", "sm", "ssc"] \
			or path.get_file().to_lower() in ["osu!.db", "collection.db", "client.realm"]:
		_enter_play(path)
	else:
		$Skins.import_skin(path)

func _gain() -> float:
	return 0.0 if volume_db <= -80 else db_to_linear(volume_db)

func _enter_play(source := "") -> void:
	$Home.process_mode = Node.PROCESS_MODE_DISABLED
	$Watch.stop()
	_queued_start = -1.0
	if _working:
		await state_changed
		$Watch.stop()
	if $Output.visible:
		$Home.process_mode = Node.PROCESS_MODE_INHERIT
		return
	if playing or _paused:
		$Audio.StopOutput()
		_wait()
		await state_changed
	$Home.hide()
	var page := preload("res://pages/play/play.tscn").instantiate()
	add_child(page)
	page.closed.connect(_leave_play.bind(page))
	page.bind_skins($Skins.library)
	page.apply_menu_skin($Home.menu_skin)
	$Skins.library.MenuLoaded.connect(page.apply_menu_skin)
	page.open($Audio, _output, $Home.menu_preferences(), source)

func _leave_play(page: Control) -> void:
	page.queue_free()
	$Home.process_mode = Node.PROCESS_MODE_INHERIT
	$Home.show()

func _open(message := "") -> void:
	_live_status = message.is_empty()
	$Output.open(_output, message if message else ("" if _working else $Audio.OutputStatus()))
	$Audio.RefreshDevices()

func _apply(settings: Dictionary) -> void:
	if _working:
		_live_status = false
		$Output.report("audio.wait")
		return
	_candidate = settings
	if playing or stream_paused:
		$Audio.SwitchOutput(settings.mode, settings.id, settings.hz, settings.frames)
		_wait()
	else:
		_save_output()

func _update_summary() -> void:
	$Home.set_output_summary("ASIO" if _output.mode == 2 else "WASAPI", _output.hz)

func _save_output() -> void:
	_output = _candidate
	_update_summary()
	_candidate = {}
	var prefs := ConfigFile.new()
	for key in _output:
		prefs.set_value("output", key, _output[key])
	_live_status = prefs.save(PREFS) == OK
	if not _live_status:
		$Output.report("audio.save_error")
	else:
		$Output.report($Audio.OutputStatus() if playing else "audio.saved")

func play(seconds := 0.0) -> void:
	if _working:
		_queued_start = seconds
		return
	var path := ProjectSettings.globalize_path(stream.resource_path)
	$Audio.PlayTrack(path, _output.mode, _output.id, _output.hz, _output.frames, seconds, _gain())
	_wait()

func get_playback_position() -> float:
	return 0.0 if _working else $Audio.PositionSeconds()

func _wait() -> void:
	_working = true
	$Watch.stop()
	set_process(true)

func _process(_delta: float) -> void:
	if $Audio.Busy():
		return
	set_process(false)
	_working = false
	$Audio.SetGain(_gain())
	playing = $Audio.Running()
	_paused = $Audio.Paused()
	var error: String = $Audio.ErrorMessage()
	if error:
		_candidate = {}
		_open(error)
	elif not _candidate.is_empty():
		_save_output()
	if _queued_start >= 0:
		var seconds := _queued_start
		_queued_start = -1.0
		play(seconds)
		return
	if playing:
		$Watch.start()
	state_changed.emit()

func _watch() -> void:
	if not $Audio.Running():
		$Watch.stop()
		playing = false
		state_changed.emit()
		_open($Audio.OutputStatus())
		$Audio.StopOutput()
		_wait()
	elif get_playback_position() >= $Audio.DurationSeconds():
		$Watch.stop()
		finished.emit()
	elif _live_status and $Output.visible:
		$Output.refresh_status($Audio.OutputStatus())
