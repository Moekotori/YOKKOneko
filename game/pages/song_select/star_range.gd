extends Control
## The two handles travel on parallel scales one handle-width apart.
## Even a 0.1-star interval leaves room for both numbers and touch targets.

signal changed(limits: Vector2i)
signal committed
signal interacted

const UI := preload("res://pages/song_select/palette.gd")
const Face := preload("res://pages/song_select/filter_button.gd")
const ALL := preload("res://pages/song_select/navigation.gd").ALL_STARS
const TICKS := ALL.y - 1
const WIDTH := 50.0
const IDLE := -2
const MOUSE := -1
const BAND := 2

@onready var _start: float = $Reset.offset_right
var _limits := ALL
var _step := 0.1
var _part := 0
var _pointer := IDLE
var _grab_x := 0.0
var _origin := ALL
var _hot := -1
var _spectrum := GradientTexture1D.new()
var _base := Face.face(Face.SURFACE)
var _knobs := [Face.face(Color.WHITE, Color.WHITE), Face.face(Color.WHITE, Color.WHITE)]

func _ready() -> void:
	_spectrum.gradient = UI.Difficulty.track(10.0)
	$Reset.pressed.connect(_reset)
	mouse_exited.connect(_hover.bind(-1))
	$Reset.present(_limits == ALL, _step > 0.1)

func _notification(what: int) -> void:
	if what in [NOTIFICATION_WM_WINDOW_FOCUS_OUT, NOTIFICATION_APPLICATION_FOCUS_OUT,
			NOTIFICATION_APPLICATION_PAUSED, NOTIFICATION_DISABLED] or (
			what == NOTIFICATION_VISIBILITY_CHANGED and not is_visible_in_tree()):
		_pointer = IDLE
		_hover(-1)
		queue_redraw()

func present(limits: Vector2i, step := _step) -> void:
	if _limits == limits and step == _step:
		return
	if _step != step or (_limits == ALL) != (limits == ALL):
		$Reset.present(limits == ALL, step > 0.1)
	if _step != step:
		_pointer = IDLE
		_step = step
	_limits = limits
	queue_redraw()

func _reset() -> void:
	_pointer = IDLE
	interacted.emit()
	present(ALL)
	changed.emit(ALL)
	committed.emit()

func _travel() -> float:
	return size.x - _start - WIDTH * 2

func _center(handle: int) -> float:
	return _start + WIDTH * (0.5 + handle) + (_limits[handle] - handle) * _travel() / TICKS

func _has_point(point: Vector2) -> bool:
	return Rect2(_start, 0, size.x - _start, size.y).has_point(Face.face_point(point, size.y))

func _part_at(x: float) -> int:
	var left := _center(0)
	var right := _center(1)
	# An open-ended or full-width selection still allows click-to-set on the track.
	if _limits.y <= TICKS and _limits.y - _limits.x < TICKS \
			and x > left + WIDTH * 0.5 and x < right - WIDTH * 0.5:
		return BAND
	return 0 if x < (left + right) * 0.5 else 1

func _hover(part: int) -> void:
	if _hot != part:
		_hot = part
		queue_redraw()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_press(event.position, MOUSE, event.pressed, event.canceled)
	elif event is InputEventScreenTouch:
		_press(event.position, event.index, event.pressed, event.canceled)
	elif event is InputEventMouseMotion:
		if _pointer == MOUSE:
			if event.button_mask & MOUSE_BUTTON_MASK_LEFT:
				_move(event.position.x)
			else:
				_press(event.position, MOUSE, false, true)
		elif _pointer == IDLE:
			_hover(_part_at(Face.face_point(event.position, size.y).x))
	elif event is InputEventScreenDrag and _pointer == event.index:
		_move(event.position.x)
	else:
		return
	accept_event()

func _press(point: Vector2, pointer: int, pressed: bool, canceled: bool) -> void:
	if pressed and not canceled and _pointer == IDLE:
		interacted.emit()
		_pointer = pointer
		_origin = _limits
		_grab_x = point.x
		var x := Face.face_point(point, size.y).x
		_part = _part_at(x)
		if _part != BAND and absf(x - _center(_part)) > WIDTH * 0.5:
			# Project the initial click onto the rail, then follow horizontal motion only.
			_grab_x += _center(_part) - x
		_move(point.x)
	elif _pointer == pointer and (not pressed or canceled):
		if not canceled:
			_move(point.x)
		_pointer = IDLE
		_hover(-1)
		committed.emit()
	queue_redraw()

func _move(x: float) -> void:
	var ticks := roundi((x - _grab_x) * TICKS / _travel())
	var next := _limits
	if _part == BAND:
		var shift := clampi(ticks, -_origin.x, TICKS - _origin.y)
		next = _origin + Vector2i(shift, shift)
	elif _part == 0:
		next.x = clampi(_origin.x + ticks, 0, TICKS)
		next.y = maxi(next.y, next.x + 1)
	else:
		next.y = clampi(_origin.y + ticks, 1, ALL.y)
		next.x = mini(next.x, next.y - 1)
	if next != _limits:
		present(next)
		changed.emit(next)

func _draw() -> void:
	var y := size.y * 0.5
	var left := _center(0)
	var right := _center(1)
	draw_style_box(_base, Rect2(_start, 0, size.x - _start, size.y))
	draw_set_transform_matrix(Transform2D(Vector2.RIGHT, Vector2(-Face.SLOPE, 1), Vector2(0, y)))
	# Keep the full-height interaction area even though the spectrum is a thin rail.
	var begin := _start + 6.0
	var end := size.x - 6.0
	var part := _part if _pointer != IDLE else _hot
	var half := 6.0 if part == BAND else 5.0
	var band := Rect2(begin, -half, end - begin, half * 2)
	draw_rect(band.grow(1), Color("b9c1de5e"))
	draw_texture_rect(_spectrum, band, false)
	var dim := Color("14162bc9")
	draw_rect(Rect2(begin - 1, -half - 1, left - begin + 1, band.size.y + 2), dim)
	draw_rect(Rect2(right, -half - 1, end - right + 1, band.size.y + 2), dim)
	draw_set_transform(Vector2.ZERO)
	for i in 2:
		_draw_handle(i, Vector2(_center(i), y))

func _draw_handle(i: int, center: Vector2) -> void:
	var unlimited := _limits[i] == ALL.y
	var value := _limits[i] * 0.1
	var part := _part if _pointer != IDLE else _hot
	var active := part == BAND or part == i
	var box: StyleBoxFlat = _knobs[i]
	var tone := _spectrum.gradient.sample(value / 10.0)
	box.bg_color = tone.lerp(Face.LABEL, smoothstep(7.4, 8.2, value))
	box.bg_color = box.bg_color.lightened(0.2 if active else 0.08)
	box.border_color = Color.WHITE if active else Color("ffffff45")
	box.shadow_color = Color("090a184d")
	box.shadow_size = 4
	var extent := Vector2(WIDTH, size.y - (0.0 if active else 4.0))
	draw_style_box(box, Rect2(center - extent * 0.5, extent))
	if unlimited:
		UI.icon(self, "all", center, 23)
	else:
		var ink := Color.WHITE if value >= 5.5 else Color("100e24")
		draw_string(get_theme_font("strong", "Song"), center + Vector2(-WIDTH / 2, 6),
			"%.1f" % (_limits[i] * _step), HORIZONTAL_ALIGNMENT_CENTER, WIDTH, 17, ink)
