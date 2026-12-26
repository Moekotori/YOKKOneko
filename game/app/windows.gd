extends Node
## Binds the preview controls to the native transport on each supported platform.
signal finished
signal state_changed

const PREFS := "user://audio.cfg"
const Originals := preload("res://app/bundled_music.gd")
var _visuals := preload("res://app/play_visuals.gd").new(true)
var _tuning := preload("res://app/play_tuning.gd").new()
var _originals := ""
var stream: AudioStream
var playing := false
var _paused := false
var stream_paused: bool:
	get: return _paused
	set(value):
		if value != stream_paused and not _working and (value or not _background):
			$Audio.SetPaused(value)
			_wait()
var volume_db := -80.0:
	set(value):
		volume_db = value
		if not _working:
			$Audio.SetGain(_gain())

var _working := false
var _queued_start := -1.0
var _output := {"mode": 0, "id": "", "hz": 0 if OS.has_feature("windows") else 48000,
	"frames": 0, "play_exclusive": false}
var _candidate: Dictionary = {}
var _live_status := false
var _background := false

func _notification(what: int) -> void:
	if not is_node_ready():
		return
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		_update_summary()
	elif what == NOTIFICATION_WM_GO_BACK_REQUEST:
		if $Output.visible:
			$Output.hide()
			return
		# Pass Android back through the same focused modal and page handlers as Escape.
		for down in [true, false]:
			var event := InputEventKey.new()
			event.keycode = KEY_ESCAPE
			event.physical_keycode = KEY_ESCAPE
			event.pressed = down
			get_viewport().push_input(event)
	elif what == NOTIFICATION_APPLICATION_PAUSED or (what == NOTIFICATION_APPLICATION_FOCUS_OUT
			and OS.has_feature("windows") and (_output.mode == 1 or _candidate.get("mode", -1) == 1)):
		_background = true
		_queued_start = -1.0
		if $Home.visible and not _working and not $Audio.Measuring:
			if playing:
				stream_paused = true
			elif $Audio.MenuActive():
				$Audio.StopOutput()
				_wait()
	elif what == NOTIFICATION_APPLICATION_RESUMED or (what == NOTIFICATION_APPLICATION_FOCUS_IN
			and OS.has_feature("windows")):
		_background = false

func _ready() -> void:
	set_process(false)
	_originals = Originals.folder()
	var prefs := ConfigFile.new()
	if prefs.load(PREFS) == OK:
		for key in _output:
			var value: Variant = prefs.get_value("output", key, _output[key])
			if typeof(value) == typeof(_output[key]):
				_output[key] = value
	$Home.settings.visuals = _visuals
	$Home.settings.tuning = _tuning
	$Home.settings.offset_opened.connect(func(panel: Control) -> void:
		panel.configure_audio($Audio, _output, $Home.settings.shortcuts)
	)
	$Audio.CalibrationEnded.connect(func() -> void:
		if $Home.visible and is_inside_tree():
			_wait()
	)
	$Home.bind_output(self, _open)
	if _output.mode == 2 and _output.hz == 0:
		_output.hz = 48000
	if OS.has_feature("mobile"):
		_output.mode = 0
		_output.id = ""
		if _output.hz not in [44100,48000]:
			_output.hz = 48000
	_update_summary()
	$Home.bind_skins($Skins.open)
	$Skins.library.MenuLoaded.connect($Home.apply_menu_skin)
	$Skins.library.MenuLoaded.connect(func(_art: Dictionary) -> void: $Audio.SetMenuSkin($Skins.library))
	$Home.menu_cue.connect(_home_cue)
	$Skins.library.RefreshMenu()
	$Skins.visibility_changed.connect(_skin_visibility)
	$Drop.Identified.connect(_identified)
	$DropNotice/Timeout.timeout.connect($DropNotice.hide)
	get_window().files_dropped.connect(_drop_file)
	$Home.play_requested.connect(_enter_play)
	$Home.library_requested.connect(_enter_play.bind("", true))
	$Home.editor_requested.connect(_editor)
	$Home.online_requested.connect(_enter_play.bind("", false, true))
	$Home.downloads_opened.connect(_bind_home_downloads)
	$Audio.DevicesReady.connect($Output.show_devices)
	$Output.apply_requested.connect(_apply)
	$Watch.timeout.connect(_watch)
	if OS.has_feature("windows") and OS.has_feature("neko_player"):
		var updates := preload("res://app/WindowsUpdates.cs").new()
		add_child(updates)
		$Home.bind_updates(updates)

func _bind_home_downloads(page: Control) -> void:
	var model := preload("res://app/ChartDownloader.cs").new()
	page.add_child(model)
	page.move_child(model, 0)
	page.bind(model)
	page.closed.connect(func(browse: bool, identity: String) -> void:
		if browse:
			_enter_play("@downloads:" + identity)
	)

func _home_cue(kind: int) -> void:
	if not _background and not _working and $Home.visible and $Home.can_process():
		$Audio.HomeClick(kind, _output.mode, _output.id, _output.hz, _output.frames)

func _skin_visibility() -> void:
	if $Home.visible:
		$Home.process_mode = Node.PROCESS_MODE_DISABLED if $Skins.visible else Node.PROCESS_MODE_INHERIT
	$Drop.Cancel()
	if not $Skins.visible:
		$Skins.library.RefreshMenu()

func _drop_file(paths: PackedStringArray) -> void:
	if paths.is_empty() or $Output.visible:
		return
	if $Skins.visible:
		$Skins.import_files(paths)
		return
	if not $Home.visible or not $Home.can_process():
		return
	$DropNotice.hide()
	$Drop.Cancel()
	if $Home.drop_shortcuts(paths[0]):
		return
	$Drop.Inspect(paths)

func _identified(files: Dictionary) -> void:
	if not $Home.visible or not $Home.can_process() or $Output.visible or $Skins.visible:
		return
	if files.songs or files.replay:
		_enter_play("", false, false, files)
	elif files.skins:
		$Skins.import_files(files.skins)
	else:
		$DropNotice.show()
		$DropNotice/Timeout.start()

func _play_skins(paths: PackedStringArray, page: Control) -> void:
	move_child($Skins, -1)
	$Skins.import_files(paths)
	if $Skins.visible:
		page.process_mode = Node.PROCESS_MODE_DISABLED
		await $Skins.visibility_changed
		page.process_mode = Node.PROCESS_MODE_INHERIT

func _gain() -> float:
	return 0.0 if volume_db <= -80 else db_to_linear(volume_db)

func _leave_menu() -> bool:
	$Drop.Cancel()
	$DropNotice.hide()
	$Home.process_mode = Node.PROCESS_MODE_DISABLED
	$Watch.stop()
	_queued_start = -1.0
	if _working:
		await state_changed
		$Watch.stop()
	if $Output.visible:
		$Home.process_mode = Node.PROCESS_MODE_INHERIT
		return false
	if playing or _paused or $Audio.MenuActive():
		$Audio.StopOutput()
		_wait()
		await state_changed
	$Home.hide()
	return true

func _editor(song: Dictionary) -> void:
	if not await _leave_menu():
		return
	var editor := preload("res://pages/editor/editor.tscn").instantiate()
	add_child(editor)
	_keep_in_safe_area(editor)
	editor.bind($Audio, _output)
	editor.closed.connect(func(exported: String) -> void:
		if exported.is_empty():
			_leave_play(editor)
		else:
			editor.queue_free()
			_enter_play(exported)
	)
	editor.music(_originals.path_join(song.stream.resource_path.get_file()),song.title,song.bpm)

func _enter_play(source := "", manage := false, online := false, files := {}) -> void:
	if not await _leave_menu():
		return
	var page := preload("res://pages/play/play.tscn").instantiate()
	page.visuals = _visuals
	page.tuning = _tuning
	add_child(page)
	page.round_activity.connect($Pacing.round_activity)
	_keep_in_safe_area(page)
	page.closed.connect(_leave_play.bind(page))
	page.skins_dropped.connect(_play_skins.bind(page))
	page.bind_skins($Skins.library)
	page.set_originals(_originals)
	page.apply_menu_skin($Home.menu_skin)
	$Skins.library.MenuLoaded.connect(page.apply_menu_skin)
	page.open($Audio, _output, $Home.menu_preferences(), source, files)
	if manage:
		page.manage_library()
	elif online:
		page.open_online()

func _keep_in_safe_area(page: Control) -> void:
	if not OS.has_feature("mobile"):
		return
	var viewport := get_viewport()
	var update := _fit_page.bind(page)
	viewport.size_changed.connect(update)
	page.tree_exiting.connect(func() -> void: viewport.size_changed.disconnect(update), CONNECT_ONE_SHOT)
	update.call()

func _fit_page(page: Control) -> void:
	var screen := DisplayServer.screen_get_size()
	var safe := DisplayServer.get_display_safe_area().intersection(Rect2i(Vector2i.ZERO, screen))
	if not safe.has_area():
		return
	var units := get_viewport().get_visible_rect().size / Vector2(screen)
	var first := Vector2(safe.position) * units
	var last := Vector2(screen - safe.end) * units
	page.fit_safe_area(first, last)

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
	var endpoint := "ASIO" if _output.mode == 2 else "WASAPI"
	if OS.has_feature("mobile"):
		endpoint = "AAudio" if OS.has_feature("android") else "RemoteIO"
	$Home.set_output_summary(endpoint, _output.hz)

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
	if _background:
		return
	if _working:
		_queued_start = seconds
		return
	var path := _originals.path_join(stream.resource_path.get_file())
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
	if _background and playing:
		stream_paused = true
		return
	if _queued_start >= 0:
		var seconds := _queued_start
		_queued_start = -1.0
		play(seconds)
		return
	if playing:
		$Watch.start()
	state_changed.emit()

func _watch() -> void:
	if $Audio.Measuring:
		return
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
