extends Control
## Seven visible cards and a spare at each edge. Only crossing a row reads new data.

signal picked(row: int)
signal window_requested(first: int, limit: int)
signal page_changed(page: int)
signal top_changed(first: int)

const PAGE_SIZE := 7
const POOL := PAGE_SIZE + 2
const HEIGHT := 96.0
const PITCH := 108.0

var _scroll := preload("res://components/row_scroll.gd").new()
var _drag := preload("res://pages/song_select/carousel_drag.gd").new()
var _cards: Array[BaseButton] = []
var _motion := true
var _last_top := 0
var _first := -1
var _page := -1
var _top := -1

func build(entry: PackedScene) -> void:
	_scroll.pitch = PITCH
	_drag.dragged.connect(_dragged)
	_drag.released.connect(_settle)
	for i in POOL:
		var item := entry.instantiate()
		add_child(item)
		_cards.append(item)
		item.pressed.connect(_pick.bind(item))
		item.hide()
	set_process(false)

func release() -> void:
	_drag.cancel()
	set_process(false)
	_scroll.seek(0)
	_first = -1
	_page = -1
	_top = -1
	for card in _cards:
		card.hide()
		card.set_jacket(null)

func populate(count: int, row: int, motion: bool) -> void:
	release()
	_motion = motion
	_last_top = maxi(0, count - PAGE_SIZE)
	if count:
		_scroll.seek(mini(row - row % PAGE_SIZE, _last_top))
		_update()

func keyboard_row(selected: int, step: int) -> int:
	# When the selection is offscreen, resume navigation in the visible list.
	var top := roundi(_scroll.target)
	if selected < top or selected >= top + PAGE_SIZE:
		if absi(step) == 1:
			return top if step > 0 else top + PAGE_SIZE - 1
		return top + step
	return selected + step

func reveal(row: int, by_page: bool) -> void:
	_drag.cancel()
	var top := roundi(_scroll.target)
	if by_page:
		top = row - row % PAGE_SIZE
	else:
		top = clampi(top, row - PAGE_SIZE + 1, row)
	_first = -1 # Refresh the highlight even when the visible window stays put.
	_go_to(top)

func turn(direction: int) -> void:
	_drag.cancel()
	_go_to((_page + direction) * PAGE_SIZE)

func _go_to(top: int) -> void:
	_scroll.move_to(clampi(top, 0, _last_top))
	_update()

func wheel(step: float) -> void:
	_drag.cancel()
	_scroll.wheel(step, _last_top + 1)
	_update()

func _input(event: InputEvent) -> void:
	if _first < 0 or not is_visible_in_tree():
		return
	if _scroll.moving() and event.is_pressed() and (event is InputEventScreenTouch or
			(event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT)):
		if get_global_rect().has_point(event.position):
			_scroll.stop()
			_update()
	_drag.handle(event, self, _motion)

func _notification(what: int) -> void:
	if what in [NOTIFICATION_WM_WINDOW_FOCUS_OUT, NOTIFICATION_APPLICATION_FOCUS_OUT,
			NOTIFICATION_APPLICATION_PAUSED, NOTIFICATION_DISABLED] \
			or (what == NOTIFICATION_VISIBILITY_CHANGED and not is_visible_in_tree()):
		_drag.cancel()

func _dragged(pixels: float) -> void:
	_scroll.drag(pixels / get_global_transform().get_scale().y, _last_top + 1)
	_update()

func _settle(flick: int) -> void:
	_scroll.release(flick)
	_update()

func can_activate(card: BaseButton) -> bool:
	return not _drag.suppress_click and card.is_visible_in_tree()

func _pick(card: BaseButton) -> void:
	if can_activate(card):
		picked.emit(card.row)

func _process(delta: float) -> void:
	_scroll.advance(delta)
	_update()

func _update() -> void:
	if not _motion:
		_scroll.snap()
	set_process(_scroll.moving())
	var top := roundi(_scroll.target)
	var page := ceili(float(top) / PAGE_SIZE) if top == _last_top else floori(float(top) / PAGE_SIZE)
	if page != _page:
		_page = page
		page_changed.emit(page)
	var visible_top := roundi(_scroll.cursor)
	if visible_top != _top:
		_top = visible_top
		top_changed.emit(visible_top)
	var first := clampi(visible_top - 1, 0, maxi(0, _last_top - 2))
	if first != _first:
		_first = first
		refresh_window()
		return
	for card in _cards:
		if card.visible:
			card.position.y = (card.row - _scroll.cursor) * PITCH

func refresh_window() -> void:
	if _first >= 0:
		window_requested.emit(_first, POOL)
