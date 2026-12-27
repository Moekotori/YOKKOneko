extends Control
## Left to right, read each group from bottom to top. The same mapping is used
## for point, drag, keyboard navigation and the audio cursor.

signal seek(seconds: float)
signal practice(first: float, last: float)
signal cursor_changed(seconds: float)
const UI := preload("res://pages/song_select/palette.gd")
const Atlas := preload("res://pages/song_select/overview/StripTexture.cs")
const LABEL := 34.0
const IDLE := -2
var _atlas: Texture2D
var _count := 1
var _lanes := 0
var _duration := 0.0
var _pointer := IDLE
var _down: Vector2
var _anchor := 0.0
var _target := 0.0
var _drag := false

func present(profile: Dictionary) -> void:
	_count = profile.columns
	_lanes = profile.keys
	_duration = profile.end / 1000.0
	_atlas = Atlas.new().Make(profile.cells, _count, profile.rows, _lanes)
	_move(0.0)

func _move(seconds: float) -> void:
	_target = clampf(seconds, 0.0, _duration)
	cursor_changed.emit(_target)
	queue_redraw()

func _time(at: Vector2) -> float:
	var column := clampi(floori(at.x * _count / size.x), 0, _count - 1)
	var portion := 1.0 - clampf(at.y / (size.y - LABEL), 0.0, 1.0)
	return (column + portion) * _duration / _count

func jump(ms: int) -> void:
	_move(ms / 1000.0)
	seek.emit(_target)

func _gui_input(event: InputEvent) -> void:
	if not _atlas:
		return
	if event is InputEventKey and event.pressed:
		match event.keycode:
			KEY_LEFT, KEY_RIGHT:
				_move(_target + _duration / _count * (1 if event.keycode == KEY_RIGHT else -1))
			KEY_UP, KEY_DOWN:
				_move(_target + (1 if event.keycode == KEY_UP else -1))
			KEY_ENTER, KEY_KP_ENTER, KEY_SPACE:
				seek.emit(_target)
			_:
				return
		accept_event()
		return
	if event is InputEventMouseMotion or event is InputEventScreenDrag:
		var pointer: int = event.index if event is InputEventScreenDrag else -1
		if pointer == _pointer:
			_drag = _drag or _down.distance_to(event.position) > 7.0
			_move(_time(event.position))
			accept_event()
		elif event is InputEventMouseMotion and _pointer == IDLE:
			_move(_time(event.position))
		return
	if not (event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT)):
		return
	var id: int = event.index if event is InputEventScreenTouch else -1
	if event.pressed and _pointer == IDLE:
		grab_focus()
		_pointer = id
		_down = event.position
		_anchor = _time(_down)
		_move(_anchor)
	elif not event.pressed and _pointer == id:
		_pointer = IDLE
		_move(_time(event.position))
		var dragged := _drag or _down.distance_to(event.position) > 7.0
		_drag = false
		if not event.canceled:
			if dragged and absf(_anchor - _target) >= 0.1:
				practice.emit(minf(_anchor, _target), maxf(_anchor, _target))
			else:
				seek.emit(_target)
	accept_event()

func _draw() -> void:
	if not _atlas:
		return
	var w := size.x / _count
	var h := size.y - LABEL
	var step := _duration / _count
	var font := get_theme_font("body", "Song")
	var source_width := float(_atlas.get_width()) / _count
	var gap := clampf(w * 0.10, 3.0, 14.0)
	var column := mini(_count - 1, floori(_target / step))
	for i in _count:
		var x := w * i
		var area := Rect2(x + gap * 0.5, 0, w - gap, h)
		draw_rect(area, Color("161c2e") if i == column else Color("0d0f1c"))
		for j in range(1, 4):
			var y := h * j / 4.0
			draw_line(Vector2(area.position.x,y), Vector2(area.end.x,y), Color("ffffff17"))
		var src := Rect2(i * source_width, 0, source_width, _atlas.get_height())
		draw_texture_rect_region(_atlas, area, src)
		draw_string(font, Vector2(x, h + 25), UI.clock(i * step), HORIZONTAL_ALIGNMENT_CENTER,
			w, clampi(int(w / 2.8), 10, 18), UI.MUTED if i != column else Color.WHITE)
		if _drag:
			var a := clampf(minf(_anchor, _target) / step - i, 0, 1)
			var b := clampf(maxf(_anchor, _target) / step - i, 0, 1)
			if b > a:
				draw_rect(Rect2(x, (1.0 - b) * h, w, (b - a) * h), Color("ff86b14f"))
	var pos := Vector2(column * w, (1.0 - (_target / step - column)) * h)
	draw_line(pos, pos + Vector2(w, 0), UI.PINK, 3)
