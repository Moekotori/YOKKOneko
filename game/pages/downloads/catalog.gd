extends VBoxContainer

signal switched(game: String)
signal reset_requested
signal edit_requested
signal page_turning
signal inspect(index: int, data: Dictionary, texture: Texture2D)
signal art_changed(index: int, texture: Texture2D)
signal header_changed(texture: Texture2D)
signal download(index: int)
signal visit(index: int)
const Sample := preload("res://pages/downloads/sample.gd")
const Style := preload("res://pages/downloads/style.gd")
var _model: Node
var _keyword := ""
var _game := "OsuMania"
var _motion := true
var _locked := false
var _waiting := false
var _filtered := false
var _page := 0
var _offsets: Array[int] = [0]
var _next := -1
var _items: Array = []
var _jobs: Dictionary = {}
@onready var mirror_picker := %Mirrors
@onready var _empty_in := preload("res://components/motion/reveal.gd").new($Empty)

func _ready() -> void:
	$Empty.retry.connect(_retry)
	$Empty.next.connect(turn.bind(1))
	$Empty.edit.connect(edit_requested.emit)
	$Empty.reset.connect(reset_requested.emit)
	%Density.changed.connect(%List.set_compact)
	%List.inspect.connect(_inspect)
	%List.download.connect(download.emit)
	%List.visit.connect(visit.emit)
	$Delay.timeout.connect(_request)
	%Prev.pressed.connect(turn.bind(-1))
	%Next.pressed.connect(turn.bind(1))
	%Prev.draw.connect(Style.chevron.bind(%Prev, -1))
	%Next.draw.connect(Style.chevron.bind(%Next, 1))

func bind(model: Node) -> void:
	_unbind()
	_model = model
	_model.Results.connect(_results)
	_model.ThumbnailReady.connect(_thumbnail)

func _unbind() -> void:
	if is_instance_valid(_model):
		_model.Results.disconnect(_results)
		_model.ThumbnailReady.disconnect(_thumbnail)
		_model.ClearSearch(true)
	_model = null

func _exit_tree() -> void:
	_unbind()

func set_motion(enabled: bool) -> void:
	_motion = enabled
	%Prev.motion = enabled
	%Next.motion = enabled

func query(game: String, keyword: String, problem: String, delay: float, filtered := false) -> void:
	$Delay.stop()
	if _model:
		_model.ClearSearch(false)
	if _game != game:
		_reset_cards()
	_game = game
	_filtered = filtered
	_keyword = keyword
	_offsets = [0]
	_page = 0
	_next = -1
	if game == "Malody" and keyword.is_empty():
		_results([], -1, "malody_link")
		return
	if problem:
		_results([], -1, problem)
		return
	_pending()
	if _model and delay > 0:
		$Delay.start(delay)
	else:
		_request()

func turn(step: int) -> void:
	if _waiting or _locked or (_page == 0 and step < 0) or (_next < 0 and step > 0):
		return
	page_turning.emit()
	if step > 0:
		_offsets.resize(_page + 1)
		_offsets.append(_next)
	_page += step
	_pending()
	_request()

func _pending() -> void:
	_waiting = true
	if not %List.visible:
		$Empty.present("loading", false, false)
	%List.modulate.a = 0.74
	_controls()

func _retry() -> void:
	if not _waiting and not _locked:
		_pending()
		_request()

func _request() -> void:
	if _model:
		_model.Search(_game, _keyword, _offsets[_page])
	else:
		_results(Sample.rows(_game, _keyword), -1, "")

func _results(rows: Array, next: int, problem: String) -> void:
	if not is_visible_in_tree():
		return
	_waiting = false
	if not rows.is_empty() and rows[0].get("game", _game) != _game:
		_game = rows[0].game
		switched.emit(_game)
	_next = next
	_items = rows
	$Empty.visible = rows.is_empty()
	if rows.is_empty():
		$Empty.present(problem, next >= 0, _filtered)
		if _motion:
			_empty_in.play()
	%List.visible = not rows.is_empty()
	%List.modulate.a = 1.0
	%List.present(rows, _motion)
	show_jobs(_jobs)
	header_changed.emit(%List.art(0) if rows else null)
	_controls()

func _inspect(index: int) -> void:
	if not _waiting and not _locked and index < _items.size():
		inspect.emit(index, _items[index], %List.art(index))

func neighbours(current := -1) -> Array[Dictionary]:
	var entries: Array[Dictionary] = []
	for i in _items.size():
		if i == current or %List.available(i):
			entries.append({"slot": i, "title": _items[i].title, "tag": _items[i].get("tag", ""), "art": %List.art(i)})
	return entries

func inspect_neighbour(slot: int) -> void:
	if _locked and not _waiting and slot >= 0 and slot < _items.size() and %List.available(slot):
		inspect.emit(slot, _items[slot], %List.art(slot))

func _thumbnail(index: int, texture: Texture2D) -> void:
	if _waiting:
		return
	if index < _items.size():
		%List.set_art(index, texture)
		if index == 0:
			header_changed.emit(texture)
	art_changed.emit(index, texture)

func lock(busy: bool) -> void:
	_locked = busy
	_controls()

func _controls() -> void:
	%Pager.visible = %List.visible if _waiting else _page > 0 or _next >= 0
	%Mirrors.visible = _game == "OsuMania" and (_items.is_empty() or _items[0].get("mirrored", false))
	%Mirrors.disabled = _locked
	%Summary.visible = %List.visible and not _waiting
	%Density.visible = %List.visible
	$Toolbar.visible = %Pager.visible or %Mirrors.visible or %Summary.visible
	_summary()
	%Prev.visible = not _waiting
	%Next.visible = not _waiting
	%Prev.disabled = _waiting or _locked or _page == 0
	%Next.disabled = _waiting or _locked or _next < 0
	%Number.text = "download.loading" if _waiting else str(_page + 1)
	%List.lock(_waiting or _locked)

func focus_card(index: int) -> void:
	if index >= 0 and index < _items.size():
		if %List.available(index):
			%List.focus_card(index)
			return
		for step in _items.size():
			var next := (index + 1 + step) % _items.size()
			if %List.available(next):
				%List.focus_card(next)
				return
		if _next >= 0:
			%Next.grab_focus()
		elif %Recover.is_visible_in_tree():
			%Recover.grab_focus()

func show_jobs(states: Dictionary) -> void:
	_jobs = states
	for i in _items.size():
		%List.show_job(i, states.get(_items[i].key, ""), not states.is_empty())

func saved(key: String, hide_installed: bool) -> void:
	if _waiting or _items.is_empty():
		return
	for i in _items.size():
		if _items[i].key == key:
			_items[i].installed = true
			%List.saved(i, hide_installed)
	if hide_installed and _items.all(func(row: Dictionary) -> bool: return row.installed):
		%List.hide()
		$Empty.present("", _next >= 0, true)
		_controls()
	else:
		_summary()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_summary()

func _summary() -> void:
	%Number.accessibility_name = "download.loading" if _waiting else tr("download.page") % (_page + 1)
	if not %Summary.visible:
		return
	var count := 0
	for index in _items.size():
		if %List.available(index):
			count += 1
	var label := "download.recent" if _keyword.is_empty() and _game == "OsuMania" else "download.results"
	if _game == "OsuPacks" and _keyword.is_empty():
		label = "download.latest_packs"
	%Summary.get_node("Heading").text = label
	%Summary.get_node("Count").text = tr("download.count") % count

func _reset_cards() -> void:
	header_changed.emit(null)
	%List.hide()
	_items = []
	%List.clear()

func clear() -> void:
	$Delay.stop()
	if _model:
		_model.ClearSearch(true)
	_waiting = false
	_keyword = ""
	_reset_cards()
