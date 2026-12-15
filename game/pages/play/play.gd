extends Control

signal closed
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

func open(audio: Node, output: Dictionary) -> void:
	_audio = audio
	_output = output
	$Select.bind($Catalog)

func _ready() -> void:
	$Scroll.bind($Field, [$Select/Speed, $Field/Speed, $Overlay/Card/Speed])
	$Mods.applied.connect($Select.show_mods)
	$Select.show_mods($Mods.summary())
	$Select.mod_requested.connect(_open_mods)
	$Select.chosen.connect(_begin)
	$Select.back.connect(closed.emit)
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
	$Mods.open(song)

func _begin(index: int, details: Dictionary) -> void:
	$Scroll.save()
	$Field/Heading.text = details.title
	$Field/Version.text = "%dK    /    %s" % [details.keys, details.version]
	card.get_node("Track").text = "%s    /    %s" % [details.title, $Field/Version.text]
	$Art.texture = $Select/Cover.texture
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
		$Field/Pause.text = "play.pause" if left > 10 else (tr("mods.pauses_left") % left if left else "mods.quit")
		if not _focused:
			$Round.LostFocus()
	elif state == "select":
		$Field.ClearSkin()
		$Art.texture = _menu_background
	else:
		card.get_node("Return").visible = state != "loading"
		card.get_node("Again").visible = state == "paused"
		card.get_node("Continue").visible = state in ["paused", "results"]
		card.get_node("Continue").text = "play.resume" if state == "paused" else "play.again"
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
	if _state in ["select", "playing", "paused"] and event.keycode in [KEY_F3, KEY_F4]:
		$Scroll.nudge(-1 if event.keycode == KEY_F3 else 1, event.shift_pressed)
		get_viewport().set_input_as_handled()
		return
	if _state == "select":
		return
	match event.keycode:
		KEY_ESCAPE:
			if _state == "playing":
				$Round.PauseRound()
			elif _state == "paused":
				_continue()
			elif _state in ["results", "error"]:
				$Round.Leave()
		KEY_R: _retry()
		KEY_ENTER, KEY_KP_ENTER: _continue()
		_: return
	get_viewport().set_input_as_handled()
