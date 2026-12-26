extends Panel
## Capture one pointer on the lip, keeping the drag independent of list scrolling.
signal grabbed
signal dragged(distance: float)
signal released(close: bool)
const NONE := -2
const MOUSE := -1
var _pointer := NONE
var _start := 0.0
var _moved := false

func _ready() -> void:
	visibility_changed.connect(cancel)

func cancel() -> void:
	_pointer = NONE
	_moved = false
	$Arrow.position.x = 2.0

func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_WINDOW_FOCUS_OUT and _pointer != NONE:
		cancel()
		released.emit(false)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_press(MOUSE, event.position.x, event.pressed, event.canceled)
	elif event is InputEventMouseMotion and _pointer == MOUSE:
		_move(event.position.x)
	elif event is InputEventScreenTouch:
		_press(event.index, event.position.x, event.pressed, event.canceled)
	elif event is InputEventScreenDrag and _pointer == event.index:
		_move(event.position.x)

func _press(pointer: int, x: float, down: bool, canceled: bool) -> void:
	if down and _pointer == NONE:
		_pointer = pointer
		_start = global_position.x + x
		$Arrow.position.x = 0.0
		grabbed.emit()
	elif not down and _pointer == pointer:
		var distance := _start - (global_position.x + x)
		var tap := not _moved and absf(distance) < 7.0
		cancel()
		released.emit(not canceled and (tap or distance >= 128.0))

func _move(x: float) -> void:
	# The lip follows the hand. Measure in viewport coordinates before moving it.
	var distance := _start - (global_position.x + x)
	if absf(distance) >= 7.0:
		_moved = true
	if _moved:
		dragged.emit(distance)
