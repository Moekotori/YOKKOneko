extends MarginContainer
## Intercept wheel input on the card surface before ScrollContainer jumps a
## whole step. Touch, trackpad panning, focus and scrollbar drags stay native.
var motion := true
var _scroll := preload("res://components/row_scroll.gd").new()
var _writing := false
@onready var _bar := (get_parent() as ScrollContainer).get_v_scroll_bar()

func _ready() -> void:
	stop()
	visibility_changed.connect(stop)
	_bar.value_changed.connect(_moved)
	_bar.changed.connect(stop)

func stop() -> void:
	_scroll.reset()
	set_process(false)

func _moved(_value: float) -> void:
	if not _writing:
		stop()

func _gui_input(event: InputEvent) -> void:
	if not motion or not event is InputEventMouseButton or not event.pressed or event.shift_pressed:
		return
	if event.button_index not in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
		return
	var limit := roundi(_bar.max_value - _bar.page)
	if limit <= 0:
		return
	var direction := 1 if event.button_index == MOUSE_BUTTON_WHEEL_DOWN else -1
	if not is_processing() or (_scroll.target - _scroll.cursor) * direction < 0:
		_scroll.seek(_bar.value)
	var step: float = _bar.page * 0.125 * (event.factor if event.factor > 0 else 1.0)
	_scroll.wheel(direction * step, limit + 1)
	set_process(_scroll.moving())
	accept_event()

func _process(delta: float) -> void:
	_scroll.advance(delta)
	_writing = true
	_bar.value = _scroll.cursor
	_writing = false
	set_process(_scroll.moving())
