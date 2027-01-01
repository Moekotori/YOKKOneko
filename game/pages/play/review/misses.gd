extends VBoxContainer
## A timeline click replays the nearest phrase. Arrows select one without leaving the report.

signal chosen(index: int, practice: bool)

const UI := preload("res://pages/song_select/palette.gd")
const INSET := 24.0
var _sections := PackedInt32Array()
var _end := 1
var _index := 0
var _hover := -1
@onready var _rail: Control = $Rail
@onready var _ring := preload("res://components/motion/reveal.gd").new(_rail, _rail.queue_redraw)

func _ready() -> void:
	_rail.draw.connect(_render)
	_rail.gui_input.connect(_point)
	_rail.mouse_exited.connect(_clear)
	$Row/Previous.pressed.connect(func() -> void: _select(_index - 1))
	$Row/Next.pressed.connect(func() -> void: _select(_index + 1))
	$Row/Watch.pressed.connect(func() -> void: chosen.emit(_index, false))
	$Row/Practice.pressed.connect(func() -> void: chosen.emit(_index, true))

func present(items: PackedInt32Array, last: int, can_watch: bool) -> void:
	_hover = -1
	_sections = items
	_end = maxi(last, 1)
	$Row/Watch.disabled = not can_watch
	_rail.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	$Row/Previous.disabled = items.size() == 3
	$Row/Next.disabled = items.size() == 3
	var worst := 0
	for i in range(3, items.size(), 3):
		if items[i + 2] > items[worst + 2]:
			worst = i
	_select(worst / 3)

func _select(index: int) -> void:
	_index = wrapi(index, 0, _sections.size() / 3)
	_ring.play(0.0, 0.16)
	_show_time(_index)
	_rail.queue_redraw()

func _show_time(index: int) -> void:
	var i := index * 3
	var at := UI.clock_ms(_sections[i])
	if _sections[i + 1] > _sections[i]:
		at += " – " + UI.clock_ms(_sections[i + 1])
	$Row/Info.text = "%02d / %02d   %s   ×%d" % [index + 1, _sections.size() / 3, at, _sections[i + 2]]

func _clear() -> void:
	_hover = -1
	_show_time(_index)
	_rail.queue_redraw()

func _point(event: InputEvent) -> void:
	var pressed: bool = (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed) or (event is InputEventScreenTouch and event.pressed)
	if not pressed and not event is InputEventMouseMotion:
		return
	var at := clampf((event.position.x - INSET) / maxf(1, _rail.size.x - 2 * INSET), 0, 1) * _end
	var nearest := 0
	var distance := INF
	for i in range(0, _sections.size(), 3):
		var delta := absf(at - clampf(at, _sections[i], _sections[i + 1]))
		if delta < distance:
			nearest = i / 3
			distance = delta
	if pressed:
		_rail.accept_event()
		_select(nearest)
		if not $Row/Watch.disabled:
			chosen.emit(nearest, false)
	elif nearest != _hover:
		_hover = nearest
		_show_time(nearest)
		_rail.queue_redraw()

func _render() -> void:
	var w := _rail.size.x - 2 * INSET
	var mid := _rail.size.y / 2.0
	_rail.draw_rect(Rect2(INSET, mid - 2, w, 4), Color("ffffff33"))
	for i in range(0, _sections.size(), 3):
		var x := INSET + w * _sections[i] / _end
		var width := maxf(5, w * (_sections[i + 1] - _sections[i]) / _end)
		var h := minf(17, 6 + sqrt(float(_sections[i + 2])) * 3)
		var bar := Rect2(x - 2, mid - h, width, 2 * h)
		_rail.draw_rect(bar, Color("eda398"))
		if i == (_hover if _hover >= 0 else _index) * 3:
			_rail.draw_rect(bar.grow(lerpf(9, 4, _ring.amount)), Color.WHITE, false, 2)
