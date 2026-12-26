extends Control
## The two menu loops have offline peak envelopes. No decoding during redraw.
signal seek_requested(fraction: float)
signal preview_changed(fraction: float)
@export var played_color := Color("#42e5ff")
@export var remaining_color := Color("#a4bad6")
@export var preview_color := Color.WHITE
@export var spacing := 5.0
@export var amplitude := 0.36
var peaks := PackedByteArray()
var progress := 0.0:
	set(value):
		progress = clampf(value, 0.0, 1.0)
		queue_redraw()
var _hover := -1.0:
	set(fraction):
		if fraction != _hover:
			_hover = fraction
			preview_changed.emit(fraction)
var _drag := false

func _ready() -> void:
	mouse_exited.connect(_leave)

func time_text(seconds: float, duration: float) -> String:
	return "%d:%02d / %d:%02d" % [floori(seconds / 60), int(seconds) % 60,
			floori(duration / 60), int(duration) % 60]

func _leave() -> void:
	_hover = -1
	queue_redraw()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_drag = event.pressed
		_hover = clampf(event.position.x / size.x, 0, 1)
		if not _drag:
			seek_requested.emit(_hover)
			if not Rect2(Vector2.ZERO, size).has_point(event.position):
				_hover = -1
		accept_event()
	elif event is InputEventMouseMotion:
		_hover = clampf(event.position.x / size.x, 0, 1)
	queue_redraw()

func _draw() -> void:
	if peaks.is_empty():
		return
	var bars := maxi(1, int(size.x / spacing))
	var step := size.x / bars
	var played := _hover if _drag and _hover >= 0 else progress
	for i in bars:
		var t := float(i) / bars
		var h := 3.0 + peaks[int(t * peaks.size())] * amplitude
		var color := played_color if t < played else remaining_color
		if _hover >= 0 and t <= _hover and t >= played:
			color = preview_color
		draw_rect(Rect2(step * i, (size.y - h) * 0.5, step * 0.60, h), color)
	if _hover >= 0:
		draw_line(Vector2(_hover * size.x, 1), Vector2(_hover * size.x, size.y - 1), Color("#ff5b89"), 3)
