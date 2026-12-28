extends "res://pages/home/waveform.gd"
## Absolute chart seconds for both the compact player and the practice view.
signal region_selected(first: float, last: float)
const UP := Color("ff91b5")
const DOWN := Color("75e5de")
const SPEED := Color("ffda85")
const REVERSE := Color("fa8f78")
@export var playhead: Control
var practice := false
var data: Dictionary = {}
var duration := 0.0
var selection := Vector2(-1, -1)
var _anchor := -1.0
var _peak := 1.0
var _held := false
var _jumps := PackedInt32Array()
var _first_jump_ms := PackedFloat64Array()
var _touch := -1

func set_playback(fraction: float) -> void:
	progress = fraction
	_place_playhead()

func _place_playhead() -> void:
	# The needle moves between bins without rebuilding the graph on every clock sample.
	if playhead:
		playhead.visible = progress > 0 and not _drag
		playhead.position.x = progress * size.x - playhead.size.x * 0.5

func cancel_scrub() -> void:
	_anchor = -1
	_touch = -1
	super()

func configure(profile: Dictionary, visible_seconds: float) -> void:
	# The first chart profile can arrive while the fallback waveform is being dragged.
	if profile.is_empty() or not data.is_empty() or not _drag:
		cancel_scrub()
	data = profile
	_jumps = profile.get("jumps", PackedInt32Array())
	_first_jump_ms = profile.get("first_jump_ms", PackedFloat64Array())
	duration = visible_seconds
	if not profile.is_empty():
		_peak = 1.0
		_held = false
		for value: float in profile.press:
			_peak = maxf(_peak, value)
		for value: float in profile.release:
			_peak = maxf(_peak, value)
			_held = _held or value > 0.0
	queue_redraw()

func hover_seconds() -> float:
	return _hover * duration if _hover >= 0 and is_visible_in_tree() else -1.0

func highlight(start: float, end: float) -> void:
	selection = Vector2(start, end)
	queue_redraw()

func _index(fraction: float) -> int:
	return clampi(floori(fraction * duration / data.duration * data.press.size()), 0, data.press.size() - 1)

func readout(fraction: float) -> String:
	if data.is_empty() or fraction < 0:
		return ""
	var i := _index(fraction)
	var text := tr("progress.density") % [data.press[i], data.release[i]]
	if not data.low.is_empty():
		var low: float = data.low[i]
		var high: float = data.high[i]
		text += "    SV × SSF " if data.get("zoom", false) else "    SV "
		text += _multiplier(low) if is_equal_approx(low, high) else _multiplier(low) + "…" + _multiplier(high)
	if i < _jumps.size() and _jumps[i] > 0:
		text += "    JUMP ×%d" % _jumps[i]
	return text

func _multiplier(value: float) -> String:
	if absf(value) >= 10000 or (value != 0 and absf(value) < 0.01):
		return String.num_scientific(value) + "×"
	return "%.2f×" % value

func _gui_input(event: InputEvent) -> void:
	if data.is_empty() or duration <= 0.0:
		super(event)
		return
	if event is InputEventScreenTouch:
		if event.pressed and _touch == -1:
			_touch = event.index
		elif _touch != event.index:
			return
		_move(event.position.x, event.pressed, not event.pressed, practice, event.canceled)
		if not event.pressed:
			_touch = -1
	elif event is InputEventScreenDrag and event.index == _touch:
		_move(event.position.x, false, false, practice)
	elif _touch != -1:
		return
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_move(event.position.x, event.pressed, not event.pressed, practice or event.shift_pressed, event.canceled)
	elif event is InputEventMouseMotion:
		if (_drag or _anchor >= 0) and not (event.button_mask & MOUSE_BUTTON_MASK_LEFT):
			cancel_scrub()
		_move(event.position.x, false, false, practice)
	else:
		return
	accept_event()

func _move(x: float, begin: bool, done: bool, selecting: bool, cancelled := false) -> void:
	if cancelled or (done and not _drag and _anchor < 0):
		cancel_scrub()
		return
	_hover = clampf(x / maxf(1, size.x), 0, 1)
	if begin:
		_anchor = _hover if selecting else -1
		_drag = not selecting
	if done:
		if _anchor >= 0 and absf(_anchor - _hover) * size.x >= 3:
			region_selected.emit(minf(_anchor, _hover) * duration, maxf(_anchor, _hover) * duration)
		elif _drag:
			seek_requested.emit(_hover)
		_anchor = -1
		_drag = false
		if _touch != -1 or x < 0 or x > size.x:
			_hover = -1
	queue_redraw()

func _draw() -> void:
	_place_playhead()
	if data.is_empty() or duration <= 0.0:
		super()
		return
	var bars := maxi(1, int(size.x / spacing))
	var step := size.x / bars
	var base := size.y * (0.60 if _held else 0.90)
	var top := size.y * (0.28 if not data.low.is_empty() else 0.08)
	var played := _hover if _drag and _hover >= 0 else progress
	var selected := selection
	if _anchor >= 0 and _hover >= 0:
		selected = Vector2(minf(_anchor, _hover), maxf(_anchor, _hover)) * duration
	if selected.x >= 0:
		var edges := selected.clampf(0.0, duration) / duration * size.x
		if selected.y < 0:
			edges.y = edges.x
		draw_rect(Rect2(edges.x, 0, edges.y - edges.x, size.y), Color(UP, 0.12))
		for edge: float in [edges.x, edges.y]:
			draw_line(Vector2(edge, 0), Vector2(edge, size.y), UP, 2.5)
	var last := Vector2.ZERO
	for i in bars:
		var t := float(i) / bars
		var from := _index(t)
		var to := _index((i + 0.999) / bars)
		var down := 0.0
		var up := 0.0
		var low := INF
		var high := -INF
		for j in range(from, to + 1):
			down = maxf(down, data.press[j])
			up = maxf(up, data.release[j])
			if not data.low.is_empty():
				low = minf(low, data.low[j])
				high = maxf(high, data.high[j])
		var x := step * i
		var weight := 1.0 if practice or t < played else 0.55
		if selected.y >= 0 and (t * duration < selected.x or t * duration > selected.y):
			weight = 0.3
		var h := 2.0 + (base - top - 2.0) * down / _peak
		_draw_peak(Rect2(x, base - h, step * 0.68, h), Color(UP, weight))
		if up > 0.0:
			_draw_peak(Rect2(x, base + 2, step * 0.68, 1 + (size.y - base - 5) * up / _peak), Color(DOWN, weight))
		if low != INF:
			var center := x + step * 0.35
			var point := Vector2(center, _sv_y(high))
			var bottom := Vector2(center, _sv_y(low))
			var color := REVERSE if low < 0 else SPEED
			if i > 0:
				draw_line(last, point, color, 1.7, true)
			if low != high:
				draw_line(point, bottom, color, 2.3, true)
			if low <= 0:
				draw_circle(bottom, 1.8, color)
			last = point
	_draw_jumps()
	if not practice and selected.x >= 0:
		draw_marks(selected)
	if not practice and not playhead:
		draw_line(Vector2(played * size.x, 0), Vector2(played * size.x, size.y), Color.WHITE, 2.0)
	if _hover >= 0:
		_draw_hover(_hover * size.x)

func draw_marks(selected: Vector2) -> void:
	for edge: float in [selected.x, selected.y]:
		if edge < 0:
			continue
		var x := clampf(edge / duration, 0, 1) * size.x
		draw_line(Vector2(x, 0), Vector2(x, size.y), SPEED, 2.5)
		draw_circle(Vector2(x, 4), 4.0, SPEED, true, -1, true)

func _draw_jumps() -> void:
	if _jumps.is_empty() or duration <= 0.0:
		return
	var scale_x := size.x / (1000.0 * duration)
	var last_x := -INF
	for i in mini(_jumps.size(), _first_jump_ms.size()):
		if _jumps[i] == 0:
			continue
		var x := maxf(0.0, _first_jump_ms[i] * scale_x)
		if x > size.x:
			break
		if x - last_x < 4.0:
			continue
		last_x = x
		draw_line(Vector2(x - 2, 6), Vector2(x, 2), SPEED, 2.0, true)
		draw_line(Vector2(x, 2), Vector2(x + 2, 6), SPEED, 2.0, true)

func _draw_peak(box: Rect2, tone: Color) -> void:
	if not playhead:
		super(box, tone)
		return
	var center := box.get_center()
	var radius := box.size.x * 0.32
	var end := Vector2(0, maxf(0, box.size.y * 0.5 - radius))
	var ink := Color("17182e").lerp(Color(tone, 1.0), tone.a)
	draw_circle(center - end, radius, ink, true, -1, true)
	if end.y > 0:
		draw_line(center - end, center + end, ink, radius * 2.0 + 0.35, true)
		draw_circle(center + end, radius, ink, true, -1, true)

func _draw_hover(x: float) -> void:
	var point := Vector2(x, 0)
	draw_line(point, Vector2(x, size.y), Color(UP, 0.95), 2.5, true)
	if playhead:
		draw_circle(point, 4.0, UP, true, -1, true)
		draw_circle(point, 2.0, Color.WHITE, true, -1, true)

func _sv_y(value: float) -> float:
	return 3.0 + (0.5 - 0.5 * value / (1.0 + absf(value))) * (size.y * 0.28 - 4.0)
