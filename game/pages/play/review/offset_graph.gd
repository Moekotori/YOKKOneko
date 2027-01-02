extends Control
## Note targets on the horizontal axis, signed chart milliseconds vertically.
## Range feedback lives on a separate canvas to keep the dot batches cached.
signal selected(first: int, last: int)
const MUTED := Color("aaadb4")
const INKS := [Color("87c7d1"), Color("e6b1bc"), Color("eee3a6"), Color("f47c66")]
const GRID := Color("ffffff19")
const ALL := -1
var _data: RefCounted
var _limit := 50.0
var _lane := ALL
var _kind := 0
var _anchor := 0
var _cursor := 0
var _down_x := NAN
var _drag := false
var _finger := -1
var _pending := false
var _mark: Dictionary = {}
@onready var _selection := preload("res://components/motion/reveal.gd").new($Range)

func _ready() -> void:
	$Range.draw.connect(_draw_selection)
	focus_entered.connect($Range.queue_redraw)
	focus_exited.connect($Range.queue_redraw)
	resized.connect($Range.queue_redraw)

func present(data: RefCounted) -> void:
	_data = data
	_limit = maxf(30.0, ceilf(_data.PeakMs / 20.0) * 20.0)
	reset()
	queue_redraw()

func reset() -> void:
	_mark.clear()
	_down_x = NAN
	_drag = false
	_finger = -1
	_anchor = _data.FirstMs
	_cursor = _data.LastMs
	_commit()

func filter(lane: int, kind: int) -> void:
	_mark.clear()
	_lane = lane
	_kind = kind
	_commit()
	queue_redraw()

func _area() -> Rect2:
	return Rect2(78, 32, maxf(1, size.x - 122), maxf(1, size.y - 84))

func _x(at: int) -> float:
	var box := _area()
	return box.position.x + box.size.x * (at - _data.FirstMs) / maxi(1, _data.LastMs - _data.FirstMs)

func _time(x: float) -> int:
	var box := _area()
	return roundi(lerpf(_data.FirstMs, _data.LastMs, clampf((x - box.position.x) / box.size.x, 0.0, 1.0)))

static func timestamp(ms: int, precision := true) -> String:
	var seconds := absi(ms) / 1000
	var label := ("−" if ms < 0 else "") + "%d:%02d" % [seconds / 60, seconds % 60]
	return label + (".%03d" % (absi(ms) % 1000) if precision else "")

func _draw() -> void:
	if not _data:
		return
	var box := _area()
	var font := get_theme_font("body", "Song")
	for i in range(-2, 3):
		var y := box.get_center().y - i * box.size.y / 4.0
		var value := "%+d" % roundi(i * _limit / 2.0) if i else "0"
		draw_line(Vector2(box.position.x, y), Vector2(box.end.x, y),
			Color("e1e3e77a") if i == 0 else GRID, 1.5 if i == 0 else 1.0)
		draw_string(font, Vector2(4, y + 6), value, HORIZONTAL_ALIGNMENT_RIGHT, 58, 18, MUTED)
	draw_string(font, Vector2(0, 18), "ms", HORIZONTAL_ALIGNMENT_RIGHT, 60, 15, MUTED)
	var ticks := clampi(floori(box.size.x / 165.0), 2, 8)
	for i in ticks + 1:
		var x := box.position.x + box.size.x * i / ticks
		draw_line(Vector2(x, box.position.y), Vector2(x, box.end.y), GRID)
		var at := _time(x)
		var stamp := timestamp(at, _data.LastMs - _data.FirstMs < 12000)
		draw_string(font, Vector2(x - 50, box.end.y + 30), stamp, HORIZONTAL_ALIGNMENT_CENTER, 99, 16, MUTED)
	var groups: Array = _data.Marks(_lane, _kind, box, _limit)
	for i in groups.size():
		var lines: PackedVector2Array = groups[i]
		if lines.size() <= 512:
			for j in range(0, lines.size(), 2):
				draw_circle((lines[j] + lines[j + 1]) * 0.5, 4.5, INKS[i], true, -1, true)
		else:
			draw_multiline(groups[i], INKS[i], 3.0)

func _draw_selection() -> void:
	if not _data:
		return
	var layer: Control = $Range
	var box := _area()
	if has_focus():
		layer.draw_line(Vector2(box.position.x, box.end.y), box.end, Color("87c7d1a0"), 1.5)
	var first := mini(_anchor, _cursor)
	var last := maxi(_anchor, _cursor)
	if not _mark.is_empty():
		var pos := Vector2(_x(_mark.time), box.get_center().y - _mark.error * box.size.y / (2 * _limit))
		layer.draw_circle(pos, 7, Color("e1e3e7"), false, 1.6, true)
		var note := "%s    ·    %s    ·    %+.2f ms" % [tr("scatter.lane") % (_mark.lane + 1), timestamp(_mark.time), _mark.error]
		if _mark.tail:
			note += "    ·    " + tr("scatter.tail")
		layer.draw_string(get_theme_font("body", "Song"), Vector2(0, 21), note, HORIZONTAL_ALIGNMENT_CENTER, size.x, 17)
	if first == _data.FirstMs and last == _data.LastMs and not _drag:
		return
	var a := _x(first)
	var b := _x(last)
	layer.draw_rect(Rect2(box.position, Vector2(a - box.position.x, box.size.y)), Color("0e1015a3"))
	layer.draw_rect(Rect2(b, box.position.y, box.end.x - b, box.size.y), Color("0e1015a3"))
	layer.draw_rect(Rect2(a, box.position.y, b - a, box.size.y), Color("87c7d116"))
	for x in [a, b]:
		layer.draw_line(Vector2(x, box.position.y), Vector2(x, box.end.y), Color("c1e1e6"), 1.6)
		layer.draw_circle(Vector2(x, box.position.y), 4.0, Color.WHITE, true, -1, true)
	if _drag:
		var text := "%s   –   %s" % [timestamp(first), timestamp(last)]
		var left := clampf((a + b) * 0.5 - 130, 0, maxf(0, size.x - 260))
		layer.draw_string(get_theme_font("body", "Song"), Vector2(left, 21), text, HORIZONTAL_ALIGNMENT_CENTER, 260, 17)

func _commit() -> void:
	$Guide.clear()
	_pending = false
	$Range.queue_redraw()
	selected.emit(mini(_anchor, _cursor), maxi(_anchor, _cursor))

func _begin(x: float) -> void:
	$Guide.clear()
	_selection.finish()
	grab_focus()
	_down_x = x

func _is_tap(x: float) -> bool:
	return absf(_x(_time(x)) - _x(_time(_down_x))) < 3.0

func _move(x: float) -> void:
	# Keep the prior selection and statistics intact while a tap is held.
	if not _drag:
		if _is_tap(x):
			return
		_drag = true
		_mark.clear()
		_anchor = _time(_down_x)
	_cursor = _time(x)
	$Range.queue_redraw()
	if not _pending:
		_pending = true
		get_tree().create_timer(0.08).timeout.connect(_update_drag, CONNECT_ONE_SHOT)

func _update_drag() -> void:
	if _pending and _drag:
		_commit()

func _end(at: Vector2) -> void:
	_drag = false
	_finger = -1
	_cursor = _time(at.x)
	if _is_tap(at.x):
		_mark = _data.Inspect(_lane, _kind, _area(), _limit, at)
		_cursor = _mark.get("time", _cursor)
		# A tap selects a short interval even between two grid pixels.
		_anchor = maxi(_data.FirstMs, _cursor - 500)
		_cursor = mini(_data.LastMs, _cursor + 500)
		_selection.play(0.35, 0.14)
	else:
		_mark.clear()
		_anchor = _time(_down_x)
	_down_x = NAN
	_commit()

func _gui_input(event: InputEvent) -> void:
	if not _data:
		return
	if event is InputEventScreenTouch:
		if event.pressed and is_nan(_down_x):
			_finger = event.index
			_begin(event.position.x)
		elif not event.pressed and event.index == _finger:
			_end(event.position)
	elif event is InputEventScreenDrag and event.index == _finger:
		_move(event.position.x)
	elif event is InputEventMouseButton and _finger < 0 and event.button_index == MOUSE_BUTTON_LEFT:
		if event.pressed:
			_begin(event.position.x)
		elif not is_nan(_down_x):
			_end(event.position)
	elif event is InputEventMouseMotion and _finger < 0:
		if not is_nan(_down_x):
			_move(event.position.x)
		elif event.device != InputEvent.DEVICE_ID_EMULATION:
			var box := _area()
			if box.has_point(event.position):
				var ms := roundi((box.get_center().y - event.position.y) * 2.0 * _limit / box.size.y)
				$Guide.show_at(box, event.position, "%s    %+d ms" % [timestamp(_time(event.position.x)), ms], true)
			else:
				$Guide.dismiss()
	elif event is InputEventKey and event.pressed:
		if event.keycode == KEY_HOME:
			reset()
		elif event.keycode in [KEY_LEFT, KEY_RIGHT]:
			_mark.clear()
			var step := -500 if event.keycode == KEY_LEFT else 500
			if not event.shift_pressed:
				if mini(_anchor, _cursor) == _data.FirstMs and maxi(_anchor, _cursor) == _data.LastMs:
					_cursor = _data.LastMs if step < 0 else _data.FirstMs
				_anchor = _cursor
			_cursor = clampi(_cursor + step, _data.FirstMs, _data.LastMs)
			_commit()
		else:
			return
	else:
		return
	accept_event()
