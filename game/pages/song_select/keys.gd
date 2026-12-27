extends BaseButton
## Chart preview and zoom control for the empty score area.
signal toggle_requested
signal seek_requested(fraction: float)
signal region_selected(first: float, last: float)
const UI := preload("res://pages/song_select/palette.gd")

var _enabled := true
var has_audio := false:
	set(value):
		has_audio = value
		if is_node_ready():
			_sync_mode()

var _field := UI.panel(Color("08090bf0"), 10)
var _seconds := 0.0
@onready var _lane_top: float = $Lanes.offset_top

func _ready() -> void:
	mouse_entered.connect(queue_redraw)
	mouse_exited.connect(queue_redraw)
	$Listen.pressed.connect(toggle_requested.emit)
	$Density.seek_requested.connect(seek_requested.emit)
	$Density.region_selected.connect(region_selected.emit)
	$Density.readout_changed.connect(func(value: String) -> void: $Heading/Readout.text = value)
	$Density.scrubbed.connect(func(seconds: float) -> void:
		$Lanes.tick(seconds if seconds >= 0 else _seconds)
	)
	_sync_mode()

func _sync_mode() -> void:
	disabled = not (_enabled and has_audio)
	if disabled:
		button_pressed = false
	mouse_filter = MOUSE_FILTER_IGNORE if disabled else MOUSE_FILTER_STOP
	mouse_default_cursor_shape = CURSOR_ARROW if disabled else CURSOR_POINTING_HAND
	$Lanes.visible = not disabled
	$Heading/Title.visible = not disabled
	$Heading/Overview.visible = not disabled
	$Heading/Unplayed.visible = disabled
	_sync_strip()
	queue_redraw()

func set_timeline(profile: Dictionary, duration: float, paused: bool) -> void:
	$Listen.set_icon("play" if paused else "pause")
	if not is_same($Density.data, profile) or $Density.duration != duration:
		$Density.configure(profile, duration)
		_sync_strip()

func _sync_strip() -> void:
	var available: bool = not disabled and $Density.duration > 0 and not $Density.data.is_empty()
	$Density.visible = available
	$Listen.visible = available
	$Heading/Readout.visible = available
	$Lanes.offset_top = $Density.offset_bottom + 3 if available else _lane_top
	if available:
		$Density.tick(_seconds)

func reset(keys: int, scratch := false) -> void:
	button_pressed = false
	_seconds = 0.0
	set_timeline({}, 0, true)
	$Lanes.reset(keys, scratch)

func enable(enabled: bool) -> void:
	if _enabled != enabled:
		_enabled = enabled
		_sync_mode()

func set_window_ms(value: float) -> void:
	$Lanes.window_ms = value

func load_pattern(lanes: Array, projection: RefCounted = null) -> void:
	$Lanes.load_pattern(lanes, projection)

func tick(seconds: float) -> void:
	_seconds = seconds
	if $Density.is_visible_in_tree():
		$Density.tick(seconds)
		if $Density.scrubbing():
			return
	$Lanes.tick(seconds)

func _draw() -> void:
	var header: float = $Heading.size.y
	var centre := header / 2
	if disabled:
		return
	draw_style_box(_field, Rect2(0, header, size.x, size.y - header))
	UI.icon(self, "piano", Vector2(21, centre), 26)
	UI.icon(self, "shrink" if button_pressed else "expand", Vector2(size.x - 18, centre),
		24, Color.WHITE if is_hovered() else Color("ffffffba"))
