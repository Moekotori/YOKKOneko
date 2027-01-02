extends PanelContainer
## The ribbon, clock and empty space pass pointer events up to this panel.
const IDLE := -2
const MOUSE := -1
var _pointer := IDLE
var _grab := Vector2.ZERO

func _ready() -> void:
	mouse_default_cursor_shape = CURSOR_MOVE
	get_parent_control().resized.connect(_keep_visible)
	resized.connect(_keep_visible)
	visibility_changed.connect(_keep_visible)

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT or what == NOTIFICATION_WM_WINDOW_FOCUS_OUT:
		_pointer = IDLE

func _keep_visible() -> void:
	if not is_visible_in_tree():
		_pointer = IDLE
		return
	_place(position)

func _place(at: Vector2) -> void:
	var limit := (get_parent_control().size - size).max(Vector2.ZERO)
	position = at.clamp(Vector2.ZERO, limit)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_grip(MOUSE, event.position, event.pressed and not event.canceled)
	elif event is InputEventScreenTouch:
		_grip(event.index, event.position, event.pressed and not event.canceled)
	elif event is InputEventMouseMotion and _pointer == MOUSE:
		if not event.button_mask & MOUSE_BUTTON_MASK_LEFT:
			_pointer = IDLE
			return
		_place(position + event.position - _grab)
		accept_event()
	elif event is InputEventScreenDrag and event.index == _pointer:
		_place(position + event.position - _grab)
		accept_event()

func _grip(pointer: int, at: Vector2, pressed: bool) -> void:
	if pressed and _pointer == IDLE:
		_pointer = pointer
		_grab = at
	elif not pressed and _pointer == pointer:
		_pointer = IDLE
	accept_event()
