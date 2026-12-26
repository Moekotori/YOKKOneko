extends Control

signal closed
signal skins_dropped(paths: PackedStringArray)
signal round_activity(playing: bool, manual: bool, frame_mode: int, custom_fps: int)
const Profile := preload("res://app/shortcuts.gd")
const Visuals := preload("res://app/play_visuals.gd")
const Tuning := preload("res://app/play_tuning.gd")
var visuals: Visuals
var tuning: Tuning
var shortcuts := Profile.new()
var _audio: Node
var _output: Dictionary
var _state := "select"
var _editor: Control
var _focused := true
var _watching := false
var _motion := true
var _watch_after: Dictionary = {}
var _art_chart := -1
@onready var card := $Overlay/Card
@onready var _detail_size: int = $Overlay/Card/Details.get_theme_font_size("font_size")
@onready var _default_shade: Color = $Shade.color
var _menu_background: Texture2D = preload("res://assets/home/seaside.png")

func apply_menu_skin(art: Dictionary) -> void:
	_menu_background = art.get("background", preload("res://assets/home/seaside.png"))
	$Select.apply_menu_skin(art)
	if _state == "select":
		$Art.texture = _menu_background

func bind_skins(library: Node) -> void:
	$Round.BindSkins(library, $Field)
	$PauseSkins.Bind($Round, library, $Field)
	var picker: Control = $PauseMenu.skin_picker
	picker.requested.connect($PauseSkins.ListSkins)
	picker.chosen.connect($PauseSkins.SelectSkin)
	$PauseSkins.Listed.connect(picker.listed)
	$PauseSkins.Applied.connect(func(error: String) -> void:
		if error.is_empty():
			$PauseMenu.update_skin($Overlay.pause_skin($Field))
		picker.applied(error)
	)

func set_originals(path: String) -> void:
	$Catalog.SetDemoFolder(path)

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	# Leave artwork full bleed. Only interactive content avoids cutouts and system gestures.
	$Select.fit_safe_area(first, last)
	$PauseMenu.fit_safe_area(first, last)
	$Field.offset_left = first.x
	$Field.offset_top = first.y
	$Field.offset_right = -last.x
	$Field.offset_bottom = -last.y
	if is_instance_valid(_editor):
		_editor.fit_safe_area(first, last)

func open(audio: Node, output: Dictionary, preferences := {}, source := "", files := {}) -> void:
	_audio = audio
	_output = output
	if audio.has_method("Click"):
		$Select.menu_cue.connect(audio.Click)
	if preferences:
		_motion = preferences.get("motion", true)
		_bind_keys(preferences.get("shortcuts", shortcuts))
		$Select.configure(preferences)
		$Select.level_changed.connect(preferences.set_level)
		$Select.motion_changed.connect(preferences.set_motion)
		$Select.fullscreen_requested.connect(preferences.fullscreen)
	$Preview.Bind(audio, $Catalog, $Mods/Model, output.mode, output.id, output.hz, output.frames)
	$OffsetPanel.configure_audio(audio, output, shortcuts, $Preview)
	_sync_stars()
	$Select.bind($Catalog, $Preview, source, files)

func _sync_stars() -> void:
	if $Catalog.SetStarOptions($Studio.settings.value("stars"), $Mods/Model):
		$Select.ratings_changed()

func _open_profile(motion: bool) -> void:
	$Profile.open(motion, $Studio.settings.value("stars"))

func manage_library() -> void:
	await $Catalog.Scanned
	$Select.manage_library()

func open_online() -> void:
	await $Catalog.Listed
	$Select.community.call_deferred()

func _online(chart: Dictionary) -> void:
	$Online.open($Catalog, chart, $Mods/Model, $Judgement/Model, _motion, _state == "results")

func _bind_keys(profile: Profile) -> void:
	shortcuts = profile
	for width in Profile.WIDTHS:
		$Field.BindKeys(profile.lanes(width))
	$Field.ScratchAxis = profile.scratch_axis
	$Catalog.AutoScratch = profile.auto_scratch
	$Select.bind_keys(profile)
	$Mods.shortcuts = profile
	$Field/Retry.text = tr("play.shortcuts") % [profile.label("slower"), profile.label("faster"), profile.label("retry")]
	for widget in [$Select.speed, $Field/Speed, $PauseMenu]:
		widget.bind_keys(profile)

func _ready() -> void:
	$Controllers.Command.connect(_device_command)
	$Controllers.Interrupted.connect($Round.InputInterrupted)
	$Select.skins_dropped.connect(skins_dropped.emit)
	$Downloads.bind($Downloader)
	$Select.downloads_requested.connect($Downloads.open)
	$Downloads.closed.connect($Select.downloads_closed)
	if not visuals:
		visuals = Visuals.new(true)
	$Select.popups.bind_visuals(visuals)
	$Select.popups.hidden.connect(visuals.save)
	$Studio.bind($Sheet, visuals, tuning)
	$Offsets.bind($Studio.settings, $Select, $OffsetPanel, $PauseMenu, $Round)
	$Studio.stars_changed.connect(_sync_stars)
	$Mods.applied.connect(_sync_stars.unbind(1))
	$Select.studio_requested.connect($Studio.open)
	$Select.profile_requested.connect(_open_profile)
	$Select.online_requested.connect(_online)
	$Online.launch.connect(_begin)
	$Online.closed.connect(func() -> void:
		if _state == "select":
			$Select.process_mode = Node.PROCESS_MODE_INHERIT
	)
	$Online.profile.connect(func() -> void:
		$Select.suspend_for_mods()
		_open_profile(_motion)
	)
	$Overlay/Card/Community.pressed.connect(func() -> void: _online($Round.Results()))
	$Profile.closed.connect(func() -> void: $Select.process_mode = Node.PROCESS_MODE_INHERIT)
	$Select.motion_changed.connect(func(value: bool) -> void: _motion = value)
	$Sheet.dismissed.connect(func() -> void:
		if _state == "select":
			$Select.process_mode = Node.PROCESS_MODE_INHERIT
	)
	$Studio.launch.connect(_begin)
	$Studio.edit.connect(_edit)
	$Studio.rate.connect(func(speed: float) -> void: $Round.WatchSpeed(speed, $Studio.settings.value("resume_ms")))
	$Studio.watch.connect(func(index: int, id: String) -> void:
		_watch_after = {"index": index, "replay_path": "@local:" + id}
		$Round.Leave()
	)
	$Overlay/Card/Analysis.pressed.connect(func() -> void: $Studio.report($Round.Results(), _motion))
	$PauseMenu.replay_speed_requested.connect(func() -> void: $Studio.paused($Round.Position(), _motion))
	$PauseMenu.resume_requested.connect(_continue)
	$PauseMenu.retry_requested.connect(_retry)
	$PauseMenu.leave_requested.connect($Round.Leave)
	$PauseMenu.preparation_changed.connect(func(ms: int) -> void:
		if $Studio.settings.write({"resume_ms": ms}, "") != OK:
			$PauseMenu.save_failed($Studio.settings.value("resume_ms"))
	)
	_bind_keys(shortcuts)
	$Scroll.bind($Field.ScrollSettings(), [$Select.speed, $Field/Speed, $PauseMenu.speed])
	$Select.mod_requested.connect(_open_mods)
	preload("res://app/play_options.gd").bind($Select, $Mods, $Judgement)
	$Select.chosen.connect(_begin)
	$Select.back.connect(_home)
	$Round.StateChanged.connect(_show_state)
	$Round.ReplayReady.connect(_replay_ready)
	$Catalog.CoverLoaded.connect(_chart_cover)
	$Field/Pause.pressed.connect(func() -> void:
		if $Round.PausesLeft() == 0:
			$Round.Leave()
		else:
			$Round.PauseRound()
	)
	card.get_node("Continue").pressed.connect(_continue)
	card.get_node("Return").pressed.connect($Round.Leave)

func _exit_tree() -> void:
	if visuals:
		visuals.save()

func _open_mods() -> void:
	var song: String = $Select.suspend_for_mods()
	$Mods.open(song, $Select.current_cover())

func _leave_selection() -> bool:
	if _state != "select":
		return false
	_state = "leaving"
	$Select.suspend()
	visuals.save()
	$Scroll.save()
	if $Preview.StopPreview():
		var error: String = await $Preview.Stopped
		if error:
			_show_state("error", error)
			return false
	return true

func _edit(index: int) -> void:
	if not await _leave_selection():
		return
	_state = "edit"
	$Select.hide()
	var editor := preload("res://pages/editor/editor.tscn").instantiate()
	_editor = editor
	add_child(editor)
	editor.fit_safe_area(Vector2($Field.offset_left, $Field.offset_top), -Vector2($Field.offset_right, $Field.offset_bottom))
	editor.bind(_audio, _output)
	editor.closed.connect(func(exported: String) -> void:
		editor.queue_free()
		_editor = null
		_state = "select"
		$Select.show()
		$Select.resume(exported)
	)
	editor.chart($Catalog, index)

func _home() -> void:
	if await _leave_selection():
		closed.emit()

func _begin(index: int, details: Dictionary) -> void:
	if not await _leave_selection():
		return
	$Controllers.PrepareMidi(Profile.Devices.bound(shortcuts.devices.midi))
	_watching = details.has("replay_path")
	if details.get("match", false):
		$Round.Schedule($Online.model.StartDelay())
	else:
		$Online.solo()
		$Round.Schedule(0)
	if _watching:
		card.get_node("Track").text = tr("select.replay")
		$Art.texture = _menu_background
	else:
		$Field/Heading.text = details.title
		$Field/Version.text = "%s    /    %s" % [details.get("layout", "%dK" % details.keys), details.version]
		card.get_node("Track").text = "%s    /    %s" % [details.title, $Field/Version.text]
		$Art.texture = $Select.current_cover()
		_request_art(index, details.title)
	$Round.ShowStoryboard = visuals.storyboard
	$Offsets.round_chart(details)
	$Studio.settings.apply($Field, $Round, details)
	var auto_scratch: bool = shortcuts.auto_scratch and not details.get("match", false)
	$Round.StartChart(_audio, $Catalog, index, _output.mode, _output.id, _output.hz, _output.frames,
			details.get("replay_path", ""), auto_scratch, _output.get("play_exclusive", false))

func _replay_ready(index: int, title: String, version: String, _keys: int, player: String, profile: String) -> void:
	var label := tr("play.replay") % profile
	$Field/Heading.text = title
	$Field/Version.text = "%s    /    %s    /    %s" % [label, $Round.LayoutName(), version]
	card.get_node("Track").text = "%s    /    %s    /    %s" % [label, title, version]
	if player:
		card.get_node("Track").text += "    /    " + player
	_request_art(index, title)

func _request_art(index: int, title: String) -> void:
	# Enter can beat the selection's asynchronous full-size cover request.
	_art_chart = index
	_chart_cover(index, true, $Select.chart_cover(index, title))

func _chart_cover(index: int, full: bool, texture: Texture2D) -> void:
	if full and texture and index == _art_chart:
		$Art.texture = texture
		if _state == "paused":
			$PauseMenu.set_cover(texture)
		if _state == "playing" and not $Storyboard.ReplacesArt():
			$Art.self_modulate = Color.WHITE

func _show_state(state: String, message: String) -> void:
	_state = state
	var running: Dictionary = $Round.Position() if state == "playing" and not _watching else {}
	var lanes := int(running.keys) if not running.is_empty() and $Round.ManualInput() else 0
	var commands := Profile.ROUND if state in ["playing", "paused"] else (["retry"] if state == "results" else [])
	$Controllers.Route($Field, shortcuts.device_row("hid", lanes, commands),
			shortcuts.device_row("midi", lanes, commands), PackedStringArray(commands))
	if state in ["select", "error"]:
		$Controllers.PrepareMidi(PackedStringArray())
	if state == "loading" and not _focused:
		$Round.LostFocus()
	var playing := state == "playing"
	round_activity.emit(playing, playing and $Round.ManualInput(),
		$Studio.settings.value("frame_mode"), $Studio.settings.value("custom_fps"))
	if $PauseMenu.visible:
		# Keep the frozen menu in place while the transport restarts.
		if state == "loading":
			$PauseMenu.process_mode = Node.PROCESS_MODE_DISABLED
			$Scroll.save()
			return
		$PauseMenu.dismiss()
		$PauseMenu.process_mode = Node.PROCESS_MODE_INHERIT
	$Overlay.apply_skin($Field, state)
	$Select.visible = state == "select"
	$Overlay.visible = state in ["loading", "results", "error"]
	$Field.visible = state == "playing"
	$Overlay/Card/Analysis.visible = state == "results"
	$Overlay/Card/Community.visible = state == "results" and not _watching and not $Round.Results().practice
	if state in ["paused", "select", "results", "error"]:
		$Scroll.save()
	if state in ["select", "error"]:
		_art_chart = -1
		$Storyboard.ClearBoard()
		$Shade.color = _default_shade
		$Art.self_modulate = Color.WHITE
	elif state != "playing":
		$Storyboard.set_process(false)
	if state == "playing":
		$Field.Activate($Round)
		if not _watching:
			$Field/Version.text = "%s    /    %s" % [running.layout, running.version]
			card.get_node("Track").text = "%s    /    %s" % [running.title, $Field/Version.text]
		var dim := 0.0 if $Round.Cinema() else visuals.dim / 100.0
		var active: bool = $Storyboard.Activate($Round, dim, $Field)
		# Do not show the menu wallpaper between a video's frames or under a
		# transparent storyboard while the full-size beatmap image is loading.
		var hide_art: bool = active and not $Storyboard.InsetBga and ($Storyboard.ReplacesArt() or $Art.texture == _menu_background)
		$Art.self_modulate = Color.BLACK if hide_art else Color.WHITE
		$Shade.color = Color(0, 0, 0, dim)
		var left: int = $Round.PausesLeft()
		$Field/Pause.text = tr("play.pause") % shortcuts.label("pause") if left > 10 else (tr("mods.pauses_left") % left if left else "mods.quit")
		if not _focused:
			$Round.LostFocus()
	elif state == "paused":
		var position_info: Dictionary = $Round.Position()
		$PauseMenu.present(position_info, $Art.texture, $Overlay.pause_skin($Field),
			$Studio.settings.value("resume_ms"), message, _motion)
		$Offsets.paused(position_info, _motion)
	elif state == "select":
		$Offsets.round_chart({})
		_watching = false
		$Field.ClearSkin()
		$Art.texture = _menu_background
		if not _watch_after.is_empty():
			var next := _watch_after
			_watch_after = {}
			_begin.call_deferred(next.index, next)
			return
		$Select.resume()
	else:
		card.get_node("Return").visible = state != "loading"
		card.get_node("Continue").visible = state == "results"
		var again := "play.rewatch" if _watching else "play.again"
		card.get_node("Continue").text = tr(again) % shortcuts.label("retry")
		card.get_node("Score").text = ""
		card.get_node("Details").add_theme_font_size_override("font_size", _detail_size)
		card.get_node("Details").text = message
		card.get_node("ModSummary").text = ""
		card.get_node("ModSummary").tooltip_text = ""
		card.get_node("HeadingArt").show()
		card.get_node("Heading").text = {"loading": "play.loading", "error": "play.error",
			"results": "play.results"}[state]
		if state == "results":
			var r: Dictionary = $Round.Results()
			card.get_node("Score").text = "%07d" % r.score
			if r.grades.size() > 6:
				card.get_node("Details").add_theme_font_size_override("font_size", 23)
			card.get_node("Details").text = _result_text(r)
			if r.failure != "None":
				$Overlay.show_failure($Field)
				card.get_node("HeadingArt").hide()
				card.get_node("Heading").show()
				card.get_node("Heading").text = tr("mods.fail." + r.failure)
			var subtitle := "%s %.2f    ·    %s" % [r.star_system, r.stars, r.judgement]
			if r.practice:
				subtitle = tr("studio.practice") + "    ·    " + subtitle
			elif r.score_warning:
				subtitle = tr("studio.score_failed") + "    ·    " + subtitle
			elif r.warning:
				subtitle = tr("studio.trace_failed") + "    ·    " + subtitle
			if r.mods:
				subtitle += "    ·    %s    /    ×%s" % [r.mods, str(snappedf(r.multiplier, 0.0001))]
			card.get_node("ModSummary").text = subtitle
			card.get_node("ModSummary").tooltip_text = subtitle + "\n" + r.judgement_key + "\n" + r.fingerprint

func _result_text(result: Dictionary) -> String:
	var text := tr("judge.result") % [result.accuracy, result.combo]
	var lines := PackedStringArray()
	var entries := PackedStringArray()
	for row: Dictionary in result.grades:
		entries.append("%s  %d" % [row.grade, row.count])
		if entries.size() == 3 and result.grades.size() > 4:
			lines.append("      ".join(entries))
			entries.clear()
	if not entries.is_empty():
		lines.append("      ".join(entries))
	return text + ("\n\n" if lines.size() == 1 else "\n") + "\n".join(lines)

func _continue() -> void:
	if _state == "paused":
		$Offsets.before_restart()
		$Round.Restart(true, $Studio.settings.value("resume_ms"))
	elif _state == "results":
		_retry()

func _retry() -> void:
	if _state in ["playing", "paused", "results"]:
		if _state != "playing":
			$Offsets.before_restart()
		$Round.Restart(false, 0)

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT or what == NOTIFICATION_APPLICATION_PAUSED:
		_focused = false
		if _state in ["playing", "loading"]:
			$Round.LostFocus()
	elif what == NOTIFICATION_APPLICATION_FOCUS_IN or what == NOTIFICATION_APPLICATION_RESUMED:
		_focused = true

func _unhandled_key_input(event: InputEvent) -> void:
	if _state in ["edit", "leaving"] or $OffsetPanel.visible:
		return
	if $Mods.visible or $Judgement.visible or $Sheet.visible or $Online.active() or not event.is_pressed() or event.is_echo():
		return
	if $PauseMenu.skin_picker.visible:
		if event.keycode == KEY_ESCAPE:
			$PauseMenu.skin_picker.close()
		get_viewport().set_input_as_handled()
		return
	if _state == "select" and not $Select.can_process():
		return
	if get_viewport().gui_get_focus_owner() is LineEdit:
		return
	var action := shortcuts.action(event, Profile.ROUND)
	if _round_action(action, event.shift_pressed, event.keycode):
		get_viewport().set_input_as_handled()

func _device_command(action: String) -> void:
	if not _focused or $OffsetPanel.visible or $PauseMenu.skin_picker.visible or $Sheet.visible or $Online.active():
		return
	if not get_viewport().gui_get_focus_owner() is LineEdit:
		_round_action(action, false, KEY_NONE)

func _round_action(action: String, fine: bool, code: Key) -> bool:
	if _state in ["select", "playing", "paused"] and $Scroll.shortcut(action, fine):
		if _state == "select":
			$Select.flash_speed()
		return true
	if _state == "select":
		return false
	if action == "offset" and _state in ["playing", "paused"]:
		if _state == "playing":
			$Offsets.request_pause()
		else:
			$Offsets.open_paused()
	elif code == KEY_ESCAPE or (action == "pause" and _state in ["playing", "paused"]):
		if _state == "playing":
			$Round.PauseRound()
		elif _state == "paused":
			_continue()
		elif _state in ["results", "error"]:
			$Round.Leave()
	elif code in [KEY_ENTER, KEY_KP_ENTER]:
		_continue()
	elif action == "retry":
		_retry()
	else:
		return false
	return true
