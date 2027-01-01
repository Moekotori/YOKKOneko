extends Control
## Two rows share the section plots' horizontal scale. Only occupied bins are selectable.
signal practice(bin: int)
const UI := preload("res://pages/song_select/palette.gd")
const FAIL := Color("ff7587")
const RETRY := Color("ffc279")
var _marks: Array
var _bins: int
var _peak := 1
var _index := 0
var _profile: Dictionary
var _totals := Vector2i.ZERO

func present(data: Dictionary) -> void:
	_marks = data.heat
	_bins = data.bins
	_profile = data
	for i in _marks.size():
		var point: Vector3i = _marks[i]
		_totals += Vector2i(point.y, point.z)
		_peak = maxi(_peak, maxi(point.y, point.z))
		if point.y + point.z > _marks[_index].y + _marks[_index].z:
			_index = i
	focus_entered.connect(queue_redraw)
	focus_exited.connect(queue_redraw)
	show()
	queue_redraw()

func _x(bin: int) -> float:
	return 51.0 + (bin + 0.5) * (size.x - 74.0) / _bins

func _draw() -> void:
	if _marks.is_empty():
		return
	var point: Vector3i = _marks[_index]
	var at := UI.clock_ms(clampi(roundi(_profile.origin + point.x * _profile.step), 0, _profile.end))
	var font := get_theme_default_font()
	draw_string(font, Vector2(51, 20), tr("heat.failed") % _totals.x, HORIZONTAL_ALIGNMENT_LEFT, 220, 18, FAIL)
	draw_string(font, Vector2(283, 20), tr("heat.retry") % _totals.y, HORIZONTAL_ALIGNMENT_LEFT, 220, 18, RETRY)
	draw_string(font, Vector2(510, 20), tr("heat.practice") % [at, point.y, point.z],
			HORIZONTAL_ALIGNMENT_RIGHT, size.x - 533, 18, UI.LIGHT)
	for line in 2:
		var y := 31 + line * 25
		draw_rect(Rect2(51, y, size.x - 74, 21), Color("191b30"))
		for mark: Vector3i in _marks:
			var count := mark[line + 1]
			if count == 0:
				continue
			var shade := FAIL if line == 0 else RETRY
			shade.a = 0.38 + 0.62 * sqrt(float(count) / _peak)
			var width := maxf(4, (size.x - 74.0) / _bins - 1)
			draw_rect(Rect2(_x(mark.x) - width * .5, y, width, 21), shade)
	draw_rect(Rect2(_x(point.x) - 5, 29, 10, 50), UI.PINK if has_focus() else UI.LIGHT, false, 2)

func _nearest(x: float) -> void:
	var nearest := 0
	for i in range(1, _marks.size()):
		if absf(_x(_marks[i].x) - x) < absf(_x(_marks[nearest].x) - x):
			nearest = i
	if nearest != _index:
		_index = nearest
		queue_redraw()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		_nearest(event.position.x)
		return
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
		_nearest(event.position.x)
	elif event is InputEventScreenTouch and event.pressed:
		_nearest(event.position.x)
	elif event.is_action_pressed("ui_left", true) or event.is_action_pressed("ui_right", true):
		_index = wrapi(_index + (1 if event.is_action_pressed("ui_right", true) else -1), 0, _marks.size())
		queue_redraw()
		accept_event()
		return
	elif not event.is_action_pressed("ui_accept"):
		return
	accept_event()
	if event is InputEventMouseButton or event is InputEventScreenTouch:
		var tolerance := maxf(24, (size.x - 74.0) / _bins * .5)
		if event.position.y < 26 or absf(event.position.x - _x(_marks[_index].x)) > tolerance:
			return
	practice.emit(_marks[_index].x)
