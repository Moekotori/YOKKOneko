extends Node
## Binds the preview controls to the native transport on each supported platform.
signal finished
signal state_changed

const PREFS := "user://audio.cfg"
const OutputPreferences := preload("res://app/output_preferences.gd")
const Originals := preload("res://app/bundled_music.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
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
var _opening_library_track := false
var _queued_start := -1.0
var _output := {"mode": 0, "id": "", "hz": 0 if OS.has_feature("windows") else 48000,
	"frames": 0, "play_exclusive": false}
var _candidate: Dictionary = {}
var _quick_switch := false
var _live_status := false
var _background := false
var _play: Control
var _standby: Control
var _broadcast: Node
var _discord: Node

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
		if $Home.visible and playing and not _working and not $Audio.Measuring:
			stream_paused = true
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
	# The same drawer must remain visible and interactive while Home is hidden.
	$Home.settings.reparent(self, false)
	move_child($Home.settings, $Skins.get_index())
	$Home.settings.display.restore()
	$Home.settings.visuals = _visuals
	$Home.settings.tuning = _tuning
	$Home.settings.equalizer_changed.connect($Audio.SetEqualizer)
	$Audio.SetEqualizer(_tuning.value("eq_bass"), _tuning.value("eq_mid"), _tuning.value("eq_treble"))
	$FrameControls.bind(_tuning, $Pacing, $Home.settings)
	$Home.settings.skin_library = $Skins.library
	$Home.settings.offset_opened.connect(func(panel: Control) -> void:
		panel.configure_audio($Audio, _output, $Home.settings.shortcuts, _play.preview if _play else null)
	)
	$Audio.CalibrationEnded.connect(func() -> void:
		if $Home.visible and is_inside_tree():
			_wait()
	)
	$Home.bind_output(self, _open)
	_output = OutputPreferences.resolve(_output)
	if OS.has_feature("mobile"):
		_output.mode = 0
		_output.id = ""
		if _output.hz not in [44100,48000]:
			_output.hz = 48000
	_update_summary()
	$Home.bind_skins($Skins.open)
	$Skins.layout_requested.connect(func(editor: Control, keys: int, skin: String) -> void:
		editor.closed.connect($Home.settings.refresh_hud, CONNECT_ONE_SHOT)
		editor.open(_tuning, $Home.settings.shortcuts, _visuals, $Home.menu_preferences().motion,
			{"keys": keys}, null, $Skins.library, null, skin))
	$Skins.visibility_changed.connect(_skin_visibility)
	$Drop.Identified.connect(_identified)
	get_window().files_dropped.connect(_drop_file)
	$Home.play_requested.connect(_enter_play)
	$Home.library_requested.connect(_enter_play.bind("", true))
	$Home.editor_requested.connect(_editor)
	$Home.downloads_opened.connect(_bind_home_downloads)
	$Audio.DevicesReady.connect($Output.show_devices)
	$Output.apply_requested.connect(_apply)
	$Watch.timeout.connect(_watch)
	if OS.has_feature("windows") and OS.has_feature("neko_player"):
		var updates := preload("res://app/WindowsUpdates.cs").new()
		add_child(updates)
		$Home.bind_updates(updates)
	$Home.player.shuffle_requested.connect($Music.Move)
	$Music.Picked.connect($Home.player.library_track.bind(true))
	$Music.CoverReady.connect($Home.player.set_cover)
	if OS.has_feature("windows"):
		# Build the controls before the first menu frame. Only the active page owns input and audio.
		_broadcast = preload("res://app/WindowsBroadcast.cs").new()
		add_child(_broadcast)
		$Home.settings.bind_broadcast(_broadcast)
		_discord = preload("res://app/WindowsDiscord.cs").new()
		add_child(_discord)
		$Home.settings.bind_discord(_discord)
		_standby = _create_play()
		_discord.WatchPage($Home.settings, "settings.title")
		_discord.WatchPage($Skins, "skins.title")
		$Home.player.playback_changed.connect(_presence_music)
		var inbox := preload("res://components/discord/inbox.tscn").instantiate()
		add_child(inbox)
		inbox.bind(_discord.Social, _can_offer_invite)
		inbox.opened.connect(_open_invite)
		_standby.round_activity.connect(inbox.hide.unbind(2))
		_standby.prepare_library($Music)
		_bind_osu()
	$Home.visibility_changed.connect(_backup_at_home)
	_backup_at_home()
	$Music.Move(1)

func _backup_at_home() -> void:
	if $Home.visible:
		$Backup.Start()
	else:
		$Backup.Cancel()

func _presence_music(active: bool) -> void:
	var player: Control = $Home.player
	_discord.HomeTrack($Music, player.track.title if active else "", player.index < 0,
		get_playback_position() if active else 0.0, duration_seconds() if active else 0.0)

func _can_offer_invite() -> bool:
	if $Home.settings.visible or $Skins.visible or $Output.visible or _working:
		return false
	return _play.can_offer_invite() if _play else $Home.visible and $Home.can_process() and not $Home.sheet.visible

func _open_invite(invite: Dictionary) -> void:
	if not _play:
		await _enter_play()
	while _play and _discord.Enabled and Time.get_ticks_msec() < invite.expires:
		if _can_offer_invite():
			_play.open_invite(invite)
			return
		await get_tree().create_timer(0.25).timeout

func _bind_osu() -> void:
	var sync := preload("res://app/osu_sync.gd").new()
	add_child(sync)
	var drawer: Control = $Home.settings
	drawer.osu_sync = sync
	sync.bind(drawer.shortcuts, _visuals, _tuning, $Skins.library, _standby.scroll_preferences(), func() -> bool:
		if drawer.visible or $Skins.visible or $Output.visible:
			return false
		return _play.can_sync_osu() if _play else $Home.visible and $Home.can_process() and not $Home.sheet.visible
	)
	sync.offered.connect($Home.offer_osu)
	sync.changed.connect(func() -> void:
		drawer.synced()
		if _play:
			_play.refresh_osu(drawer.shortcuts)
	)
	drawer.mount_requested.connect(func(path: String) -> void:
		if _play:
			_play.mount_osu(path)
		else:
			_enter_play("", false, {"osu_mount": path})
	)

func _bind_home_downloads(page: Control) -> void:
	if _discord:
		_discord.WatchPage(page, "download.title")
	var model := preload("res://app/ChartDownloader.cs").new()
	page.add_child(model)
	page.move_child(model, 0)
	page.bind(model)
	page.closed.connect(func(browse: bool, identity: String) -> void:
		if browse:
			_enter_play("@downloads:" + identity)
	)

func _skin_visibility() -> void:
	if $Skins.visible:
		var page := _play if _play else _standby
		if page:
			$Skins.scroll = page.scroll_preferences()
		else:
			# Mobile creates the play page only when entering song selection.
			var scroll := preload("res://app/play_speed.gd").new()
			$Skins.add_child(scroll)
			scroll.bind(preload("res://bridge/ScrollSpeedBridge.cs").new(), [])
			$Skins.scroll = scroll
			$Skins.hidden.connect(scroll.queue_free, CONNECT_ONE_SHOT)
		$Skins.reveal($Home.menu_preferences().motion)
	$Home.settings.process_mode = Node.PROCESS_MODE_DISABLED if $Skins.visible else Node.PROCESS_MODE_INHERIT
	if $Home.visible:
		$Home.process_mode = Node.PROCESS_MODE_DISABLED if $Skins.visible else Node.PROCESS_MODE_INHERIT
	$Drop.Cancel()

func _drop_file(paths: PackedStringArray) -> void:
	if paths.is_empty() or $Output.visible:
		return
	if $Skins.visible:
		$Skins.import_files(paths)
		return
	if $Home.settings.visible:
		$Home.drop_shortcuts(paths[0])
		return
	if not $Home.visible or not $Home.can_process():
		return
	$DropNotice.clear()
	$Drop.Cancel()
	$Drop.Inspect(paths)

func _identified(files: Dictionary) -> void:
	if not $Home.visible or not $Home.can_process() or $Output.visible or $Skins.visible or $Home.settings.visible:
		return
	if files.songs or files.replay:
		_enter_play("", false, files)
	elif files.skins:
		$Skins.import_files(files.skins)
	else:
		$DropNotice.post("library.unsupported", [], $DropNotice.Kind.WARNING)

func _play_skins(paths: PackedStringArray, page: Control) -> void:
	move_child($Skins, -1)
	$Skins.import_files(paths)
	if $Skins.visible:
		page.process_mode = Node.PROCESS_MODE_DISABLED
		await $Skins.visibility_changed
		page.process_mode = Node.PROCESS_MODE_INHERIT

func _gain() -> float:
	return 0.0 if volume_db <= -80 else db_to_linear(volume_db)

func _leave_menu(to_picker := false) -> bool:
	$Music.CancelPick()
	$Drop.Cancel()
	$DropNotice.clear()
	$Home.process_mode = Node.PROCESS_MODE_DISABLED
	$Watch.stop()
	_queued_start = -1.0
	if _working and to_picker and not $Output.visible and $Audio.CanHandOffPreview():
		# The picker will cancel this open through PreviewSession, then queue its
		# own track. Do not let the old completion start the home player again.
		set_process(false)
		_working = false
		_opening_library_track = false
	elif _working:
		await state_changed
		$Watch.stop()
	if $Output.visible:
		$Home.process_mode = Node.PROCESS_MODE_INHERIT
		return false
	if to_picker:
		# The picker takes the same preview session and can stop it while the first list loads.
		playing = false
		_paused = false
		state_changed.emit()
	elif playing or _paused:
		$Audio.StopOutput()
		_wait()
		await state_changed
	PageTurn.forward(self, $Home.menu_preferences().motion)
	$Home.hide()
	return true

func _editor(song: Dictionary) -> void:
	if not await _leave_menu():
		return
	var editor := preload("res://pages/editor/editor.tscn").instantiate()
	add_child(editor)
	if _discord:
		_discord.WatchPage(editor, "home.editor")
	_keep_in_safe_area(editor)
	editor.bind($Audio, _output)
	editor.closed.connect(func(exported: String) -> void:
		if exported.is_empty():
			_leave_play(editor)
		else:
			editor.queue_free()
			_enter_play(exported)
	)
	if song.has("stream"):
		editor.music(_originals.path_join(song.stream.resource_path.get_file()), song.title, song.bpm)
	else:
		editor.home_chart($Music)

func _enter_play(source := "", manage := false, files := {}) -> void:
	if _play or not await _leave_menu(true):
		return
	$Music.Reset()
	_play = _standby if _standby else _create_play()
	_standby = null
	_play.open($Audio, _output, $Home.menu_preferences(), source, files)
	if manage:
		_play.manage_library()

func _create_play() -> Control:
	var page := preload("res://pages/play/play.tscn").instantiate()
	page.hide()
	page.process_mode = Node.PROCESS_MODE_DISABLED
	page.keep_preview = $Music.TakePreview
	page.visuals = _visuals
	page.tuning = _tuning
	add_child(page)
	move_child(page, $Home.settings.get_index())
	page.bind_settings($Home.settings, $Home.open_settings, $Home.menu_preferences)
	if OS.has_feature("windows"):
		page.quick_output.bind(_output)
		page.quick_output.refresh_requested.connect($Audio.RefreshDevices)
		$Audio.DevicesReady.connect(page.quick_output.show_devices)
		page.quick_output.apply_requested.connect(_apply.bind(true))
	if _broadcast:
		page.bind_broadcast(_broadcast)
	if _discord:
		page.bind_discord(_discord)
	page.round_activity.connect($FrameControls.round_activity)
	$FrameControls.align_below(page.selection_list)
	_keep_in_safe_area(page)
	page.closed.connect(_leave_play.bind(page))
	page.skins_dropped.connect(_play_skins.bind(page))
	page.bind_skins($Skins.library)
	page.set_originals(_originals)
	return page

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
	var from_play := page == _play
	_play = null
	if from_play and OS.has_feature("windows"):
		_standby = page
		page.park()
	else:
		page.queue_free()
	$Home.process_mode = Node.PROCESS_MODE_INHERIT
	if from_play:
		if page.home_track:
			_opening_library_track = true
			_wait()
			$Home.player.library_track(page.home_track)
		else:
			$Music.Move(1)
	$Home.show()
	PageTurn.back(self, $Home.menu_preferences().motion)

func _open(message := "") -> void:
	_live_status = message.is_empty()
	$Output.open(_output, message if message else ("" if _working else $Audio.OutputStatus()),
			$Home.menu_preferences().motion, $Home.settings.visible)
	$Audio.RefreshDevices()

func _apply(settings: Dictionary, quick := false) -> void:
	if _working or (_play and _play.preview.Busy()):
		if quick:
			_play.quick_output.complete("audio.wait")
		else:
			_live_status = false
			$Output.report("audio.wait")
		return
	_candidate = OutputPreferences.resolve(_output, settings)
	_quick_switch = quick
	if playing or stream_paused or (_play and _play.preview.Duration() > 0):
		# Keep selection suspended if the output window closes mid-switch.
		if _play:
			if quick:
				_play.switching_output(true)
			else:
				$Home.settings.process_mode = Node.PROCESS_MODE_DISABLED
		$Audio.SwitchOutput(_candidate.mode, _candidate.id, _candidate.hz, _candidate.frames)
		_wait()
	else:
		_save_output()

func _update_summary() -> void:
	var endpoint := "ASIO" if _output.mode == 2 else "WASAPI"
	if OS.has_feature("mobile"):
		endpoint = "AAudio" if OS.has_feature("android") else "RemoteIO"
	$Home.set_output_summary(endpoint, _output.hz)

func _save_output() -> void:
	_output.merge(_candidate, true)
	if _play:
		_play.output_changed()
	_update_summary()
	_candidate = {}
	var prefs := ConfigFile.new()
	for key in _output:
		prefs.set_value("output", key, _output[key])
	_live_status = prefs.save(PREFS) == OK
	if _quick_switch:
		_finish_quick_switch("" if _live_status else "audio.save_error")
	elif not _live_status:
		$Output.report("audio.save_error")
	else:
		$Output.report($Audio.OutputStatus() if playing else "audio.saved")

func _finish_quick_switch(error: String) -> void:
	_quick_switch = false
	_play.switching_output(false)
	_play.quick_output.complete(error)

func play(seconds := 0.0) -> void:
	if stream:
		$Music.Reset()
	if _background:
		return
	if _working:
		_queued_start = seconds
		return
	var path := _originals.path_join(stream.resource_path.get_file()) if stream else ""
	_opening_library_track = not stream
	$Audio.PlayTrack(path, _output.mode, _output.id, _output.hz, _output.frames, seconds, _gain(), $Music)
	_wait()

func seek_track(seconds: float) -> void:
	if _background or _working or $Audio.Measuring:
		return
	if playing or _paused:
		$Audio.SeekTrack(seconds)
		_wait()
	else:
		play(seconds)

func duration_seconds() -> float:
	return 0.0 if _working else $Audio.DurationSeconds()

func get_playback_position() -> float:
	return 0.0 if _working else $Audio.PositionSeconds()

func read_spectrum() -> PackedByteArray:
	if _working or not playing or _play or $Audio.Measuring:
		return PackedByteArray()
	return $Audio.ReadSpectrum()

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
	# Song previews own their transport and end-of-track handling.
	playing = not _play and $Audio.Running()
	_paused = not _play and $Audio.Paused()
	var error: String = $Audio.ErrorMessage()
	if _opening_library_track:
		_opening_library_track = false
		if not playing and not _paused and _queued_start < 0 and not _background and $Home.can_process():
			# A cached library path may no longer exist. Keep the menu usable offline.
			$Home.player.shuffle()
			return
	if error:
		_candidate = {}
		if _quick_switch:
			_finish_quick_switch(error)
		else:
			_open(error)
	elif not _candidate.is_empty():
		_save_output()
	if _play and not $Skins.visible:
		$Home.settings.process_mode = Node.PROCESS_MODE_INHERIT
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
