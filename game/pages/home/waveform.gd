extends Control
## The two menu loops have offline peak envelopes. No decoding during redraw.
signal seek_requested(fraction: float)
signal preview_changed(fraction: float)
@export var played_color := Color("#42e5ff")
@export var remaining_color := Color("#a4bad6")
@export var preview_color := Color.WHITE
@export var spacing := 5.0
@export var amplitude := 0.36
var peaks := PackedByteArray():
	set(value):
		peaks = value
		queue_redraw()
var progress := 0.0:
	set(value):
		var previous := progress
		progress = clampf(value, 0.0, 1.0)
		# The waveform changes only when another bar crosses the playhead.
		var bars := maxi(1, int(size.x / spacing))
		if ceili(previous * bars) != ceili(progress * bars):
			queue_redraw()
var _hover := -1.0:
	set(fraction):
		if fraction != _hover:
			_hover = fraction
			preview_changed.emit(fraction)
var _drag := false

func _ready() -> void:
	mouse_exited.connect(_leave)

func _notification(what: int) -> void:
	if what in [NOTIFICATION_DISABLED, NOTIFICATION_APPLICATION_FOCUS_OUT,
			NOTIFICATION_WM_WINDOW_FOCUS_OUT, NOTIFICATION_APPLICATION_PAUSED] or (
			what == NOTIFICATION_VISIBILITY_CHANGED and not is_visible_in_tree()):
		cancel_scrub()

func cancel_scrub() -> void:
	if _drag or _hover >= 0:
		_drag = false
		_leave()

func time_text(seconds: float, duration: float) -> String:
	return "%d:%02d / %d:%02d" % [floori(seconds / 60), int(seconds) % 60,
			floori(duration / 60), int(duration) % 60]

func _leave() -> void:
	_hover = -1
	queue_redraw()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		if event.canceled or (not event.pressed and not _drag):
			cancel_scrub()
			return
		_drag = event.pressed
		_hover = clampf(event.position.x / size.x, 0, 1)
		if not _drag:
			seek_requested.emit(_hover)
			if not Rect2(Vector2.ZERO, size).has_point(event.position):
				_hover = -1
	elif event is InputEventMouseMotion:
		if _drag and not (event.button_mask & MOUSE_BUTTON_MASK_LEFT):
			cancel_scrub()
		_hover = clampf(event.position.x / size.x, 0, 1)
	queue_redraw()

func _played_fraction() -> float:
	return _hover if _drag and _hover >= 0 else progress

func _draw() -> void:
	if peaks.is_empty():
		return
	var bars := maxi(1, int(size.x / spacing))
	var step := size.x / bars
	var played := _played_fraction()
	var filled := ceili(played * bars)
	for i in bars:
		var t := float(i) / bars
		var h := 3.0 + peaks[int(t * peaks.size())] * amplitude
		var color := played_color if i < filled else remaining_color
		if _hover >= 0 and t <= _hover and i >= filled:
			color = preview_color
		_draw_peak(Rect2(step * i, (size.y - h) * 0.5, step * 0.60, h), color)
	if _hover >= 0:
		_draw_hover(_hover * size.x)

func _draw_peak(box: Rect2, tone: Color) -> void:
	draw_rect(box, tone)

func _draw_hover(x: float) -> void:
	draw_line(Vector2(x, 1), Vector2(x, size.y - 1), Color("#ff5b89"), 3)
