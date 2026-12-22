extends Control

signal closed
const Profile := preload("res://app/shortcuts.gd")
var shortcuts := Profile.new()
var _audio: Node
var _output: Dictionary
var _state := "select"
var _focused := true
@onready var card := $Overlay/Card
var _menu_background: Texture2D = preload("res://assets/home/seaside.png")

func apply_menu_skin(art: Dictionary) -> void:
	_menu_background = art.get("background", preload("res://assets/home/seaside.png"))
	$Select.apply_menu_skin(art)
	if _state == "select":
		$Art.texture = _menu_background

func bind_skins(library: Node) -> void:
	$Round.BindSkins(library, $Field)

func open(audio: Node, output: Dictionary, preferences := {}, source := "") -> void:
	_audio = audio
	_output = output
	if preferences:
		_bind_keys(preferences.get("shortcuts", shortcuts))
		$Select.configure(preferences)
		$Select.level_changed.connect(preferences.set_level)
		$Select.motion_changed.connect(preferences.set_motion)
		$Select.fullscreen_requested.connect(preferences.fullscreen)
	$Preview.Bind(audio, $Catalog, $Mods/Model, output.mode, output.id, output.hz, output.frames)
	$Select.bind($Catalog, $Preview, source)

func _bind_keys(profile: Profile) -> void:
	shortcuts = profile
	$Field.BindKeys(profile.lanes(4), profile.lanes(7))
	$Select.bind_keys(profile)
	$Mods.shortcuts = profile
	$Field/Retry.text = tr("play.shortcuts") % [profile.label("slower"), profile.label("faster"), profile.label("retry")]
	card.get_node("Again").text = tr("play.retry") % profile.label("retry")
	for widget in [$Select.speed, $Field/Speed, $Overlay/Card/Speed]:
		widget.bind_keys(profile)

func _ready() -> void:
	_bind_keys(shortcuts)
	$Scroll.bind($Field, [$Select.speed, $Field/Speed, $Overlay/Card/Speed])
	$Mods.applied.connect($Select.show_mods)
	$Select.show_mods($Mods.summary())
	$Select.mod_requested.connect(_open_mods)
	$Select.rate_requested.connect($Mods.set_playback_rate)
	$Select.chosen.connect(_begin)
	$Select.back.connect(_home)
	$Round.StateChanged.connect(_show_state)
	$Field/Pause.pressed.connect(func() -> void:
		if $Round.PausesLeft() == 0:
			$Round.Leave()
		else:
			$Round.PauseRound()
	)
	card.get_node("Continue").pressed.connect(_continue)
	card.get_node("Again").pressed.connect(_retry)
	card.get_node("Return").pressed.connect($Round.Leave)

func _open_mods() -> void:
	var song: String = $Select.suspend_for_mods()
	$Mods.open(song, $Select.current_cover())

func _leave_selection() -> bool:
	if _state != "select":
		return false
	_state = "leaving"
	$Select.suspend()
	$Scroll.save()
	if $Preview.StopPreview():
		var error: String = await $Preview.Stopped
		if error:
			_show_state("error", error)
			return false
	return true

func _home() -> void:
	if await _leave_selection():
		closed.emit()

func _begin(index: int, details: Dictionary) -> void:
	if not await _leave_selection():
		return
	$Field/Heading.text = details.title
	$Field/Version.text = "%dK    /    %s" % [details.keys, details.version]
	card.get_node("Track").text = "%s    /    %s" % [details.title, $Field/Version.text]
	$Art.texture = $Select.current_cover()
	$Round.StartChart(_audio, $Catalog, index, _output.mode, _output.id, _output.hz, _output.frames)

func _show_state(state: String, message: String) -> void:
	_state = state
	$Overlay.apply_skin($Field, state)
	$Select.visible = state == "select"
	$Overlay.visible = state in ["paused", "loading", "results", "error"]
	$Field.visible = state == "playing"
	$Overlay/Card/Speed.visible = state == "paused"
	if state in ["paused", "select", "results", "error"]:
		$Scroll.save()
	if state == "playing":
		$Field.Activate($Round)
		var left: int = $Round.PausesLeft()
		$Field/Pause.text = tr("play.pause") % shortcuts.label("pause") if left > 10 else (tr("mods.pauses_left") % left if left else "mods.quit")
		if not _focused:
			$Round.LostFocus()
	elif state == "select":
		$Field.ClearSkin()
		$Art.texture = _menu_background
		$Select.resume()
	else:
		card.get_node("Return").visible = state != "loading"
		card.get_node("Again").visible = state == "paused"
		card.get_node("Continue").visible = state in ["paused", "results"]
		card.get_node("Continue").text = "play.resume" if state == "paused" else tr("play.again") % shortcuts.label("retry")
		card.get_node("Score").text = ""
		card.get_node("Details").text = message
		card.get_node("ModSummary").text = ""
		card.get_node("ModSummary").tooltip_text = ""
		card.get_node("HeadingArt").show()
		card.get_node("Heading").text = {"loading": "play.loading", "error": "play.error",
			"paused": "play.paused", "results": "play.results"}[state]
		if state == "paused":
			card.get_node("Details").text = "play.resume_hint"
		if state == "results":
			var r: Dictionary = $Round.Results()
			card.get_node("Score").text = "%07d" % r.score
			card.get_node("Details").text = tr("play.summary") % [
				r.accuracy, r.combo, r.perfect, r.great, r.good, r.miss]
			if r.failure != "None":
				$Overlay.show_failure($Field)
				card.get_node("HeadingArt").hide()
				card.get_node("Heading").show()
				card.get_node("Heading").text = tr("mods.fail." + r.failure)
			if r.mods:
				card.get_node("ModSummary").text = "%s    /    ×%s" % [r.mods, str(snappedf(r.multiplier, 0.0001))]
				card.get_node("ModSummary").tooltip_text = r.fingerprint

func _continue() -> void:
	if _state == "paused":
		$Round.Restart(true)
	elif _state == "results":
		_retry()

func _retry() -> void:
	if _state in ["playing", "paused", "results"]:
		$Round.Restart(false)

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT:
		_focused = false
		if _state == "playing":
			$Round.LostFocus()
	elif what == NOTIFICATION_APPLICATION_FOCUS_IN:
		_focused = true

func _unhandled_key_input(event: InputEvent) -> void:
	if $Mods.visible or not event.is_pressed() or event.is_echo():
		return
	if get_viewport().gui_get_focus_owner() is LineEdit:
		return
	var action := shortcuts.action(event, Profile.ROUND)
	if _state in ["select", "playing", "paused"] and action in ["slower", "faster"]:
		$Scroll.nudge(-1 if action == "slower" else 1, event.shift_pressed)
		get_viewport().set_input_as_handled()
		return
	if _state == "select":
		return
	if event.keycode == KEY_ESCAPE or (action == "pause" and _state in ["playing", "paused"]):
		if _state == "playing":
			$Round.PauseRound()
		elif _state == "paused":
			_continue()
		elif _state in ["results", "error"]:
			$Round.Leave()
	elif event.keycode in [KEY_ENTER, KEY_KP_ENTER]:
		_continue()
	elif action == "retry":
		_retry()
	else:
		return
	get_viewport().set_input_as_handled()
