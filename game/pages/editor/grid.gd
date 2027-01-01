extends Control

signal edited(lane: int, first: int, last: int, erase: bool)
signal turn(step: int)
const UI := preload("res://pages/song_select/palette.gd")
const SKY := Color("74deef")
const LEFT := 98.0
const TOP := 32.0
var _page: Dictionary
var _column := -1
var _anchor := 0
var _cursor := 0
var _erase := false
var _note := UI.panel(UI.LIGHT, 6)
var _track := UI.panel(Color("0d1124ca"), 18)
var _head := -1.0
var span := 0
var erasing := false
@onready var _page_in := preload("res://components/motion/reveal.gd").new(self)

func _ready() -> void:
	resized.connect($Pulse.clear)
	mouse_exited.connect(func() -> void:
		if not Input.is_mouse_button_pressed(MOUSE_BUTTON_LEFT):
			_column = -1
			queue_redraw()
	)

func present(page: Dictionary) -> void:
	$Pulse.clear()
	if not _page.is_empty() and (_page.bar != page.bar or _page.keys != page.keys or _page.snap != page.snap):
		_page_in.play(0.62, 0.13)
	_page = page
	_column = -1
	queue_redraw()

func confirm(lane: int, first: int, last: int, erase: bool) -> void:
	var cell := _cell()
	var head := _note_head(cell, lane, mini(first, last))
	var tail := _note_head(cell, lane, maxi(first, last))
	$Pulse.confirm(head.merge(tail), UI.PINK if erase else SKY)

func playhead(at: float) -> void:
	if at != _head:
		_head = at
		queue_redraw()

func _cell() -> Vector2:
	return Vector2((size.x - LEFT - 24.0) / _page.keys, (size.y - TOP - 55.0) / _page.rows)

func _point(pos: Vector2) -> Vector2i:
	var delta := (pos - Vector2(LEFT, TOP)) / _cell()
	return Vector2i(floori(delta.x), clampi(roundi(delta.y), 0, _page.rows))

func _gui_input(event: InputEvent) -> void:
	if _page.is_empty():
		return
	if event is InputEventMouseButton:
		if event.pressed and event.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
			turn.emit(-1 if event.button_index == MOUSE_BUTTON_WHEEL_UP else 1)
			accept_event()
		elif event.button_index in [MOUSE_BUTTON_LEFT, MOUSE_BUTTON_RIGHT]:
			var p := _point(event.position)
			if event.pressed and p.x >= 0 and p.x < _page.keys and p.y < _page.rows:
				_column = p.x
				_anchor = p.y
				_cursor = p.y
				_erase = erasing or event.button_index == MOUSE_BUTTON_RIGHT
			elif not event.pressed and _column >= 0:
				edited.emit(_column, _anchor, maxi(_anchor + span, p.y) if span > 0 and not _erase else p.y, _erase)
				_column = -1
			queue_redraw()
			accept_event()
	elif event is InputEventMouseMotion and _column >= 0:
		_cursor = _point(event.position).y
		queue_redraw()
		accept_event()

func _draw() -> void:
	if _page.is_empty():
		return
	var cell := _cell()
	var font := get_theme_font("body", "Song")
	var strong := get_theme_font("strong", "Song")
	var w: float = cell.x * _page.keys
	var bottom: float = TOP + cell.y * _page.rows
	draw_style_box(_track, Rect2(Vector2.ZERO, size))
	for lane: int in _page.keys:
		var x := LEFT + lane * cell.x
		var shade := Color("ffffff05") if lane % 2 == 0 else Color("9aa6de12")
		draw_rect(Rect2(x,TOP,cell.x-1,bottom-TOP), shade)
		draw_string(strong, Vector2(x,bottom + 35), str(lane + 1), HORIZONTAL_ALIGNMENT_CENTER, cell.x, 21, UI.MUTED)
	for row in range(_page.rows + 1):
		var y := TOP + row * cell.y
		var major: bool = row % _page.snap == 0
		if major:
			var sec: float = lerpf(_page.from, _page.to, row / float(_page.rows)) / 1000.0
			draw_string(font, Vector2(5,y+6), "%.2f" % sec, HORIZONTAL_ALIGNMENT_RIGHT, LEFT-22, 17, UI.MUTED)
		draw_line(Vector2(LEFT, y), Vector2(LEFT + w, y), Color("b1d5ff65" if major else "b1d5ff1b"), 1.5 if major else 1.0)
	var entries: PackedInt32Array = _page.notes
	for n in range(0, entries.size(), 3):
		var start: float = inverse_lerp(_page.from, _page.to, entries[n + 1]) * _page.rows
		var end: float = inverse_lerp(_page.from, _page.to, entries[n + 2]) * _page.rows
		var color := UI.PINK if _page.keys == 7 and entries[n] == 3 else (SKY if entries[n] % 2 == 1 else UI.LIGHT)
		_draw_note(cell, entries[n], start, end, color)
	if _column >= 0:
		_draw_note(cell, _column, minf(_anchor,_cursor), maxf(_anchor+span,_cursor), Color(UI.PINK if _erase else SKY, 0.65))
	if _head >= 0 and _head >= _page.from and _head <= _page.to:
		var y := TOP + (bottom - TOP) * inverse_lerp(_page.from, _page.to, _head)
		draw_line(Vector2(LEFT - 9, y), Vector2(LEFT + w + 9, y), UI.PINK, 4.0, true)
		draw_circle(Vector2(LEFT - 10, y), 6, UI.PINK)

func _note_head(cell: Vector2, lane: int, row: float) -> Rect2:
	var height := minf(15, cell.y * 0.64)
	var y := TOP + clampf(row, 0, _page.rows) * cell.y
	return Rect2(LEFT + (lane + 0.11) * cell.x, y - height * 0.5, cell.x * 0.78, height)

func _draw_note(cell: Vector2, lane: int, first: float, last: float, color: Color) -> void:
	var head := _note_head(cell, lane, first)
	if last > first:
		var y := head.get_center().y
		var end := TOP + clampf(last, 0, _page.rows) * cell.y
		draw_rect(Rect2(head.position.x, y, head.size.x, end - y), Color(color, 0.38))
		draw_rect(Rect2(head.position.x, end - 2, head.size.x, 4), color)
	_note.bg_color = color
	draw_style_box(_note, head)
