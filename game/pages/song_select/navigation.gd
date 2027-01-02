extends RefCounted
## Each layer remembers its own search, key filter and focus when switching lists.
signal filter_requested(group: int, chart: int)

const COLLECTIONS := 3
const KEEP_FOCUS := -2
# The last tick is an open upper bound. The first 100 span 10 stars or 50 MSD.
const ALL_STARS := Vector2i(0, 101)
const Difficulty := preload("res://themes/difficulty_colors.gd")
const Tuning := preload("res://app/play_tuning.gd")
const FORMATS := ["", "osu!mania", "SV", "BMS", "BMSON", "Malody", "Quaver", "Etterna", "PMS", "DJMAX", "O2Jam"]
var star_limits := ALL_STARS
var _rating_system := Tuning.MANIA
var star_step: float:
	get: return 0.1 * Difficulty.MSD_PER_STAR if _rating_system == Tuning.ETTERNA else 0.1
var chart_format := 0
var scratch := 0
var _query: LineEdit
var _flags := preload("res://bridge/ChartFilterTerms.cs").new()
var _required := {}
var grouping := COLLECTIONS
var shelf := 0
var pack := -1
var pack_name := "":
	get:
		return tr(_pack_title_key) if pack >= 0 and _pack_title_key else pack_name
var _pack_title_key := ""
var _pack_query := ""
var _pack_keys := 0
var _pack_focus := -1
var _return_song := Vector2i(-1, -1)
var _return_search := ""
var _return_keys := 0
var return_shelf := 0
var _open_collections := false
var mode := 0
var order := 0
var _updating := false

func bind(search: LineEdit) -> void:
	_query = search

func set_rating_system(system: int) -> void:
	if _rating_system == system:
		return
	# Sunny and osu!mania share a slider scale, but a range belongs to one algorithm.
	_rating_system = system
	star_limits = ALL_STARS

func begin_scan(path: String) -> void:
	_updating = path == "@update"
	_open_collections = path.get_file().to_lower() == "collection.db"
	pack = -1
	pack_name = ""
	_pack_focus = -1
	if _updating:
		return
	_pack_query = ""
	_pack_keys = 0
	_return_song = Vector2i(-1, -1)
	_return_search = ""
	_return_keys = 0
	return_shelf = 0

func finish_scan() -> void:
	if not _updating:
		grouping = COLLECTIONS
		star_limits = ALL_STARS
		chart_format = 0
		scratch = 0
		_required.clear()
		_query.clear()
		mode = 0
		shelf = COLLECTIONS if _open_collections else 0
	_updating = false

func unfiltered_collections() -> bool:
	return browsing() and not mode and not chart_format and not scratch and not _query.text \
			and _required.is_empty() and star_limits == ALL_STARS

func search_text() -> String:
	# Prefix these terms so even an unfinished quoted title cannot swallow the range.
	var terms := ""
	if sv_only():
		terms = "sv=yes "
	elif chart_format:
		terms = "format=%s " % FORMATS[chart_format]
	if scratch:
		terms += "scratch=yes " if scratch == 1 else "scratch=no "
	for field: String in _required:
		terms += field + "=yes "
	if star_limits.x > 0:
		terms += "sr>=%.1f " % (star_limits.x * star_step)
	if star_limits.y < ALL_STARS.y:
		terms += "sr<=%.1f " % (star_limits.y * star_step)
	return terms + _query.text

func reset() -> void:
	_query.clear()
	star_limits = ALL_STARS
	chart_format = 0
	scratch = 0
	_required.clear()
	mode = 0
	if shelf != COLLECTIONS:
		shelf = 0
	filter_requested.emit(KEEP_FOCUS, -1)

func group_by(value: int, group: int, chart: int) -> void:
	if value == 0:
		if shelf == COLLECTIONS:
			switch_shelf(return_shelf, group, chart)
		return
	if grouping != value:
		grouping = value
		_pack_query = ""
		_pack_keys = mode
		_pack_focus = -1
		if shelf == COLLECTIONS:
			pack = -1
			pack_name = ""
			_query.clear()
			filter_requested.emit(-1, -1)
			return
	switch_shelf(COLLECTIONS, group, chart)

func switch_shelf(index: int, group: int, chart: int) -> void:
	if index == shelf:
		if pack >= 0:
			close_pack()
		return
	var changed_layer := shelf == COLLECTIONS or index == COLLECTIONS
	if index == COLLECTIONS:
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
		_query.text = _pack_query if index == COLLECTIONS else _return_search
		mode = _pack_keys if index == COLLECTIONS else _return_keys
		_query.release_focus()
		filter_requested.emit(_pack_focus if index == COLLECTIONS else _return_song.x, _return_song.y)
	else:
		filter_requested.emit(KEEP_FOCUS, -1)

func browsing() -> bool:
	return shelf == COLLECTIONS and pack < 0

func open_pack(current: Dictionary) -> void:
	if browsing():
		_pack_query = _query.text
		_pack_keys = mode
	pack = current.id
	pack_name = current.title
	_pack_title_key = current.get("title_key", "")
	_pack_focus = pack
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

func set_format(value: int) -> void:
	chart_format = value
	if sv_only():
		_required.erase("sv")
		if _flags.Read(_query.text).has("sv"):
			_query.text = _flags.Edit(_query.text, "sv", -1)
	if not supports_scratch():
		scratch = 0
	filter_requested.emit(KEEP_FOCUS, -1)

func sv_only() -> bool:
	return FORMATS[chart_format] == "SV"

func chart_filters() -> Dictionary:
	var flags: Dictionary = _flags.Read(_query.text)
	flags.merge(_required)
	if sv_only():
		flags.sv = 1
	return flags

func reconcile_filters() -> void:
	# A manually typed condition replaces the same toolbar selection.
	if _query.text.is_empty() or (_required.is_empty() and not sv_only()):
		return
	for field: String in _flags.Read(_query.text):
		_required.erase(field)
		if field == "sv" and sv_only():
			chart_format = 0

func set_chart_filter(field: String, state: int) -> void:
	if sv_only() and field in ["sv", ""]:
		chart_format = 0
	var typed: Dictionary = _flags.Read(_query.text)
	if field.is_empty():
		_required.clear()
		if not typed.is_empty():
			_query.text = _flags.Clear(_query.text)
	else:
		_required.erase(field)
		if state == 1:
			_required[field] = 1
		if state == 0 or typed.has(field):
			_query.text = _flags.Edit(_query.text, field, 0 if state == 0 else -1)
	_query.release_focus()
	filter_requested.emit(KEEP_FOCUS, -1)

func supports_scratch() -> bool:
	return FORMATS[chart_format] in ["BMS", "BMSON"]

func set_scratch(value: int) -> void:
	if not supports_scratch():
		return
	scratch = value
	filter_requested.emit(KEEP_FOCUS, -1)

func set_sort(value: int) -> void:
	if browsing():
		return
	order = value
	filter_requested.emit(KEEP_FOCUS, -1)
