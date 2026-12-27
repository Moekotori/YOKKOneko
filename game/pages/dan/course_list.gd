extends Control
## Keep exactly one page of buttons alive even for large mounted libraries.

signal filter_changed(query: String, keys: int, series: String)
signal selected(row: int, page_start: int, page_size: int)

const Entry := preload("res://pages/song_select/song_card.tscn")
const Filter := preload("res://pages/song_select/filter_button.gd")
const UI := preload("res://pages/song_select/palette.gd")
const PAGE_SIZE := 7
var motion := true
var _count := 0
var _row := -1
var _keys := 0
var _series := PackedStringArray()
@onready var _menu: OptionButton = $Filters/Series
@onready var _buttons := [$Filters/All, $Filters/Four, $Filters/Seven]

func _ready() -> void:
	for i in PAGE_SIZE:
		var item := Entry.instantiate()
		$Rows.add_child(item)
		item.pressed.connect(_pick.bind(i))
		item.hide()
	for i in _buttons.size():
		var button: Button = _buttons[i]
		button.add_theme_font_override("font", get_theme_font("strong", "Song"))
		button.add_theme_color_override("font_color", UI.MUTED)
		button.add_theme_color_override("font_pressed_color", UI.PINK)
		button.add_theme_color_override("font_hover_pressed_color", UI.PINK)
		button.pressed.connect(_by_width.bind([0, 4, 7][i]))
	var popup := _menu.get_popup()
	popup.max_size = Vector2i(800, 650)
	popup.add_theme_constant_override("v_separation", 20)
	popup.add_theme_stylebox_override("panel", UI.panel(Color("202238"), 7, Color("ffffff1e")))
	_menu.item_selected.connect(_filter.unbind(1))
	var search := Filter.face(Filter.SURFACE)
	search.content_margin_left = 29
	search.content_margin_right = 22
	search.content_margin_bottom = 19
	for state in ["normal", "read_only", "focus"]:
		$Search.add_theme_stylebox_override(state, search)
	$Search.text_changed.connect(_filter.unbind(1))
	$Previous.pressed.connect(_move.bind(-PAGE_SIZE))
	$Next.pressed.connect(_move.bind(PAGE_SIZE))
	reset()

func reset() -> void:
	_series.clear()
	_keys = 0
	$Filters/All.button_pressed = true
	_menu.clear()
	_menu.add_item("dan.series")
	$Search.text = ""
	$Search.editable = false
	for item in $Filters.get_children():
		item.disabled = true
	populate(0, -1)

func enable(series: PackedStringArray) -> void:
	_series = series
	for name_text in series:
		_menu.add_item(name_text.left(55))
		_menu.get_popup().set_item_tooltip(_menu.item_count - 1, name_text)
	$Search.editable = true
	for item in $Filters.get_children():
		item.disabled = false

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		$Count.text = tr("dan.count") % _count

func drop_down_open() -> bool:
	return _menu.get_popup().visible

func _by_width(keys: int) -> void:
	_keys = keys
	_filter()

func _filter() -> void:
	var series := _series[_menu.selected - 1] if _menu.selected > 0 else ""
	filter_changed.emit($Search.text.strip_edges(), _keys, series)

func populate(count: int, focus: int) -> void:
	_count = count
	$Count.text = tr("dan.count") % count
	$Search/Icon.visible = $Search.text.is_empty()
	_row = clampi(focus, 0, count - 1) if count else -1
	if count:
		refresh()
	else:
		show_page([])

func refresh() -> void:
	if _row >= 0:
		selected.emit(_row, _row - _row % PAGE_SIZE, PAGE_SIZE)

func show_page(items: Array) -> void:
	for i in PAGE_SIZE:
		var item := $Rows.get_child(i)
		item.visible = i < items.size()
		if item.visible:
			var data: Dictionary = items[i]
			var fresh: bool = item.chart != data.index
			item.configure(data.row, _card(data), data.row == _row, data.art, motion, false)
			item.place(Vector2(0, i * 108), 96.0, 1.0, fresh, data.row - _row, false)
		else:
			item.set_jacket(null)
	var page := floori(float(_row) / PAGE_SIZE)
	var pages := ceili(float(_count) / PAGE_SIZE)
	$Page.text = "%02d    /    %02d" % [page + 1, pages] if _count else ""
	$Previous.disabled = page <= 0
	$Next.disabled = page + 1 >= pages
	$Previous.visible = pages > 1
	$Next.visible = pages > 1
	$Page.visible = pages > 1

func _card(data: Dictionary) -> Dictionary:
	var title: String = data.rank if data.series == data.rank else data.series + "  ·  " + data.rank
	var sub := PackedStringArray(["%dK" % data.keys, UI.clock(data.duration / 1000.0)])
	if data.required > 1:
		sub.append(tr("dan.progress") % [data.count, data.required])
	elif data.count:
		sub.append(tr("dan.verdict." + data.status))
	var edition: String = data.edition.trim_prefix("%dK " % data.keys).trim_prefix("Dan ~ REFORM ~ ")
	if edition and edition != data.series and edition != data.rank and not edition.contains(data.rank):
		sub.append(edition)
	return {"id": data.index, "index": data.index, "title": title, "artist": "   ·   ".join(sub), "count": 0}

func jacket(index: int, art: Texture2D) -> void:
	for item in $Rows.get_children():
		if item.visible and item.chart == index:
			item.set_jacket(art)

func release() -> void:
	for item in $Rows.get_children():
		item.hide()
		item.set_jacket(null)

func _pick(slot: int) -> void:
	$Search.release_focus()
	_move(slot - _row % PAGE_SIZE)

func _move(step: int) -> void:
	if _count == 0:
		return
	var dest := clampi(_row + step, 0, _count - 1)
	if dest != _row:
		_row = dest
		refresh()

func wheel(event: InputEventMouseButton) -> bool:
	if not Rect2(Vector2.ZERO, size).has_point(get_local_mouse_position()):
		return false
	if event.button_index not in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
		return false
	_move(1 if event.button_index == MOUSE_BUTTON_WHEEL_DOWN else -1)
	return true

func handle(event: InputEventKey) -> bool:
	if event.is_command_or_control_pressed() and event.keycode == KEY_F:
		$Search.grab_focus()
		$Search.select_all()
	elif $Search.has_focus():
		if event.keycode not in [KEY_ESCAPE, KEY_ENTER, KEY_KP_ENTER] or $Search.has_ime_text():
			return false
		$Search.release_focus()
	elif event.keycode in [KEY_UP, KEY_DOWN]:
		_move(1 if event.keycode == KEY_DOWN else -1)
	elif event.keycode in [KEY_PAGEUP, KEY_PAGEDOWN]:
		_move(PAGE_SIZE if event.keycode == KEY_PAGEDOWN else -PAGE_SIZE)
	else:
		return false
	return true

