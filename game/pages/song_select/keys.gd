extends BaseButton
## The heading remembers the fold state independently of temporary lane zoom.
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
var _bar := UI.panel(Color("11121df0"), 10)
var _hover := UI.panel(Color("ffffff10"), 10)
var _slide: Tween
var _reveal := 1.0
var _seconds := 0.0
@onready var _full_bottom := offset_bottom
@onready var _lane_top: float = $Lanes.offset_top
@onready var _lane_bottom: float = $Lanes.offset_bottom

func _ready() -> void:
	toggled.connect(func(_zoom: bool) -> void: _sync_mode())
	$Heading.toggled.connect(_fold)
	$Heading.mouse_entered.connect(queue_redraw)
	$Heading.mouse_exited.connect(queue_redraw)
	$Heading/Zoom.pressed.connect(func() -> void: button_pressed = true)
	mouse_entered.connect(queue_redraw)
	mouse_exited.connect(queue_redraw)
	$Listen.pressed.connect(toggle_requested.emit)
	$Density.seek_requested.connect(seek_requested.emit)
	$Density.region_selected.connect(region_selected.emit)
	$Density.readout_changed.connect(func(value: String) -> void: $Heading/Readout.text = value)
	$Density.scrubbed.connect(func(fraction: float) -> void:
		$Lanes.tick(fraction * $Density.duration if fraction >= 0 else _seconds)
	)
	_sync_mode()

func _sync_mode() -> void:
	disabled = not (_enabled and has_audio)
	if disabled and button_pressed:
		button_pressed = false
		return
	$Heading.mouse_filter = MOUSE_FILTER_IGNORE if disabled or button_pressed else MOUSE_FILTER_STOP
	$Heading/Title.visible = not disabled
	$Heading/Overview.visible = not disabled
	$Heading/Zoom.visible = not disabled and not button_pressed
	$Heading/Unplayed.visible = disabled
	_fold($Heading.button_pressed and not button_pressed, false)

func _fold(folded: bool, animate := true) -> void:
	if _slide:
		_slide.kill()
		_slide = null
	var show_body := not disabled and not folded
	mouse_filter = MOUSE_FILTER_STOP if show_body else MOUSE_FILTER_IGNORE
	$Density.mouse_filter = mouse_filter
	$Listen.mouse_filter = mouse_filter
	var target := 0.0 if folded or disabled else 1.0
	if not animate or is_equal_approx(_reveal, target):
		_set_reveal(target)
		_show_body(show_body)
		return
	if folded:
		$Density.cancel_scrub()
	else:
		_show_body(true)
	_slide = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_slide.tween_method(_set_reveal, _reveal, target, 0.24 * absf(target - _reveal))
	if folded:
		_slide.tween_callback(_show_body.bind(false))
	_slide.finished.connect(func() -> void: _slide = null)

func _set_reveal(amount: float) -> void:
	_reveal = amount
	offset_bottom = lerpf($Heading.size.y, _full_bottom, amount)
	# Clip the field without moving its judgement line or changing note spacing.
	$Lanes.offset_bottom = _lane_bottom + _full_bottom - offset_bottom
	queue_redraw()

func _show_body(value: bool) -> void:
	$Lanes.visible = value
	_sync_strip()
	if value:
		$Lanes.tick(_seconds)

func hover_seconds() -> float:
	return $Density.hover_seconds()

func highlight(first: float, last: float) -> void:
	$Density.highlight(first, last)

func set_timeline(profile: Dictionary, duration: float, paused: bool) -> void:
	$Listen.set_icon("play" if paused else "pause")
	if not is_same($Density.data, profile) or $Density.duration != duration:
		$Density.configure(profile, duration)
		_sync_strip()

func _sync_strip() -> void:
	var available: bool = $Lanes.visible and $Density.duration > 0 and not $Density.data.is_empty()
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

func set_scroll(value: float, upscroll: bool) -> void:
	$Lanes.window_ms = value
	$Lanes.upscroll = upscroll

func load_pattern(lanes: Array, projection: RefCounted = null) -> void:
	$Lanes.load_pattern(lanes, projection)

func tick(seconds: float) -> void:
	_seconds = seconds
	if not $Lanes.visible:
		return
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
	if _reveal > 0:
		draw_style_box(_field, Rect2(0, header, size.x, size.y - header))
	if not button_pressed:
		draw_style_box(_bar, $Heading.get_rect())
		if $Heading.is_hovered():
			draw_style_box(_hover, $Heading.get_rect())
	UI.icon(self, "piano", Vector2(21, centre), 26)
	var arrow := Vector2(size.x - 23, centre)
	if button_pressed:
		UI.icon(self, "shrink", arrow, 24, Color.WHITE if is_hovered() else UI.MUTED)
	else:
		draw_set_transform(arrow, PI * _reveal)
		UI.icon(self, "down", Vector2.ZERO, 21, Color.WHITE if $Heading.is_hovered() else UI.MUTED)
