extends Control
## One read-only plot. All input is expressed in bins on the shared chart clock.
signal pointed(bin: int, anchor: int, audition: bool)

const UI := preload("res://pages/song_select/palette.gd")
const COLORS := [Color("75c9ff"), Color("ffda88"), Color("ff8cb5")]
const GRID := Color("abb2d326")
const TEXT := Color("acb4d0")
const IDLE := -2
var _paper := UI.panel(Color("121424"), 13)
var _lines: Array[PackedFloat32Array] = []
var _paths: Array[PackedVector2Array] = []
var _misses: Array = []
var _area: Rect2
var _peak := 1.0
var _count := 0
var _origin := 0.0
var _step := 0.0
var _end := 0.0
var _bin := 0
var _start := 0
var _stop := 0
var _pointer := IDLE
var _anchor := 0
var _extending := false
var _down := 0.0
var _dragged := false

func _ready() -> void:
	resized.connect(_layout)
	focus_exited.connect(func() -> void: _extending = false)

func set_lines(profile: Dictionary, series: Array[PackedFloat32Array]) -> void:
	_origin = profile.origin
	_step = profile.step
	_end = profile.end
	_count = profile.bins
	_misses = profile.misses
	_lines = series
	_peak = 1.0
	for values in _lines:
		for value in values:
			_peak = maxf(value, _peak)
	_peak = ceilf(_peak)
	_layout()

func mark(bin: int, start: int, stop: int) -> void:
	_bin = bin
	_start = start
	_stop = stop
	queue_redraw()

func _layout() -> void:
	_area = Rect2(51, 16, maxf(1, size.x - 74), maxf(1, size.y - 54))
	_paths.clear()
	# Keep a one-bin spike when a long song has more bins than screen pixels.
	var columns := mini(_count, int(_area.size.x))
	for values in _lines:
		var path := PackedVector2Array()
		if not values.is_empty():
			for x in columns:
				var a := floori(float(x) * _count / columns)
				var b := floori(float(x + 1) * _count / columns)
				var v := 0.0
				for i in range(a, b):
					v = maxf(v, values[i])
				path.append(Vector2(_x((a + b) * .5), _y(v)))
		_paths.append(path)
	queue_redraw()

func _x(bin: float) -> float:
	return _area.position.x + _area.size.x * bin / _count

func _y(value: float) -> float:
	return _area.end.y - value * _area.size.y / _peak

func _at(x: float) -> int:
	return clampi(floori((x - _area.position.x) / _area.size.x * _count), 0, _count - 1)

func _draw() -> void:
	draw_style_box(_paper, Rect2(Vector2.ZERO, size))
	if not _count:
		return
	var font := get_theme_default_font()
	for step in 3:
		var v := _peak * step * .5
		var y := _y(v)
		draw_line(Vector2(_area.position.x, y), Vector2(_area.end.x, y), GRID)
		draw_string(font, Vector2(3, y + 6), String.num(v, 1), HORIZONTAL_ALIGNMENT_RIGHT, 38, 16, TEXT)
	var ticks := clampi(int(_area.size.x / 160.0), 2, 10)
	for step in range(ticks + 1):
		var f := float(step) / ticks
		var x := _x(f * _count)
		var ms := minf(_end, _origin + _step * f * _count)
		var label := UI.clock(ms / 1000.0) if _end - _origin > 12000 else "%.1fs" % (ms / 1000.0)
		draw_line(Vector2(x, _area.position.y), Vector2(x, _area.end.y), GRID)
		draw_string(font, Vector2(minf(x - 46, size.x - 92), size.y - 10), label, HORIZONTAL_ALIGNMENT_CENTER, 92, 16, TEXT)
	var a := _x(_start)
	var b := _x(_stop + 1)
	draw_rect(Rect2(a, _area.position.y, b - a, _area.size.y), Color("beabff24"))
	for x: float in [a, b]:
		draw_line(Vector2(x, _area.position.y), Vector2(x, _area.end.y), Color("d1c7ff75"), 1.0)
	for side: int in [0, 2, 1]:
		var path := _paths[side]
		if path.size() > 1:
			draw_polyline(path, Color(COLORS[side], .87), 2.0, true)
		elif path.size() == 1:
			draw_line(Vector2(_area.position.x, path[0].y), Vector2(_area.end.x, path[0].y), COLORS[side], 2)
	# The red rail follows actual miss times, independent of the metric scale.
	for section: Vector3i in _misses:
		var left := _x(clampf((section.x - _origin) / _step, 0, _count))
		var right := _x(clampf((section.y - _origin) / _step, 0, _count))
		draw_rect(Rect2(left - 1.5, _area.end.y + 5, maxf(3, right - left + 3), 5), Color("ff696e"))
	var cursor := _x(_bin + .5)
	draw_line(Vector2(cursor, _area.position.y - 4), Vector2(cursor, _area.end.y + 5), Color("edecfcbb"), 1.5, true)
	for side: int in [0, 2, 1]:
		if _lines[side].is_empty():
			continue
		var dot := Vector2(cursor, _y(_lines[side][_bin]))
		draw_circle(dot, 6, Color("101321"))
		draw_circle(dot, 4, COLORS[side])

func _gui_input(event: InputEvent) -> void:
	if _count == 0:
		return
	if event is InputEventKey and event.pressed:
		match event.keycode:
			KEY_LEFT, KEY_RIGHT, KEY_HOME, KEY_END:
				var dest := _bin + (1 if event.keycode == KEY_RIGHT else -1)
				if event.keycode == KEY_HOME:
					dest = 0
				elif event.keycode == KEY_END:
					dest = _count - 1
				if not _extending:
					_anchor = _bin
				_extending = event.shift_pressed
				dest = clampi(dest, 0, _count - 1)
				pointed.emit(dest, _anchor if event.shift_pressed else dest, false)
			KEY_ENTER, KEY_KP_ENTER, KEY_SPACE:
				_extending = false
				pointed.emit(_bin, _bin, true)
			_:
				return
		accept_event()
		return
	if event is InputEventMouseMotion or event is InputEventScreenDrag:
		var source: int = event.index if event is InputEventScreenDrag else -1
		if source == _pointer:
			_dragged = _dragged or absf(event.position.x - _down) >= 5
			if _dragged:
				pointed.emit(_at(event.position.x), _anchor, false)
			accept_event()
		return
	if not (event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT)):
		return
	var pointer: int = event.index if event is InputEventScreenTouch else -1
	if event.pressed and _pointer == IDLE:
		grab_focus()
		_extending = false
		_pointer = pointer
		_down = event.position.x
		_anchor = _at(_down)
		_dragged = false
		pointed.emit(_anchor, _anchor, false)
	elif not event.pressed and _pointer == pointer:
		_pointer = IDLE
		if not event.canceled:
			_dragged = _dragged or absf(event.position.x - _down) >= 5
			pointed.emit(_at(event.position.x), _anchor, not _dragged)
	accept_event()
