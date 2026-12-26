extends RefCounted
## Each layer remembers its own search, key filter and focus when switching lists.
signal filter_requested(group: int, chart: int)

const PACKS := 3
const KEEP_FOCUS := -2
var _query: LineEdit
var shelf := 0
var pack := -1
var pack_name := ""
var pack_kind := 0
var _pack_query := ""
var _pack_keys := 0
var _pack_focus := -1
var _return_song := Vector2i(-1, -1)
var _return_search := ""
var _return_keys := 0
var return_shelf := 0
var _from_packs := false
var mode := 0
var order := 0
var _updating := false

func bind(search: LineEdit) -> void:
	_query = search

func begin_scan(path: String) -> void:
	_updating = path == "@update"
	var single_chart := path.get_extension().to_lower() in ["osu", "osb", "qua", "mc", "sm", "ssc", "bms", "bme", "bml", "bmson"]
	_from_packs = (shelf == PACKS and not single_chart and path != "@downloads") or path.get_file().to_lower() == "collection.db"
	pack = -1
	pack_name = ""
	pack_kind = 0
	_pack_focus = -1
	_pack_query = ""
	_pack_keys = 0
	_return_song = Vector2i(-1, -1)
	_return_search = ""
	_return_keys = 0
	return_shelf = 0

func finish_scan() -> void:
	if not _updating:
		_query.clear()
		mode = 0
		shelf = PACKS if _from_packs else 0
	_updating = false

func unfiltered_packs() -> bool:
	return browsing() and not pack_kind and not mode and not _query.text

func reset() -> void:
	_query.clear()
	mode = 0
	if browsing():
		pack_kind = 0
	elif pack < 0:
		shelf = 0
	filter_requested.emit(KEEP_FOCUS, -1)

func switch_shelf(index: int, group: int, chart: int) -> void:
	if index == shelf:
		if pack >= 0:
			close_pack()
		return
	var changed_layer := shelf == PACKS or index == PACKS
	if index == PACKS:
		_return_song = Vector2i(group, chart)
		_return_search = _query.text
		_return_keys = mode
		return_shelf = shelf
	elif browsing():
		_pack_focus = group if group >= 0 else _pack_focus
		_pack_query = _query.text
		_pack_keys = mode
	pack = -1
	pack_name = ""
	shelf = index
	if changed_layer:
		_query.text = _pack_query if index == PACKS else _return_search
		mode = _pack_keys if index == PACKS else _return_keys
		_query.release_focus()
		filter_requested.emit(_pack_focus if index == PACKS else _return_song.x, _return_song.y)
	else:
		filter_requested.emit(KEEP_FOCUS, -1)

func browsing() -> bool:
	return shelf == PACKS and pack < 0

func open_pack(current: Dictionary) -> void:
	pack = current.id
	pack_name = current.title
	_pack_focus = pack
	_pack_query = _query.text
	_pack_keys = mode
	_query.release_focus()
	_query.clear()

func close_pack() -> void:
	if pack < 0:
		return
	pack = -1
	pack_name = ""
	_query.release_focus()
	_query.text = _pack_query
	mode = _pack_keys
	filter_requested.emit(_pack_focus, -1)

func set_keys(keys: int) -> void:
	mode = keys
	filter_requested.emit(KEEP_FOCUS, -1)

func set_sort(value: int) -> void:
	if browsing():
		pack_kind = value
	else:
		order = value
	filter_requested.emit(KEEP_FOCUS, -1)
