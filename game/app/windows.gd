extends Node
## Binds the preview controls to the native transport on each supported platform.
signal finished
signal state_changed

const PREFS := "user://audio.cfg"
const Originals := preload("res://app/bundled_music.gd")
var _originals := ""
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
var _background := false

func _notification(what: int) -> void:
	if not is_node_ready():
		return
	if what == NOTIFICATION_WM_GO_BACK_REQUEST:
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
	elif what == NOTIFICATION_APPLICATION_PAUSED:
		_background = true
		_queued_start = -1.0
		if $Home.visible and not _working:
			if playing:
				stream_paused = true
			elif $Audio.MenuActive():
				$Audio.StopOutput()
				_wait()
	elif what == NOTIFICATION_APPLICATION_RESUMED:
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
	$Home.bind_output(self, _open)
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
	get_window().files_dropped.connect(_drop_file)
	$Home.play_requested.connect(_enter_play)
	$Home.library_requested.connect(_enter_play.bind("", true))
	$Home.editor_requested.connect(_editor)
	$Home.online_requested.connect(_enter_play.bind("", false, true))
	$Audio.DevicesReady.connect($Output.show_devices)
	$Output.apply_requested.connect(_apply)
	$Watch.timeout.connect(_watch)

func _home_cue(kind: int) -> void:
	if not _working and $Home.visible and $Home.can_process():
		$Audio.HomeClick(kind, _output.mode, _output.id, _output.hz, _output.frames)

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
	# Keep ambiguous folders and ZIPs available for skin import.
	var file := path.get_file()
	var etterna_input := file.begins_with("S") and file.trim_suffix("z").length() == 41 \
			and file.trim_suffix("z").substr(1).is_valid_hex_number(false)
	if path.get_extension().to_lower() in ["osu", "osz", "osb", "mc", "mcz", "qua", "qp", "sm", "ssc", "bms", "bme", "bml", "osr", "mr", "qr", "ettr", "gz"] or etterna_input \
			or _is_osu_library(path):
		_enter_play(path)
	else:
		$Skins.import_skin(path)

func _is_osu_library(path: String) -> bool:
	var name := path.get_file().to_lower()
	if name in ["osu!.exe", "osu!.db", "collection.db", "client.realm", "storage.ini"] or name.match("client_*.realm"):
		return true
	if not DirAccess.dir_exists_absolute(path) or FileAccess.file_exists(path.path_join("skin.ini")):
		return false
	if FileAccess.file_exists(path.path_join("osu!.db")) or FileAccess.file_exists(path.path_join("osu!.exe")) \
			or FileAccess.file_exists(path.path_join("storage.ini")) or name == "songs":
		return true
	var folder := path.get_base_dir() if name == "files" else path
	if FileAccess.file_exists(folder.path_join("client.realm")):
		return true
	if DirAccess.dir_exists_absolute(folder.path_join("files")):
		for file in DirAccess.get_files_at(folder):
			if file.to_lower().match("client_*.realm"):
				return true
	return false

func _gain() -> float:
	return 0.0 if volume_db <= -80 else db_to_linear(volume_db)

func _leave_menu() -> bool:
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

func _enter_play(source := "", manage := false, online := false) -> void:
	if not await _leave_menu():
		return
	var page := preload("res://pages/play/play.tscn").instantiate()
	add_child(page)
	_keep_in_safe_area(page)
	page.closed.connect(_leave_play.bind(page))
	page.bind_skins($Skins.library)
	page.set_originals(_originals)
	page.apply_menu_skin($Home.menu_skin)
	$Skins.library.MenuLoaded.connect(page.apply_menu_skin)
	page.open($Audio, _output, $Home.menu_preferences(), source)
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
	if _background and playing:
		stream_paused = true
		return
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
