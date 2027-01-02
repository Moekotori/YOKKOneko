extends RefCounted
## One pointer owns the list until release or cancellation. A canceled gesture
## must never turn a late button-up into a card click.
signal dragged(pixels: float)
signal grabbed
signal sought(fraction: float)
signal options_requested(row: int, level: int)
signal released(flick: int)

const NONE := -1
const MOUSE := -2
const RIGHT := -3
const NO_CARD := Vector2i(-1, -1)
const DRAG_DISTANCE := 10.0
var suppress_click := false
var pending_tap: bool:
	get: return _pointer != NONE and _pointer != RIGHT and not suppress_click
var _pointer := NONE
var _origin := Vector2.ZERO
var _card := NO_CARD
var _last_y := 0.0
var _time := 0
var _velocity := 0.0

func flick_speed() -> float:
	# Convert the release sample from pixels/ms to pixels/s.
	return absf(_velocity) * 1000.0

func cancel(keep_drag := false) -> void:
	if _pointer == NONE:
		return
	var moving := _pointer != RIGHT and suppress_click
	if keep_drag and (moving or (_pointer == RIGHT and _card == NO_CARD)):
		return
	_pointer = NONE
	suppress_click = true
	if moving:
		released.emit(0)

func begin_seek(point: Vector2, area: Control, card := NO_CARD) -> void:
	if _pointer != NONE:
		return
	_pointer = RIGHT
	_origin = point
	_card = card
	if card == NO_CARD:
		_seek(point, area)

func _seek(point: Vector2, area: Control) -> void:
	# A small movement on a card still belongs to its context click.
	if _card != NO_CARD and _origin.distance_to(point) < DRAG_DISTANCE:
		return
	_card = NO_CARD
	var bounds := area.get_global_rect()
	sought.emit(clampf((point.y - bounds.position.y) / maxf(1.0, bounds.size.y), 0.0, 1.0))

func _right_input(event: InputEvent, area: Control) -> void:
	if event is InputEventMouseMotion:
		if event.button_mask & MOUSE_BUTTON_MASK_RIGHT:
			_seek(event.position, area)
		else:
			cancel()
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_RIGHT:
		if event.canceled or event.pressed:
			cancel()
			return
		_seek(event.position, area)
		_pointer = NONE
		if _card != NO_CARD:
			options_requested.emit(_card.x, _card.y)
	elif event.is_pressed():
		cancel()

func handle(event: InputEvent, area: Control, motion: bool) -> void:
	if _pointer == RIGHT:
		_right_input(event, area)
		return
	if event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT):
		var pointer: int = event.index if event is InputEventScreenTouch else MOUSE
		if _pointer != NONE and _pointer != pointer:
			return
		if event.canceled:
			cancel()
		elif event.pressed:
			cancel()
			suppress_click = false
			if area.get_global_rect().has_point(event.position):
				_pointer = pointer
				_last_y = event.position.y
				_velocity = 0.0
				_time = Time.get_ticks_msec()
				grabbed.emit()
		elif _pointer == pointer:
			_release(motion)
	elif event is InputEventMouseMotion and _pointer == MOUSE:
		if event.button_mask & MOUSE_BUTTON_MASK_LEFT:
			_move(event.position.y)
		else:
			cancel()
	elif event is InputEventScreenDrag and _pointer == event.index:
		_move(event.position.y)

func _release(motion: bool) -> void:
	# A held finger and mouse drags settle at the nearest row.
	var flick := 0
	if _pointer != MOUSE and motion and Time.get_ticks_msec() - _time < 72 and absf(_velocity) > 1.05:
		flick = 1 if _velocity < 0 else -1
	_pointer = NONE
	if suppress_click:
		released.emit(flick)

func _move(y: float) -> void:
	var delta := y - _last_y
	if not suppress_click and absf(delta) < DRAG_DISTANCE:
		return
	suppress_click = true
	if _pointer != MOUSE:
		var now := Time.get_ticks_msec()
		if delta * _velocity < 0.0:
			_velocity = 0.0
		_velocity = lerpf(_velocity, delta / maxi(1, now - _time), 0.35)
		_time = now
	_last_y = y
	dragged.emit(delta)
