extends "res://pages/song_select/chart_rail.gd"
## Preserve the committed range until release so cancelled touches never edit it.
signal drafting(first: float, last: float)
signal cue_requested(seconds: float)
signal rest_selected(rest: Vector2i)
const START_COLOR := Color("ffd187")
const END_COLOR := Color("83dfb9")
const GRIP := 22.0
const UI := preload("res://pages/song_select/palette.gd")
const RestPicker := preload("res://pages/song_select/practice/rest_picker.gd")
var _edge := -1
var _draft := Vector2(-1, -1)
var _grip := UI.panel(START_COLOR, 5, Color("19191b"), 2)
var _pointer_y := 0.0

func _ready() -> void:
	practice = true
	press_tone = Color("e1e1e5")
	release_tone = END_COLOR
	peak_base = Color("18181a")
	super()

func _has_point(point: Vector2) -> bool:
	# Both halves of the grips remain interactive at the chart boundaries.
	return Rect2(Vector2.ZERO, size).grow_individual(GRIP, 0, GRIP, 0).has_point(point)

func _place_playhead() -> void:
	super()
	playhead.visible = true

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouse or event is InputEventScreenTouch or event is InputEventScreenDrag:
		_pointer_y = event.position.y
	super(event)

func _handle(x: float) -> int:
	if selection.x < 0 or selection.y <= selection.x:
		return -1
	var pixels := selection / duration * size.x
	# When the two horizontal hit areas overlap, use the upper/lower grip.
	if absf(pixels.x - x) <= GRIP and absf(pixels.y - x) <= GRIP:
		return 0 if _pointer_y < size.y * 0.5 else 1
	var edge := 0 if x < (pixels.x + pixels.y) * 0.5 else 1
	return edge if absf(pixels[edge] - x) <= GRIP else -1

func _rest_at(at: float) -> Vector2i:
	var ms := roundi(at * 1000)
	for rest: Vector2i in data.get("rests_ms", []):
		if rest.x > ms or rest.y >= roundi(duration * 1000):
			break
		if ms < rest.y:
			return rest
	return Vector2i.ZERO

func _move(x: float, begin: bool, done: bool, _selecting: bool, cancelled := false) -> void:
	if cancelled or (done and not _drag):
		cancel_scrub()
		return
	_hover = clampf(x / maxf(1, size.x), 0, 1)
	var hit := _handle(x)
	if begin:
		_drag = true
		_anchor = _hover
		_edge = hit
	mouse_default_cursor_shape = CURSOR_HSIZE if (_edge if _drag else hit) >= 0 else CURSOR_CROSS
	var rest := _rest_at(_hover * duration)
	if rest != Vector2i.ZERO and not _drag and hit < 0:
		mouse_default_cursor_shape = CURSOR_POINTING_HAND
	if _drag:
		var at := _hover * duration
		if absf(_hover - _anchor) * size.x >= 3:
			if _edge == 0:
				_draft = Vector2(minf(at, selection.y - 0.001), selection.y)
			elif _edge == 1:
				_draft = Vector2(selection.x, maxf(at, selection.x + 0.001))
			else:
				_draft = Vector2(minf(_anchor, _hover), maxf(_anchor, _hover)) * duration
		else:
			_draft = Vector2(-1, -1)
		drafting.emit(_draft.x, _draft.y)
		if done:
			_drag = false
			_anchor = -1.0
			if _draft.x >= 0:
				region_selected.emit(_draft.x, _draft.y)
			elif rest != Vector2i.ZERO:
				rest_selected.emit(rest)
			else:
				cue_requested.emit(at)
			_draft = Vector2(-1, -1)
			if _touch != -1 or x < 0 or x > size.x:
				_hover = -1
	queue_redraw()

func cancel_scrub() -> void:
	if _drag:
		_draft = Vector2(-1, -1)
		drafting.emit(-1.0, -1.0)
	super()

func _draw() -> void:
	if duration <= 0:
		return
	for i in range(1, 20):
		var x := size.x * i / 20.0
		draw_line(Vector2(x, 0), Vector2(x, size.y), Color(1, 1, 1, 0.12 if i % 5 == 0 else 0.045))
	super()
	var hovered := _rest_at(_hover * duration)
	for rest: Vector2i in data.get("rests_ms", []):
		if rest.y >= roundi(duration * 1000):
			break
		var left := rest.x * size.x / (duration * 1000)
		var width := maxf(2, (rest.y - rest.x) * size.x / (duration * 1000))
		draw_rect(Rect2(left, 0, width, size.y), Color(RestPicker.TONE, 0.32 if rest == hovered else 0.18))
		draw_rect(Rect2(left, 0, width, 4), RestPicker.TONE)
	if _hover >= 0 and not _drag:
		var guide := _hover * size.x
		draw_line(Vector2(guide, 0), Vector2(guide, size.y), Color(1, 1, 1, 0.5), 1.5)
	var span := _visible_selection()
	if span.y <= span.x:
		return
	var font := get_theme_font("strong", "Song")
	for edge: int in 2:
		var x := span[edge] / duration * size.x
		draw_line(Vector2(x, 0), Vector2(x, size.y), START_COLOR if edge == 0 else END_COLOR, 3.0)
	for edge: int in 2:
		var x := span[edge] / duration * size.x
		var y := size.y * (0.27 if edge == 0 else 0.73)
		var active := _edge == edge if _drag else _hover >= 0 and _handle(_hover * size.x) == edge
		var tone := START_COLOR if edge == 0 else END_COLOR
		_grip.bg_color = Color.WHITE if active else tone
		draw_style_box(_grip, Rect2(x - 17, y - 18, 34, 36))
		draw_string(font, Vector2(x - 17, y + 7), "A" if edge == 0 else "B",
			HORIZONTAL_ALIGNMENT_CENTER, 34, 20, UI.INK)

func _visible_selection() -> Vector2:
	return _draft if _draft.x >= 0 else selection
