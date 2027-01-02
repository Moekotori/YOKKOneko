extends Control
## Filtering only changes the visible rows. The preview follows the installed ID.

signal chosen(id: String)

const SkinList := preload("res://pages/skins/skin_list.gd")
@export var compact_sources := false

@onready var list: ItemList = $List
@onready var search: LineEdit = $Search
var active: Dictionary = {}
var empty_hint := "skins.drop"
var _rows: Array[Dictionary] = []
var _items: Array = []
var _keys := 0
var _selected := -1

func _ready() -> void:
	search.text_changed.connect(_filter)
	search.text_submitted.connect(func(_text: String) -> void: _first())
	search.gui_input.connect(_search_key)
	list.gui_input.connect(_list_key)
	list.item_selected.connect(_choose)
	list.item_activated.connect(_choose)

func reset() -> void:
	_rows.clear()
	_items = []
	_keys = 0
	active = {}
	search.text = ""
	_filter("")

func select_id(id: String) -> bool:
	for index in list.item_count:
		if list.get_item_metadata(index).id == id:
			_selected = index
			active = _row(list.get_item_metadata(index), list.get_item_text(index))
			restore_selection()
			return true
	return false

# The HUD layout picker supplies its own ordering and edited markers.
func show_choices(choices: Array[Dictionary]) -> void:
	reset()
	for entry in choices:
		_rows.append(_row(entry.info, entry.title))
	if _rows:
		active = _rows[0]
	_filter("")

func populate(items: Array, keys: int, id: String, clear_search: bool) -> void:
	if not clear_search and keys == _keys and items == _items and select_id(id):
		return
	_items = items
	_keys = keys
	var sources := {}
	for item: Dictionary in items:
		if not compact_sources or item.format != "YOKKO":
			sources[item.format] = true
	_rows.clear()
	active = {}
	var counts := {}
	for item: Dictionary in items:
		if keys > 0 and not keys in item.keys:
			continue
		var prefix := sources.size() > 1 and sources.has(item.format)
		var row := _row(item, SkinList.title_for(item, counts, prefix))
		_rows.append(row)
		if item.id == id:
			active = row
	if active.is_empty():
		# Unsupported layouts and failed previews can still use the drawing fallback.
		# It is never a selectable skin.
		active = _fallback()
	if clear_search:
		search.text = ""
	_filter(search.text)

func _fallback() -> Dictionary:
	var title := tr("skins.default")
	return _row({"id": "", "name": title, "format": "", "author": ""}, title)

func refresh_language() -> void:
	if active.is_empty():
		return
	if active.info.id == "":
		active = _fallback()
	var scroll := list.get_v_scroll_bar()
	var position_before := scroll.value
	_filter(search.text)
	scroll.value = position_before

func _row(item: Dictionary, title: String) -> Dictionary:
	return {"info": item, "title": title, "source": SkinList.source(item),
		"query": (title + " " + item.author + " " + item.format).to_lower()}

func _filter(text: String) -> void:
	var words := text.strip_edges().to_lower().split(" ", false)
	list.clear()
	_selected = -1
	for row in _rows:
		if not _matches(row.query, words):
			continue
		var item: Dictionary = row.info
		var index := list.add_item(row.title)
		list.set_item_metadata(index, item)
		var credit: String = row.source + ("   /   " + item.author if item.author else "")
		list.set_item_tooltip(index, item.name + "   ·   " + credit)
		if item.id == active.info.id:
			_selected = index
	$Search/Count.visible = text.is_empty()
	$Search/Count.text = str(_rows.size())
	$Empty.visible = not _rows.is_empty() and list.item_count == 0
	$Drop.text = empty_hint
	$Drop.visible = not empty_hint.is_empty() and _rows.is_empty() and not active.is_empty() and text.is_empty()
	list.get_v_scroll_bar().value = 0
	restore_selection()

func _matches(query: String, words: PackedStringArray) -> bool:
	for word in words:
		if not word in query:
			return false
	return true

func restore_selection() -> void:
	if _selected >= 0:
		list.select(_selected)
		list.ensure_current_is_visible()
	else:
		list.deselect_all()

func _choose(index: int) -> void:
	if index != _selected:
		chosen.emit(list.get_item_metadata(index).id)

func _list_key(event: InputEvent) -> void:
	if not event is InputEventKey or not event.pressed or event.unicode <= 32:
		return
	if event.is_command_or_control_pressed() or event.alt_pressed or not search.editable:
		return
	list.accept_event()
	search.grab_focus()
	search.text = String.chr(event.unicode)
	search.deselect()
	search.caret_column = search.text.length()
	_filter(search.text)

func _search_key(event: InputEvent) -> void:
	if event.is_action_pressed("ui_down") and not search.has_ime_text():
		search.accept_event()
		_first()

func _first() -> void:
	if list.item_count == 0:
		return
	list.grab_focus()
	if search.text.strip_edges().is_empty():
		restore_selection()
		return
	list.select(0)
	list.ensure_current_is_visible()
	_choose(0)
