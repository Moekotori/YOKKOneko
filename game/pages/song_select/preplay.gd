extends ColorRect
## A second confirmation opens the existing speed controls before launch.
signal finished(start: bool)
signal action_requested(action: String)
signal speed_requested(step: int)

const Profile := preload("res://app/shortcuts.gd")
@export var speed_panel: Control
var _index := -1
var _countdown: Tween
var _dock: Vector2

func _ready() -> void:
	%Prompt.pressed.connect(_edit)
	%Cancel.pressed.connect(cancel)
	%Play.pressed.connect(_finish.bind(true))
	%Back.pressed.connect(cancel)
	%Mods.pressed.connect(action_requested.emit.bind("mods"))
	%Rules.pressed.connect(action_requested.emit.bind("judgement"))
	%Skins.pressed.connect(action_requested.emit.bind("skins"))
	%Settings.pressed.connect(action_requested.emit.bind("options"))
	$Delay.timeout.connect(_finish.bind(true))

func offer(chart: Dictionary, motion: bool) -> void:
	_index = chart.index
	%Song.text = chart.title
	%Level.text = "%s   /   %s" % [chart.get("layout", "%dK" % chart.keys), chart.version]
	%Options.hide()
	%Invite.show()
	show()
	$Delay.start()
	%Time.visible = motion
	%Time.value = 1.0
	if motion:
		_countdown = create_tween()
		_countdown.tween_property(%Time, "value", 0.0, $Delay.wait_time)

func select_chart(chart: Dictionary) -> void:
	if visible and _index != chart.get("index", -1):
		cancel()

func _stop_timer() -> void:
	$Delay.stop()
	if _countdown:
		_countdown.kill()
		_countdown = null

func _edit() -> void:
	if not visible or %Options.visible:
		return
	_stop_timer()
	%Invite.hide()
	%Options.show()
	# Borrow the picker panel so the units, BPM and rules stay in sync.
	_dock = Vector2(speed_panel.offset_left, speed_panel.offset_top)
	speed_panel.set_anchors_and_offsets_preset(PRESET_CENTER, PRESET_MODE_KEEP_SIZE)
	speed_panel.show()

func cancel() -> void:
	_finish(false)

func _finish(start: bool) -> void:
	if not visible:
		return
	_stop_timer()
	if %Options.visible:
		var focus := get_viewport().gui_get_focus_owner()
		if focus and speed_panel.is_ancestor_of(focus):
			focus.release_focus()
		speed_panel.hide()
		speed_panel.set_anchors_and_offsets_preset(PRESET_BOTTOM_LEFT, PRESET_MODE_KEEP_SIZE)
		speed_panel.position = Vector2(0, size.y) + _dock
	hide()
	finished.emit(start)

func handle(event: InputEvent, shortcuts: Profile) -> void:
	if not event.is_pressed():
		return
	if event is InputEventMouseButton:
		if event.button_index == MOUSE_BUTTON_XBUTTON1:
			get_viewport().set_input_as_handled()
			cancel()
		return
	if not event is InputEventKey:
		return
	var action := shortcuts.selection_action(event)
	if event.keycode == KEY_ESCAPE or action == "nav_back":
		get_viewport().set_input_as_handled()
		if not event.echo:
			cancel()
	elif get_viewport().gui_get_focus_owner() is LineEdit:
		return
	elif event.keycode in [KEY_ENTER, KEY_KP_ENTER]:
		get_viewport().set_input_as_handled()
		if not event.echo:
			if %Invite.visible:
				_edit()
			else:
				_finish(true)
	elif %Options.visible and not event.echo:
		if Profile.settings_shortcut(event):
			action = "options"
		elif event.is_command_or_control_pressed() and event.keycode in [KEY_UP, KEY_DOWN]:
			action = "rate_up" if event.keycode == KEY_UP else "rate_down"
		if action in ["mods", "judgement", "options", "offset", "rate_up", "rate_down"]:
			get_viewport().set_input_as_handled()
			action_requested.emit(action)
		elif event.shift_pressed and event.keycode in [KEY_F3, KEY_F4]:
			get_viewport().set_input_as_handled()
			speed_requested.emit(-1 if event.keycode == KEY_F3 else 1)

func _gui_input(event: InputEvent) -> void:
	if %Invite.visible and event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		_edit()

func _notification(what: int) -> void:
	if what in [NOTIFICATION_DISABLED, NOTIFICATION_APPLICATION_FOCUS_OUT,
			NOTIFICATION_WM_WINDOW_FOCUS_OUT, NOTIFICATION_APPLICATION_PAUSED] and is_node_ready() and visible and %Invite.visible:
		cancel()
