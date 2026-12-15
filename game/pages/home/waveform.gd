extends Control
## The two menu loops have offline peak envelopes. No decoding during redraw.
signal seek_requested(fraction: float)
var peaks := PackedByteArray()
var progress := 0.0:
	set(value):
		progress = clampf(value, 0.0, 1.0)
		queue_redraw()
var _hover := -1.0
var _drag := false

func _ready() -> void:
	mouse_exited.connect(_leave)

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
	var bars := maxi(1, int(size.x / 5.0))
	var step := size.x / bars
	var played := _hover if _drag and _hover >= 0 else progress
	for i in bars:
		var t := float(i) / bars
		var h := 3.0 + peaks[int(t * peaks.size())] * 0.36
		var color := Color("#42e5ff") if t < played else Color("#a4bad6")
		if _hover >= 0 and t <= _hover and t >= played:
			color = Color.WHITE
		draw_rect(Rect2(step * i, (size.y - h) * 0.5, step * 0.60, h), color)
	if _hover >= 0:
		draw_line(Vector2(_hover * size.x, 1), Vector2(_hover * size.x, size.y - 1), Color("#ff5b89"), 3)
