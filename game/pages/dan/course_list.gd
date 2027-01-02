extends Control
## Filtering and explicit selection are independent of the visible window.

signal search_changed
signal selected(row: int)
signal window_requested(first: int, limit: int)

const UI := preload("res://pages/song_select/palette.gd")
const PAGE_SIZE := preload("res://pages/dan/course_rows.gd").PAGE_SIZE
var motion := true
var _count := 0
var _downloads := 0
var _row := -1

func _ready() -> void:
	$Rows.picked.connect(_pick)
	$Rows.page_changed.connect(_show_page_number)
	$Rows.window_requested.connect(window_requested.emit)
	var search := UI.panel(Color("191b36ed"), 15, Color("c4caff3b"))
	search.content_margin_left = 62
	search.content_margin_right = 196
	for state in ["normal", "read_only"]:
		$Search.add_theme_stylebox_override(state, search)
	var focused := search.duplicate() as StyleBoxFlat
	focused.border_color = UI.PINK
	focused.set_border_width_all(2)
	$Search.add_theme_stylebox_override("focus", focused)
	$Search.text_changed.connect(search_changed.emit.unbind(1))
	$Previous.pressed.connect($Rows.turn.bind(-1))
	$Next.pressed.connect($Rows.turn.bind(1))
	reset()

func reset() -> void:
	set_downloads(false)
	$Search.text = ""
	set_locked(true)
	populate(0, -1)

func download_count(count: int, opened: bool) -> void:
	_downloads = count
	if opened:
		_show_count(true)

func _show_count(open: bool) -> void:
	$Count.text = tr("select.result_count") % _downloads if open else tr("dan.count") % _count

func set_downloads(open: bool) -> void:
	if $Rows.visible == (not open):
		return
	$Rows.visible = not open
	_show_count(open)
	if open:
		$Rows.release()
		$Previous.hide()
		$Next.hide()
		$Page.hide()

func searching() -> bool:
	return $Search.has_focus()

func set_locked(locked: bool) -> void:
	$Search.editable = not locked

func query() -> String:
	return $Search.text.strip_edges()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_show_count(not $Rows.visible)

func populate(count: int, focus: int) -> void:
	_count = count
	_show_count(not $Rows.visible)
	_row = clampi(focus, 0, count - 1) if count else -1
	if not $Rows.visible:
		return
	if not count:
		_show_page_number(0)
	refresh()

func refresh() -> void:
	$Rows.populate(_count, _row, motion)
	if _row >= 0:
		selected.emit(_row)

func show_window(items: Array) -> void:
	$Rows.show_window(items, _row)

func selected_row() -> int:
	return _row

func refresh_window() -> void:
	$Rows.refresh_window()

func show_rating(index: int, rating: Dictionary) -> void:
	$Rows.show_rating(index, rating)

func _show_page_number(page: int) -> void:
	var pages := ceili(float(_count) / PAGE_SIZE)
	$Page.text = "%02d    /    %02d" % [page + 1, pages] if _count else ""
	$Previous.disabled = page <= 0
	$Next.disabled = page + 1 >= pages
	$Previous.visible = pages > 1
	$Next.visible = pages > 1
	$Page.visible = pages > 1

func jacket(index: int, art: Texture2D) -> void:
	$Rows.jacket(index, art)

func release() -> void:
	$Rows.release()

func _pick(row: int) -> void:
	$Search.release_focus()
	if row == _row:
		selected.emit(row)
		return
	_choose(row, false)

func _choose(row: int, by_page: bool) -> void:
	if row != _row:
		_row = row
		$Rows.reveal(_row, by_page)
		selected.emit(_row)

func _move(step: int) -> void:
	if _count:
		_choose(clampi($Rows.keyboard_row(_row, step), 0, _count - 1), absi(step) == PAGE_SIZE)

func wheel(event: InputEventMouseButton) -> bool:
	if not $Rows.visible or not get_global_rect().has_point(event.position):
		return false
	if event.button_index not in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
		return false
	if _count:
		var step := 1.0 if event.button_index == MOUSE_BUTTON_WHEEL_DOWN else -1.0
		$Rows.wheel(step * (event.factor if event.factor > 0 else 1.0))
	return true

func handle(event: InputEventKey) -> bool:
	if event.is_command_or_control_pressed() and event.keycode == KEY_F:
		$Search.grab_focus()
		$Search.select_all()
	elif $Search.has_focus():
		if event.keycode not in [KEY_ESCAPE, KEY_ENTER, KEY_KP_ENTER] or $Search.has_ime_text():
			return false
		$Search.release_focus()
	elif not $Rows.visible:
		return false
	elif event.keycode in [KEY_UP, KEY_DOWN]:
		_move(1 if event.keycode == KEY_DOWN else -1)
	elif event.keycode in [KEY_PAGEUP, KEY_PAGEDOWN]:
		_move(PAGE_SIZE if event.keycode == KEY_PAGEDOWN else -PAGE_SIZE)
	else:
		return false
	return true

