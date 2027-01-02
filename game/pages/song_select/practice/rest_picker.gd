extends HBoxContainer
## Only the visible page needs buttons. Times are absolute chart milliseconds.
signal selected(first: float, last: float)
const UI := preload("res://pages/song_select/palette.gd")
const PER_PAGE := 3
const LEAD_MS := 1000
const TONE := Color("bca6e2")
var _rests: Array[Vector2i] = []
var _page := 0
var _active := -1
var _inside := false
var _end_ms := 0

func _ready() -> void:
	$Previous.pressed.connect(_turn.bind(-1))
	$Next.pressed.connect(_turn.bind(1))
	for slot in PER_PAGE:
		var button := Button.new()
		button.custom_minimum_size = Vector2(155, 44)
		button.clip_text = true
		button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		button.toggle_mode = true
		button.theme_type_variation = &"Rest"
		button.pressed.connect(_pick.bind(slot))
		$Times.add_child(button)

func configure(ranges: Array, end_ms: int) -> void:
	_rests.clear()
	for span: Vector2i in ranges:
		if span.x >= 0 and span.y > span.x and span.y < end_ms:
			_rests.append(span)
	_end_ms = end_ms
	_active = -1
	_inside = false
	_page = 0
	visible = not _rests.is_empty()
	_turn(0)

func _turn(delta: int) -> void:
	_page += delta * PER_PAGE
	$Previous.visible = _rests.size() > PER_PAGE
	$Next.visible = $Previous.visible
	$Previous.disabled = _page == 0
	$Next.disabled = _page + PER_PAGE >= _rests.size()
	for slot in PER_PAGE:
		var button: Button = $Times.get_child(slot)
		var index := _page + slot
		button.visible = index < _rests.size()
		if button.visible:
			button.size_flags_horizontal = SIZE_EXPAND_FILL if _rests.size() >= PER_PAGE else SIZE_FILL
			var span := _rests[index]
			button.text = _stamp(span.x) + " – " + _stamp(span.y)
			var section := _section(index)
			button.tooltip_text = UI.clock_ms(section.x) + " – " + UI.clock_ms(section.y)
			button.set_pressed_no_signal(index == _active)

func _stamp(ms: int) -> String:
	return UI.clock_ms(roundi(ms / 100.0) * 100).left(-2)

func _pick(slot: int) -> void:
	_select(_page + slot)

func select_after(rest: Vector2i) -> void:
	var index := _rests.find(rest)
	if index >= 0:
		_select(index)

func _section(index: int) -> Vector2i:
	var rest := _rests[index]
	# Include music for a pickup without bringing back the previous section's notes.
	var stop := _rests[index + 1].x if index + 1 < _rests.size() else _end_ms
	return Vector2i(maxi(rest.x, rest.y - LEAD_MS), stop)

func _select(index: int) -> void:
	var span := _section(index)
	selected.emit(span.x / 1000.0, span.y / 1000.0)

func highlight(first: int, last: int) -> void:
	_active = -1
	_inside = false
	for i in _rests.size():
		if _rests[i].x > first:
			break
		if first >= _rests[i].y:
			continue
		_inside = first < last and last <= _rests[i].y
		if _inside or _section(i) == Vector2i(first, last):
			_active = i
		break
	if _active >= 0 and (_active < _page or _active >= _page + PER_PAGE):
		_page = _active - _active % PER_PAGE
		_turn(0)
		return
	for slot in PER_PAGE:
		$Times.get_child(slot).set_pressed_no_signal(_active == _page + slot)

func inside_rest() -> bool:
	return _inside

func select_following() -> void:
	if _inside:
		_select(_active)
