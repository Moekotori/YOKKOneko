extends Control

signal closed
signal skins_dropped(paths: PackedStringArray)
signal round_activity(playing: bool, manual_lanes: int)
signal editor_opened(editor: Control)
const Profile := preload("res://app/shortcuts.gd")
const Visuals := preload("res://app/play_visuals.gd")
const Tuning := preload("res://app/play_tuning.gd")
const PlayOptions := preload("res://app/play_options.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const RoundTransition := preload("res://pages/play/round_transition.gd")
const ChartEntry := preload("res://pages/play/chart_entry.gd")
const MENU_BACKGROUND := preload("res://assets/home/seaside.png")
var visuals: Visuals
var tuning: Tuning
var shortcuts := Profile.new()
var _audio: Node
var _output: Dictionary
var _state := "select"
var _editor: Control
var _activity := preload("res://app/window_activity.gd").new()
var _watching := false
var _motion := true
var _pending_round: Dictionary = {}
var _art_chart := -1
var _chart_art: Texture2D:
	set(value):
		_chart_art = value
		$Art.texture = value if value else MENU_BACKGROUND
		$Storyboard.SetChartArt(value != null)
var keep_preview: Callable
var home_track: Dictionary = {}
@onready var card := $Overlay/Card
@onready var _rotation := $Overlay/Rotation
@onready var preview := $Preview
@onready var selection_list: Control = $Select.carousel
@onready var quick_output: Node = $Select.popups.quick_output
@onready var _entry := ChartEntry.new($Select, $Field)

func bind_broadcast(output: Node) -> void:
	output.Bind($Round)

func bind_discord(presence: Node) -> void:
	presence.BindRound($Round)
	$Online.bind_discord(presence)
	presence.WatchPage(self, "discord.select")
	presence.WatchPage($Dan, "dan.short")
	presence.WatchPage($Downloads, "download.title")
	presence.WatchPage($Mods, "keys.mods")
	presence.WatchPage($Judgement, "keys.judgement")
	presence.WatchPage($SkinPicker, "skins.title")
	presence.WatchPage($OffsetPanel, "offset.title")
	presence.WatchPage($Online.view, "net.title")
	presence.WatchPage($Profile.view, "home.profile")
	editor_opened.connect(presence.WatchPage.bind("home.editor"))
	$Select.chart_changed.connect(func(chart: Dictionary) -> void:
		presence.SelectChart($Catalog, chart.get("index", -1), chart.get("title", ""), chart.get("artist", ""),
			chart.get("layout", ""), chart.get("version", ""))
	)

func bind_skins(library: Node) -> void:
	$Round.BindSkins(library)
	$PauseSkins.BindRound($Round, $Field)
	$PauseMenu.bind_skins(library, $PauseSkins, $Round)
	$SkinPicker.bind($SongSkins, library)
	$SkinPicker.layout_requested.connect(func(editor: Control, keys: int, skin: String) -> void:
		var selected: Dictionary = $SkinPicker.chart.merged({"keys": keys}, true)
		editor.open(tuning, shortcuts, visuals, _motion, selected, null, library, null, skin))
	$Scroll.selected_skin = $SongSkins.SelectedSkinId.bind($Catalog)
	$Select.skins_requested.connect(_open_chart_skins.bind(_resume_selection_after_skins))
	$Dan.skins_requested.connect(_open_chart_skins.bind($Dan.skins_closed))

func _open_chart_skins(chart: Dictionary, motion: bool, resume_page: Callable) -> void:
	$SongSkins.SelectChart($Catalog, chart.get("index", -1))
	$SkinPicker.closed.connect(resume_page, CONNECT_ONE_SHOT)
	$SkinPicker.open(motion, chart)

func _resume_selection_after_skins() -> void:
	$Select.process_mode = Node.PROCESS_MODE_INHERIT

func set_originals(path: String) -> void:
	$Catalog.SetDemoFolder(path)

func output_changed() -> void:
	preview.ConfigureOutput(_output.mode, _output.id, _output.hz, _output.frames)
	$OffsetPanel.configure_audio(_audio, _output, shortcuts, preview)

func switching_output(busy: bool) -> void:
	process_mode = Node.PROCESS_MODE_DISABLED if busy else Node.PROCESS_MODE_INHERIT
	$Select.bars.player.switching_output(busy)

func prepare_library(music: Node) -> void:
	music.PrepareSelection($Catalog)
	$CacheTimeout.start()

func scroll_preferences() -> Node:
	return $Scroll

func can_sync_osu() -> bool:
	return _state == "select" and $Select.can_sync_osu()

func can_offer_invite() -> bool:
	return _state == "select" and $Select.can_open_online()

func open_invite(invite: Dictionary) -> void:
	$Online.accept_invite(invite)
	$Select.open_online()

func refresh_osu(keys: Profile) -> void:
	_bind_keys(keys)
	$Select.popups.bind_visuals(visuals)

func mount_osu(path: String) -> void:
	$Select.mount_osu(path)

func park() -> void:
	hide()
	process_mode = Node.PROCESS_MODE_DISABLED
	$Select.park()
	$Catalog.Park()
	$CacheTimeout.start()

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	# Leave artwork full bleed. Only interactive content avoids cutouts and system gestures.
	$Select.fit_safe_area(first, last)
	$Dan.fit_safe_area(first, last)
	$PauseMenu.fit_safe_area(first, last)
	$Overlay.fit_safe_area(first, last)
	$SkinPicker.offset_left = first.x
	$SkinPicker.offset_top = first.y
	$SkinPicker.offset_right = -last.x
	$SkinPicker.offset_bottom = -last.y
	$Field.offset_left = first.x
	$Field.offset_top = first.y
	$Field.offset_right = -last.x
	$Field.offset_bottom = -last.y
	$RoundControls.offset_left = first.x
	$RoundControls.offset_top = first.y
	$RoundControls.offset_right = -last.x
	$RoundControls.offset_bottom = -last.y
	$ReplayControls.offset_left = first.x
	$ReplayControls.offset_top = first.y
	$ReplayControls.offset_right = -last.x
	$ReplayControls.offset_bottom = -last.y
	if is_instance_valid(_editor):
		_editor.fit_safe_area(first, last)

func open(audio: Node, output: Dictionary, preferences := {}, source := "", files := {}) -> void:
	$CacheTimeout.stop()
	var first := _audio == null
	_state = "select"
	home_track = {}
	_audio = audio
	_output = output
	if preferences:
		_apply_menu_preferences(preferences)
		$Select.popups.bind_visuals(visuals)
	$Preview.Bind(audio, $Catalog, $Mods/Model, output.mode, output.id, output.hz, output.frames)
	$OffsetPanel.configure_audio(audio, output, shortcuts, $Preview)
	_sync_stars()
	process_mode = Node.PROCESS_MODE_INHERIT
	show()
	if first:
		$Select.bind($Catalog, $Preview, source, files)
	else:
		$Select.enter(source, files)

func bind_settings(drawer: Control, show_settings: Callable, preferences: Callable) -> void:
	var menu: Dictionary = preferences.call()
	$Select.level_changed.connect(menu.set_level)
	$Select.motion_changed.connect(menu.set_motion)
	$Select.fullscreen_requested.connect(menu.fullscreen)
	PlayOptions.bind_settings($Select, drawer, $Judgement, show_settings, func() -> void:
		_apply_menu_preferences(preferences.call())
		$OffsetPanel.configure_audio(_audio, _output, shortcuts, $Preview)
		_sync_stars()
	)

func _apply_menu_preferences(preferences: Dictionary) -> void:
	_motion = preferences.get("motion", true)
	_bind_keys(preferences.get("shortcuts", shortcuts))
	$Select.configure(preferences)

func _choose_stars(system: int) -> void:
	if system == tuning.value("stars"):
		return
	if tuning.write({"stars": system}, "") != OK:
		$Select.show_status("studio.save_error")
		return
	_sync_stars()

func _sync_stars() -> void:
	var system := tuning.value("stars")
	$Select.popups.show_star_system(system)
	if $Catalog.SetStarOptions(system, $Mods/Model, $Preview):
		$Select.ratings_changed(system)

func _open_profile(motion: bool) -> void:
	$Profile.open(motion, tuning.value("stars"), $Catalog, $Preview)

func manage_library() -> void:
	$Catalog.Scanned.connect(_manage_after_scan, CONNECT_ONE_SHOT)

func _manage_after_scan(_message: String) -> void:
	$Select.manage_library()

func _bind_keys(profile: Profile) -> void:
	shortcuts = profile
	$Field.ScratchAxis = profile.scratch_axis
	$Catalog.AutoScratch = profile.auto_scratch
	$Select.bind_keys(profile)
	$Mods.shortcuts = profile
	for widget in [$Select.speed, $PauseMenu]:
		widget.bind_keys(profile)

func _ready() -> void:
	$ArchivePassword.bind($Catalog)
	$Round.BindField($Field)
	$CacheTimeout.timeout.connect($Catalog.ReleaseCache)
	$Controllers.Command.connect(_device_command)
	$Controllers.Interrupted.connect($Round.InputInterrupted)
	$Select.skins_dropped.connect(skins_dropped.emit)
	$Downloads.bind($Downloader)
	$Select.downloads_requested.connect($Downloads.open)
	$Select.dan_requested.connect(_open_dan)
	$Dan.bind_downloads($Downloader)
	$Dan.import_requested.connect($Select.import_dan)
	$Dan.closed.connect(_close_dan)
	$Dan.launch.connect(_begin)
	$Downloads.closed.connect($Select.downloads_closed)
	if not visuals:
		visuals = Visuals.new(true)
	$Select.popups.bind_visuals(visuals)
	$Select.popups.hidden.connect(visuals.save)
	$PauseMenu.visuals = visuals
	$PauseMenu.volume = $Select.popups.volume
	if not tuning:
		tuning = Tuning.new()
	PlayOptions.bind_mixer($Select, tuning)
	$PauseMenu.tuning = tuning
	$Studio.bind($Sheet, $Overlay.report, tuning, $Round)
	$Offsets.bind(tuning, $Select, $OffsetPanel, $PauseMenu, $Round)
	$Select.star_system_requested.connect(_choose_stars)
	$Mods.applied.connect(_sync_stars.unbind(1))
	$Select.edit_requested.connect(_edit)
	$Select.profile_requested.connect(_open_profile)
	$Online.bind_round($Round)
	$Select.online_requested.connect(func(song: Dictionary) -> void:
		$Online.open($Catalog, song, $Mods/Model, $Judgement/Model, _motion)
	)
	$Online.closed.connect(func() -> void: $Select.process_mode = Node.PROCESS_MODE_INHERIT)
	$Online.profile.connect(func() -> void:
		$Select.suspend_for_mods()
		_open_profile(_motion)
	)
	$Online.located.connect($Select.focus_online_chart)
	$Online.launch.connect(_begin)
	$Profile.find_pattern.connect($Select.filter_pattern)
	$Profile.avatar_changed.connect($Select.set_avatar)
	$Profile.player_name_changed.connect($Select.set_player_name)
	$Profile.player_name_changed.connect(card.set_player_name)
	$Profile.player_name_changed.connect($Field.SetHudPlayer)
	$Profile.closed.connect(func() -> void: $Select.process_mode = Node.PROCESS_MODE_INHERIT)
	$Select.motion_changed.connect(func(value: bool) -> void: _motion = value)
	$Studio.rate.connect($Round.WatchSpeed)
	$Studio.seek.connect($Round.SeekReplay)
	$Studio.section.connect(_review_section)
	$Studio.moment_requested.connect(_review_moment)
	card.moment_requested.connect(_review_moment)
	_rotation.next.connect(func(details: Dictionary) -> void:
		_pending_round = details
		$Round.Leave()
	)
	$Studio.watch.connect(func(index: int, id: String) -> void:
		_pending_round = {"index": index, "replay_path": "@local:" + id}
		$Round.Leave()
	)
	card.analysis_requested.connect(func() -> void: $Studio.report($Round.Results(), _motion))
	card.retry_requested.connect(_retry)
	card.leave_requested.connect($Round.Leave)
	$PauseMenu.replay_speed_requested.connect(func() -> void: $Studio.paused($Round.Position(), _motion))
	$PauseMenu.resume_requested.connect(_continue)
	$PauseMenu.retry_requested.connect(_retry)
	$PauseMenu.leave_requested.connect($Round.Leave)
	$PauseMenu.preparation_changed.connect(func(ms: int) -> void:
		if tuning.write({"resume_ms": ms}, "") != OK:
			$PauseMenu.save_failed(tuning.value("resume_ms"))
	)
	$PauseMenu.mix_changed.connect(func(music: int, hits: int) -> void:
		if tuning.write({"music": music, "hits": hits}, "") != OK:
			$PauseMenu.save_failed(tuning.value("resume_ms"))
		elif _state == "paused":
			$Round.SetPausedMix(music, hits)
	)
	_bind_keys(shortcuts)
	$Scroll.direction_changed.connect($Field.SetScrollDirection)
	$Scroll.bind($Field.ScrollSettings(), [$Select.speed, $PauseMenu.speed])
	$SkinPicker.scroll = $Scroll
	$PauseMenu.skin_picker.scroll = $Scroll
	$Select.score_mods_requested.connect($Mods.use_score)
	$Select.mod_requested.connect(_open_mods)
	PlayOptions.bind($Select, $Mods, $Judgement, $Scroll)
	$Select.chosen.connect(_begin)
	$Select.back.connect(_home)
	$RoundControls.setup($Round, $Offsets, $Field)
	$ReplayControls.menu_requested.connect($Round.PauseRound)
	$ReplayControls.practice_requested.connect(_review_section.bind(-1, true))
	$ReplayControls.leave_requested.connect($Round.Leave)
	$Field.PauseRequested.connect(_pause)
	$QuickActions.retry_requested.connect(_retry)
	$QuickActions.exit_requested.connect(_quick_exit)
	$PauseMenu.actions_hidden.connect($QuickActions.cancel)
	$OffsetPanel.visibility_changed.connect($QuickActions.cancel)
	$Sheet.visibility_changed.connect($QuickActions.cancel)
	$Overlay.report.page_changed.connect($QuickActions.cancel)
	$Round.StateChanged.connect(_show_state)
	$Overlay.failure_skipped.connect($Round.SkipOutro)
	$Round.HudPreparing.connect(_prepare_hud)
	$Round.ReplayReady.connect(_replay_ready)
	$Catalog.CoverLoaded.connect(_chart_cover)

func _exit_tree() -> void:
	$Offsets.store_adjustment()
	if visuals:
		visuals.save()

func _open_mods(motion: bool) -> void:
	var song: String = $Select.suspend_for_mods()
	$Mods.open(song, $Select.current_cover(), motion, $Select.current_bpm())

func _leave_selection(to_home := false, launch := false) -> bool:
	if _state != "select":
		return false
	_state = "leaving"
	$Select.suspend(to_home and keep_preview.is_valid())
	if launch and _motion and _activity.accepts_input:
		_entry.start()
	visuals.save()
	$Scroll.save()
	if to_home and keep_preview.is_valid():
		home_track = keep_preview.call($Preview)
		if home_track:
			return true
	return await _stop_preview()

func _stop_preview() -> bool:
	if $Preview.StopPreview():
		var error: String = await $Preview.Stopped
		if error:
			_show_state("error", error)
			return false
	return true

func _open_dan(index: int, motion: bool) -> void:
	if not await _leave_selection():
		return
	_state = "dan"
	PageTurn.forward(self, motion)
	$Select.hide()
	$Dan.open($Catalog, $Round.ModSelector, $Round.RuleSelector, $Preview, index, motion)

func _close_dan() -> void:
	_state = "select"
	PageTurn.back(self, _motion)
	$Select.show()
	$Select.resume()

func _edit(index: int) -> void:
	if not await _leave_selection():
		return
	_state = "edit"
	PageTurn.forward(self, _motion)
	$Select.hide()
	var editor := preload("res://pages/editor/editor.tscn").instantiate()
	_editor = editor
	add_child(editor)
	editor_opened.emit(editor)
	editor.fit_safe_area(Vector2($Field.offset_left, $Field.offset_top), -Vector2($Field.offset_right, $Field.offset_bottom))
	editor.bind(_audio, _output)
	editor.closed.connect(func(exported: String) -> void:
		editor.queue_free()
		_editor = null
		_state = "select"
		PageTurn.back(self, _motion)
		$Select.show()
		$Select.resume(exported)
	)
	editor.chart($Catalog, index)

func _home() -> void:
	if await _leave_selection(true):
		$Online.end_stream()
		if $Catalog.Scanned.is_connected(_manage_after_scan):
			$Catalog.Scanned.disconnect(_manage_after_scan)
		closed.emit()

func _prepare_hud(keys: int, skin: String) -> void:
	var mania := Profile.mania_layout($Round.ChartFormatName)
	$Field.BindLayout(shortcuts.lanes(keys, mania), shortcuts.center_alt(keys), shortcuts.additional(keys, mania))
	tuning.hud.prepare_pictures(keys, skin)
	$Round.ShowCurve = tuning.hud.uses_panel(keys, skin, "Curve")
	$Round.ShowDanMeter = tuning.hud.uses_panel(keys, skin, "DanMeter")

func _begin(index: int, details: Dictionary) -> void:
	if _state == "dan" and details.has("dan_ticket"):
		_state = "leaving"
		if not await _stop_preview():
			return
	elif not await _leave_selection(false, true):
		return
	$Controllers.PrepareMidi(Profile.Devices.bound(shortcuts.devices.midi))
	_watching = details.has("replay_path")
	if details.get("rotation", false):
		_rotation.visit($Catalog, index)
	else:
		_rotation.clear()
	$ReplayControls.begin()
	$Online.prepare($Round, details)
	if _watching:
		card.set_track("%s", [&"play.replay"])
		_chart_art = null
	else:
		var layout: String = details.get("layout", "%dK" % details.keys)
		card.set_track("%s    /    %s    /    %s" % [details.title, layout, details.version])
		_request_art(index, details.title)
	$Shade.color = Color(0, 0, 0, visuals.dim / 100.0)
	$Round.ShowStoryboard = visuals.storyboard
	$Round.ShowVideo = visuals.video
	$RoundControls.prepare(shortcuts, true,
			[] if _watching else $Catalog.Scores(index, false, 0, 5).rows, details.get("lanes", details.get("keys", 0)),
			Profile.mania_layout(details.get("format", "")))
	$Offsets.round_chart(details)
	tuning.apply($Field, $Round, details)
	$Round.StartChart(_audio, $Catalog, index, _output.mode, _output.id, _output.hz, _output.frames,
			details.get("replay_path", ""), shortcuts.auto_scratch, _output.get("play_exclusive", false),
			details.get("autoplay", false), details.get("dan_ticket"),
			not (details.get("match", false) or details.get("daily", false)
				or details.get("event_round", false) or details.get("rotation", false)))

func _review_moment(at: int, practice: bool) -> void:
	_review_section(-1, practice, maxi(0, at))

func _review_section(index: int, practice: bool, at: int = -1) -> void:
	$Online.abandon()
	$Online.end_stream()
	if practice:
		var chart: Dictionary = $Round.ReviewChart()
		$Offsets.round_chart(chart)
		tuning.apply($Field, $Round, chart)
	else:
		$Offsets.round_chart({})
		$ReplayControls.begin(true)
	if at >= 0:
		$Round.ReviewMoment(at, practice)
	else:
		$Round.ReviewSection(index, practice)

func _replay_ready(index: int, title: String, version: String, _keys: int, player: String, profile: String) -> void:
	var performer := "    /    " + player if player else ""
	card.set_track("%s · %s    /    %s    /    %s%s", [&"play.replay", profile, title, version, performer])
	_request_art(index, title)

func _request_art(index: int, title: String) -> void:
	# Enter can beat the selection's asynchronous full-size cover request.
	_art_chart = index
	_chart_cover(index, true, $Select.chart_cover(index, title))

func _chart_cover(index: int, full: bool, texture: Texture2D) -> void:
	if not full or index != _art_chart or index < 0:
		return
	_chart_art = texture
	if _state == "paused":
		$PauseMenu.set_cover(texture)
	elif _state == "results":
		$Overlay.set_cover(texture)
	if texture and _state in ["playing", "paused", "replay_paused"] and not $Storyboard.ReplacesArt():
		$Shade.present($Shade.color.a, $Storyboard.visible, false)

func _show_state(state: String, message: String) -> void:
	$QuickActions.cancel()
	var previous := _state
	_state = state
	if state in ["skipping", "seeking"]:
		# Keep the last rendered lanes and storyboard while the audio stream seeks.
		if state == "skipping":
			$RoundControls.skipping()
		else:
			$RoundControls.running(false)
		$Storyboard.set_process(false)
		return
	var on_field := state in ["playing", "replay_paused"]
	var running: Dictionary = $Round.Position() if on_field else {}
	if on_field:
		$Scroll.enter_round(running, $Field.HudSkinId())
		_watching = running.watch
	if not on_field or not _watching:
		$ReplayControls.dismiss()
	if state != "playing":
		$RoundControls.running(false)
	if state in ["paused", "results", "error", "select"]:
		$Offsets.store_adjustment()
	if state == "results" and _advance_dan(false):
		return
	var lanes := int(running.keys) if not running.is_empty() and $Round.AcceptsLaneInput() else 0
	var commands := Profile.ROUND if on_field or state == "paused" else (["retry"] if state == "results" else [])
	var mania := Profile.mania_layout($Round.ChartFormatName)
	$Controllers.Route($Field, shortcuts.device_row("hid", lanes, commands, mania),
			shortcuts.device_row("midi", lanes, commands, mania), PackedStringArray(commands))
	if state in ["select", "error"]:
		$Controllers.PrepareMidi(PackedStringArray())
	if state == "loading" and not _activity.accepts_input:
		_apply_round_focus()
	var playing := state == "playing"
	$RoundCursor.set_active(playing and _activity.accepts_input)
	round_activity.emit(playing, lanes)
	var leaving_pause: bool = $PauseMenu.visible
	if leaving_pause:
		visuals.save()
		# Keep the frozen menu in place while the transport restarts.
		if state == "loading":
			$PauseMenu.process_mode = Node.PROCESS_MODE_DISABLED
			$Scroll.save()
			return
		$PauseMenu.dismiss()
		$PauseMenu.process_mode = Node.PROCESS_MODE_INHERIT
	var animate := _motion and _activity.accepts_input
	$Overlay.visible = state in ["results", "error"]
	if not $Overlay.visible:
		RoundTransition.change(self, previous, state, animate,
			running.get("countdown_ms", 0.0) if leaving_pause else 0.0)
	_entry.change(state, animate)
	if state == "select" and _pending_round.is_empty() and not $Dan.returning:
		$Select.show()
	if state != "results" and _rotation.visible:
		_rotation.dismiss()
	$Field.visible = on_field
	if state in ["select", "error"]:
		$Field.EndFall()
	if state in ["paused", "select", "results", "error"]:
		$Scroll.save()
	if state in ["select", "error"]:
		$Scroll.leave_round()
		_art_chart = -1
		$Storyboard.ClearBoard()
		$Shade.reset()
	elif state != "playing":
		$Storyboard.set_process(false)
	if on_field:
		$Round.FailureMotion = animate
		var layout := tuning.hud.layout(running.keys, $Field.HudSkinId())
		$Field.SetHudMetadata(running)
		$Field.SetHudLayout(tuning.hud.display(layout), running.title, running.version)
		$Field.Countdown.Motion = _motion
		$Field.Activate($Round, not playing)
		$RoundControls.running(playing and not $Round.Cinema(), _motion, _watching, running.get("dan", {}))
		if _watching:
			$ReplayControls.present($Round, running, $Field.ReplayDeckBounds(), animate)
		if running.automatic:
			card.set_track("%s    /    %s    /    %s    /    %s",
				[&"mods.CN" if running.cinema else &"mods.AD", running.title, running.layout, running.version])
		elif not _watching:
			card.set_track("%s    /    %s    /    %s" % [running.title, running.layout, running.version])
		var dim := 0.0 if $Round.Cinema() else visuals.dim / 100.0
		var active: bool = $Storyboard.Activate($Round, dim, $Field)
		# Do not show the menu wallpaper between a video's frames or under a
		# transparent storyboard while the full-size beatmap image is loading.
		var hide_art: bool = active and not $Storyboard.InsetBga and ($Storyboard.ReplacesArt() or not _chart_art)
		$Shade.present(dim, active, hide_art)
		if playing and not _activity.accepts_input:
			_apply_round_focus()
	elif state == "paused":
		var position_info: Dictionary = $Round.Position()
		_watching = position_info.watch
		if not message and position_info.get("dan", {}).get("invalid", false):
			message = "dan.invalid"
		$PauseMenu.present(position_info, _chart_art,
			tuning.value("resume_ms"), message, _motion)
		$Offsets.paused(position_info, _motion)
	elif state == "select":
		$Online.abandon()
		$Online.end_stream()
		$Offsets.round_chart({})
		_watching = false
		$Field.ClearSkin()
		tuning.hud.release_pictures()
		_chart_art = null
		if not _pending_round.is_empty():
			var next := _pending_round
			_pending_round = {}
			if next.has("dan_ticket"):
				_state = "dan"
			_begin.call_deferred(next.index, next)
			return
		_rotation.clear()
		if $Dan.returning:
			_state = "dan"
			$Dan.resume()
		else:
			$Select.resume()
	elif $Overlay.visible:
		var result: Dictionary = $Round.Results() if state == "results" else {}
		$Online.finish(result)
		$Online.end_stream()
		if state == "results" and not result.from_replay and not result.practice:
			_rotation.offer($Catalog)
		var collapse: bool = animate and $Field.HasFall()
		if not collapse:
			$Field.EndFall()
			$Round.SkipOutro()
		$Overlay.present(result, message, _chart_art, animate, $Field if collapse else null)
		RoundTransition.to_results(self, animate, card.failed, collapse)

func _pause(press: InputEvent) -> void:
	if _state not in ["playing", "replay_paused"] or not _activity.accepts_input:
		return
	if press is InputEventKey and press.keycode == KEY_ESCAPE and $Round.ExitOnPause():
		_quick_exit()
	elif $Round.PausesLeft() > 0:
		$Round.PauseRound()
	elif press:
		$QuickActions.hold_exit(press)

func _continue() -> void:
	if _state == "paused":
		if not _watching:
			$Offsets.before_restart()
		$Round.Restart(true, 0 if _watching else tuning.value("resume_ms"))

func _advance_dan(retry: bool) -> bool:
	var next: Dictionary = $Dan.next_stage($Round, retry)
	if next.is_empty():
		return false
	_pending_round = next
	$Round.Leave()
	return true

func _retry() -> void:
	if _state in ["playing", "replay_paused", "paused", "results"]:
		if $Sheet.visible:
			$Sheet.close()
		if _state != "playing" and not _watching:
			$Offsets.before_restart()
		$Online.abandon()
		if not _advance_dan(true):
			$Round.Restart(false, 0)

func _quick_exit() -> void:
	if $Sheet.visible:
		$Sheet.close()
	$Round.Leave()

func _notification(what: int) -> void:
	if not is_node_ready() or not _activity.update(what):
		return
	$Field.set_process_input(_activity.accepts_input)
	$RoundControls.set_process_input(_activity.accepts_input)
	$RoundCursor.set_active(_state == "playing" and _activity.accepts_input)
	if not _activity.accepts_input:
		if _state == "results":
			$Round.SkipOutro()
		$RoundControls.cancel()
		$QuickActions.cancel()
		$ReplayControls.release_boost()
	if _state in ["playing", "loading", "skipping", "seeking"]:
		_apply_round_focus()

func _apply_round_focus() -> void:
	if _activity.should_pause(tuning.pause_on_focus_loss):
		$Round.LostFocus()
	elif _state == "playing":
		$Field.ResetContacts()
		$Round.SetInputActive(_activity.accepts_input)

func _input(event: InputEvent) -> void:
	if $Online.active() or not _activity.accepts_input:
		return
	if _state == "results" and card.editing_layout():
		if card.editor_input(event):
			get_viewport().set_input_as_handled()
		return
	if not (event is InputEventKey or event is InputEventMouseButton or (_watching and event is InputEventScreenTouch)):
		return
	if $OffsetPanel.visible or $PauseMenu.skin_picker.visible or $PauseMenu.editing_hud:
		return
	if _watching and _state in ["playing", "seeking", "replay_paused"] and not $Sheet.visible:
		if $ReplayControls.handle(event, shortcuts):
			get_viewport().set_input_as_handled()
			return
	if event is InputEventScreenTouch or not event.is_pressed() or _state not in ["playing", "replay_paused", "paused", "results", "error"]:
		return
	if event is InputEventKey:
		if _round_key(event):
			get_viewport().set_input_as_handled()
		return
	if event.canceled:
		return
	if event.button_index == MOUSE_BUTTON_LEFT and _state in ["paused", "results", "error"]:
		return
	if not $Sheet.visible and _state != "error" and _quick_action(event):
		get_viewport().set_input_as_handled()
		return
	var bound := shortcuts.action(event, Profile.ROUND)
	if bound and not $Sheet.visible and _round_action(bound, event):
		get_viewport().set_input_as_handled()
		return
	if event.button_index == MOUSE_BUTTON_XBUTTON1 or shortcuts.action(event, ["nav_back"]):
		if $Sheet.visible:
			$Sheet.close()
		else:
			_round_action("back", event)
	elif event.button_index == MOUSE_BUTTON_MIDDLE and shortcuts.values.pause == [KEY_ESCAPE] and _state in ["playing", "paused"] and not $Sheet.visible:
		_round_action("pause", event)
	else:
		return
	get_viewport().set_input_as_handled()

func _quick_action(event: InputEvent) -> bool:
	return $QuickActions.handle(event, shortcuts.values.retry[0], _state == "results" and not card.failed, shortcuts)

func _round_key(event: InputEventKey) -> bool:
	if $Sheet.visible and (_state != "results" or $Studio.trial_active()):
		return false
	if get_viewport().gui_get_focus_owner() is LineEdit:
		return false
	if _state != "error" and _quick_action(event):
		return true
	# A focused report action (including its close button) handles its own confirmation.
	if $QuickActions.visible and _state in ["paused", "results"] and not event.echo:
		$QuickActions.cancel()
	if $Sheet.visible:
		return false
	if event.keycode == KEY_ESCAPE or shortcuts.action(event, ["nav_back"]):
		return not event.echo and _round_action("back", event)
	if _state == "results":
		if $Overlay.report.visible:
			return false
		if $Overlay.skip_failure(event):
			return true
		return _rotation.handle(event) or card.navigate(event)
	if _state not in ["playing", "replay_paused", "paused"]:
		return false
	if _watching and event.keycode == KEY_SPACE:
		return not event.echo and _round_action("pause", event)
	var action := shortcuts.action(event, Profile.ROUND)
	if action:
		return not event.echo and _round_action(action, event)
	return _state == "paused" and $PauseMenu.navigate(event)

func _device_command(action: String) -> void:
	if $Overlay.report.visible or (_state == "results" and card.editing_layout()):
		return
	if not _activity.accepts_input or $OffsetPanel.visible or $PauseMenu.skin_picker.visible or $PauseMenu.editing_hud or $Sheet.visible:
		return
	if get_viewport().gui_get_focus_owner() is LineEdit:
		return
	if action == "retry":
		_retry()
	else:
		_round_action(action)

func _round_action(action: String, press: InputEvent = null) -> bool:
	if _watching and action == "pause" and _state in ["playing", "replay_paused", "seeking"]:
		$ReplayControls.toggle()
		return true
	if _state in ["playing", "replay_paused", "paused"] and $Scroll.shortcut(action):
		if _state == "paused":
			$PauseMenu.show_speed()
		return true
	if action == "offset" and not _watching and _state in ["playing", "paused"]:
		if _state == "playing":
			$Offsets.request_pause()
		else:
			$Offsets.open_paused()
	elif action == "back" or (action == "pause" and _state in ["playing", "replay_paused", "paused"]):
		if _state in ["playing", "replay_paused"]:
			_pause(press)
		elif _state == "paused":
			if not $PauseMenu.close_adjustments():
				_continue()
		elif $Overlay.report.visible:
			$Overlay.report.back()
		elif _state == "results" and card.back_to_summary():
			return true
		elif _state in ["results", "error"]:
			$Round.Leave()
	else:
		return false
	return true
