extends Control
## Playback controls for recordings and autoplay. The transport owns position and rate.
signal menu_requested
signal leave_requested
signal practice_requested
const Profile := preload("res://app/shortcuts.gd")
const UI := preload("res://pages/song_select/palette.gd")
var _round: Node
var _active := false
var _expanded := false
var _hidden := false
var _dragging := false
var _boosting := false
var _hide_mini := false
var _caption := "studio.speed"
var _last_time := INF
const Reveal := preload("res://components/motion/reveal.gd")
@onready var _panel_in := Reveal.new(%Panel, _reveal_panel)
@onready var _mini_in := Reveal.new(%Mini)

func _ready() -> void:
	%Mini.pressed.connect(_expand.bind(true))
	%Fold.pressed.connect(_expand.bind(false))
	%Menu.pressed.connect(menu_requested.emit)
	%Trace.toggled.connect(func(enabled: bool) -> void: _round.ShowPresses = enabled)
	%Offsets.toggled.connect(func(enabled: bool) -> void: _round.ShowReplayOffsets = enabled)
	%Practice.pressed.connect(practice_requested.emit)
	%Toggle.pressed.connect(toggle)
	%Previous.pressed.connect(_send.bind("step", -1.0))
	%Next.pressed.connect(_send.bind("step", 1.0))
	%BackTen.pressed.connect(_send.bind("offset", -10.0))
	%BackOne.pressed.connect(_send.bind("offset", -1.0))
	%AheadOne.pressed.connect(_send.bind("offset", 1.0))
	%AheadTen.pressed.connect(_send.bind("offset", 10.0))
	%Slower.pressed.connect(_nudge.bind(-1))
	%Faster.pressed.connect(_nudge.bind(1))
	%Rate.pressed.connect(_send.bind("speed", 1.0))
	%ResetRate.pressed.connect(_send.bind("speed", 1.0))
	%Rates.selected.connect(func(speed: float) -> void: _send("speed", speed))
	%Speed.value_changed.connect(func(value: float) -> void: _send("speed", value))
	%Seek.drag_started.connect(_start_scrub)
	%Seek.drag_ended.connect(_seek)
	%Seek.value_changed.connect(func(ms: float) -> void:
		if _dragging:
			_display(ms)
	)
	$Pulse.timeout.connect(_refresh_position)
	hide()

func begin(review := false) -> void:
	_expanded = review
	_hidden = false

func present(bridge: Node, position: Dictionary, deck := Rect2(), motion := true) -> void:
	preload("res://components/motion/preference.gd").apply(self, motion)
	_round = bridge
	_hide_mini = position.cinema or position.get("momo", false)
	_caption = "mods.CN" if position.cinema else ("mods.AD" if position.automatic else "studio.speed")
	%Study.visible = not position.automatic
	%Ribbon.mode = "CINEMA" if position.cinema else ("AUTO" if position.automatic else "REPLAY")
	%Trace.sync(bridge.ShowPresses)
	%Timing.visible = not position.automatic and position.get("has_offsets", false)
	%Offsets.sync(position.get("show_offsets", true))
	%Practice.visible = position.clip
	_active = true
	_place_mini(deck)
	%Seek.max_value = maxi(1, position.end)
	%Duration.text = UI.clock_ms(position.end)
	# Setting the lower bound on a fresh slider would emit a change to 0.1x.
	%Speed.set_block_signals(true)
	%Speed.min_value = bridge.ReplayMinSpeed
	%Speed.max_value = bridge.ReplayMaxSpeed
	%Speed.value = bridge.ReplaySpeed
	%Speed.set_block_signals(false)
	_translate()
	_last_time = INF
	if bridge.ReplayPaused:
		_expanded = true
	_sync()

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and is_node_ready() and _active:
		_cancel_scrub()
		_refresh_position()
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _active:
		_translate()
		%Mini.text = tr(_caption) + "    " + %Rate.text

func _translate() -> void:
	%Toggle.tooltip_text = tr("home.play_pause") % "Space"
	%Mini.tooltip_text = tr("replays.shortcuts")
	%Time.tooltip_text = %Mini.tooltip_text
	%Rate.tooltip_text = tr("select.reset_rate")
	%Fold.tooltip_text = tr("studio.close") + "\tCtrl+H"
	%Previous.tooltip_text = tr("replays.previous_frame") + "\t,"
	%Next.tooltip_text = tr("replays.next_frame") + "\t."

func dismiss() -> void:
	if _active and _hide_mini:
		_expanded = false
	_active = false
	_cancel_scrub()
	_boosting = false
	$Pulse.stop()
	hide()

func release_boost() -> void:
	if _boosting:
		_boosting = false
		_send("boost", 0.0)

func toggle() -> void:
	if _hide_mini:
		_expanded = not _round.ReplayPaused
		if _expanded:
			_hidden = false
	_send("toggle")

func _place_mini(deck: Rect2) -> void:
	var button: Button = %Mini
	var at := Vector2(24, size.y - button.size.y - 22)
	if deck.has_area() and deck.intersects(Rect2(at, button.size)):
		var room := size.x - deck.end.x
		if room >= button.size.x + 24:
			at = Vector2(deck.end.x + (room - button.size.x) * .5, size.y - button.size.y - 8)
	button.position = at

func _expand(value: bool) -> void:
	_expanded = value
	_cancel_scrub()
	_sync()

func _reveal_panel() -> void:
	# Bring the transport forward first without moving pointer targets.
	var progress := _panel_in.amount
	%Panel.modulate.a = progress
	%Ribbon.reveal = progress
	%Study.modulate.a = progress * progress

func _sync() -> void:
	if not _active:
		return
	var changed: bool = not visible or %Panel.visible != _expanded
	visible = not _hidden and (_expanded or not _hide_mini)
	%Mini.visible = not _expanded and not _hide_mini
	%Panel.visible = _expanded
	if visible and changed:
		if _expanded:
			_panel_in.play(0.24, 0.21)
		else:
			_mini_in.play(0.32, 0.135)
	var speed: float = _round.ReplaySpeed
	var current := "%.2f×" % _round.ReplayRate
	%Mini.text = tr(_caption) + "    " + current
	%Rate.text = current
	%Rate.modulate = Color("ffcd69") if _boosting else Color("49dff9")
	%Speed.set_value_no_signal(speed)
	%Rates.reflect(speed, not changed)
	%Slower.disabled = speed <= %Speed.min_value
	%Faster.disabled = speed >= %Speed.max_value
	%Toggle.show_paused(_round.ReplayPaused, not changed)
	_refresh_position()
	if visible and _expanded and not _round.ReplayPaused:
		$Pulse.start()
	else:
		$Pulse.stop()

func _refresh_position() -> void:
	if not _dragging:
		var ms: float = _round.ReplayPositionMs
		%Seek.set_value_no_signal(ms)
		_display(ms if ms < 0.0 else %Seek.value)

func _display(ms: float) -> void:
	if _last_time == roundi(ms):
		return
	_last_time = roundi(ms)
	%Time.text = UI.clock_ms(roundi(ms))

func _start_scrub() -> void:
	_dragging = true
	%Time.modulate = %Seek.accent
	_display(%Seek.value)

func _cancel_scrub() -> void:
	_dragging = false
	%Time.modulate = Color.WHITE
	%Seek.cancel()

func _seek(changed: bool) -> void:
	if not _dragging:
		if _active:
			_refresh_position()
		return
	_cancel_scrub()
	if changed:
		_send("seek", %Seek.value)
	else:
		_refresh_position()

func _nudge(direction: int) -> void:
	_send("speed", _round.ReplaySpeed + direction * 0.05)

func _send(action: String, value := 0.0) -> void:
	if not _active:
		return
	_round.ControlReplay(action, value)
	_sync()

func handle(event: InputEvent, keys: Profile) -> bool:
	if not _active:
		return false
	if _hide_mini and not visible and event.is_pressed() and (
			(event is InputEventScreenTouch and not event.canceled) or
			(event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT)):
		_hidden = false
		_expand(true)
		return true
	if not (event is InputEventKey or event is InputEventMouseButton):
		return false
	var key := Profile.physical(event) if event is InputEventKey else KEY_NONE
	if key == KEY_SHIFT and not event.echo:
		if event.pressed and not event.alt_pressed and not event.is_command_or_control_pressed():
			_boosting = true
			_send("boost", 1.0)
		else:
			release_boost()
		return true
	if not event.pressed:
		return false
	var bound := keys.action(event, Profile.REPLAY)
	if bound:
		match bound:
			"replay_pause":
				if not event.is_echo():
					toggle()
			"replay_menu":
				if not event.is_echo():
					_hidden = visible
					_expand(true)
			"seek_forward", "seek_back": _send("jump", 1.0 if bound == "seek_forward" else -1.0)
			"step_forward", "step_back": _send("step", 1.0 if bound == "step_forward" else -1.0)
		return true
	if keys.action(event, ["nav_back"]):
		leave_requested.emit()
		return true
	if event is InputEventMouseButton:
		if event.button_index == MOUSE_BUTTON_MIDDLE and keys.values.replay_pause == [0]:
			toggle()
		elif event.button_index == MOUSE_BUTTON_XBUTTON1:
			leave_requested.emit()
		else:
			return false
		return true
	if event.alt_pressed:
		return false
	if event.is_command_or_control_pressed():
		if key != KEY_H or event.shift_pressed:
			return false
		if not event.echo:
			_hidden = visible
			_expand(true)
		return true
	if key != KEY_ESCAPE and keys.action(event, Profile.ROUND):
		return false
	match key:
		KEY_ESCAPE:
			if not event.echo:
				leave_requested.emit()
		KEY_SPACE:
			if not event.echo:
				toggle()
		KEY_LEFT, KEY_RIGHT:
			_send("jump", 1.0 if key == KEY_RIGHT else -1.0)
		KEY_COMMA, KEY_PERIOD:
			_send("step", 1.0 if key == KEY_PERIOD else -1.0)
		KEY_UP, KEY_DOWN:
			_nudge(1 if key == KEY_UP else -1)
		_:
			return false
	return true
