extends Control
## The queue outlives the visible cards and the current catalog filter.

signal downloads_changed(count: int, opened: bool)
signal browse_changed(open: bool)
signal illustration_changed(art: Texture2D)
signal manual_requested
signal transfer_changed(active: bool)
signal imported(identity: String, set_id: int)
const AVAILABILITY := ["", "direct", "partial", "manual"]
@onready var _rows := $Shelf/Rows
@onready var _filter: OptionButton = $Shelf/Availability
var _model: Node
var _bridge: Node
var _total := 0
var _query := ""
var _keys := 0
var _motion := true
var _problem := false
var _series := ""
var _has_local := false
var _manual := false
var _identity := ""
var _set_id := 0
var _batch := PackedInt32Array()
var _saved := {}

func _ready() -> void:
	for key in ["dan.filter_all", "dan.filter_direct", "dan.filter_partial", "dan.filter_manual"]:
		_filter.add_item(key)
	_filter.item_selected.connect(_refilter)
	_rows.requested.connect(_install)
	_rows.selected.connect(_select)
	_rows.window_requested.connect(_read_window)
	_rows.top_changed.connect(_position)
	$Shelf/Bar.value_changed.connect(_rows.seek)
	$Detail.requested.connect(_install)
	$BmsSongs.manual_requested.connect(manual_requested.emit)
	$BmsSongs.requested.connect(_install)
	$Shelf/All.pressed.connect(_install_series)
	$Transfer.saved.connect(_published)
	$Transfer.jobs_changed.connect(_changed)

func bind(model: Node, bridge: Node, motion: bool) -> void:
	_motion = motion
	_model = model
	_bridge = bridge
	$Transfer.bind(model)
	$Transfer.motion = motion

func release() -> void:
	if _model:
		$Transfer.clear()
		$Transfer.unbind()
	_model = null
	_bridge = null
	_identity = ""
	_saved.clear()
	_manual = false
	reset()

func reset() -> void:
	_filter.get_popup().hide()
	_filter.select(0)
	_rows.release()
	$Detail.hide()
	$BmsSongs.clear()
	downloads_changed.emit(0, false)
	$Shelf.hide()
	$Transfer.hide()

func browsing() -> bool:
	return $Shelf.visible

func _read_window(first: int, limit: int) -> void:
	_rows.show_window(first, _bridge.ReadPacks(first, limit), _series)
	_rows.update_state($Transfer.states(), _saved)

func _position(first: int) -> void:
	$Shelf/Bar.set_value_no_signal(first)
	$Shelf/Position.text = "%d – %d    /    %d" % [first + 1, mini(first + _rows.PAGE_SIZE, _total), _total]

func _select(index: int) -> void:
	$BmsSongs.clear()
	$Detail.hide()
	const Art := preload("res://pages/dan/artwork.gd")
	if index < 0:
		illustration_changed.emit(Art.WALL)
		return
	var pack: Dictionary = _bridge.ReadPacks(index, 1)[0]
	illustration_changed.emit(Art.package_art(pack))
	if not _problem:
		$Shelf/Hint.display("dan.bms_sources" if pack.has("stages") else "dan.pack_hint")
	if pack.has("stages"):
		$BmsSongs.present(pack)
	else:
		$Detail.present(pack, _bridge.ReadPackMaps(pack.id))
	_update_rows($Transfer.states())

func inspecting() -> int:
	return $BmsSongs.inspected_id()

func restore_import(id: int, local: bool) -> void:
	if not _bridge or not (local or id):
		return
	if local or _bridge.HasCourses(id):
		if browsing() and select_local():
			browse_changed.emit(false)
		return
	var index: int = _bridge.MissingGradePosition(id)
	if index < 0:
		return
	_manual = true
	_display(true, index)
	browse_changed.emit(true)

func back_to_local() -> bool:
	if not browsing() or not _has_local or active():
		return false
	toggle(false)
	return true

func active() -> bool:
	return $Transfer.active()

func queue_open() -> bool:
	return $Transfer.queue_visible()

func show_queue() -> void:
	$Transfer.show_queue()

func filter(query: String, keys: int, series: String, local: bool) -> void:
	if not _model:
		return
	_has_local = local
	_query = query
	_keys = keys
	_series = series
	_refresh_filter()
	_display(_manual or (not local and (_total > 0 or browsing())) or $Transfer.has_jobs())

func _refilter(_index: int) -> void:
	_manual = true
	_refresh_filter()
	_display(true)

func _refresh_filter() -> void:
	_total = _bridge.FilterPacks(_query, _keys, _series, AVAILABILITY[_filter.selected])
	_problem = false
	$Shelf/Hint.display("")
	$Shelf/Hint.modulate = Color.WHITE
	_batch = _bridge.MissingSets()
	$Shelf/All.present(tr("dan.pack_all") % _bridge.MissingPackageCount())
	$Shelf/All.visible = not _batch.is_empty()

func show_problem(message: String) -> void:
	_problem = true
	$Shelf/Hint.display(message)
	$Shelf/Hint.modulate = Color("ffcb81")
	_display(true)
	browse_changed.emit(true)

func _display(open: bool, focus := 0) -> void:
	$Shelf.visible = open
	downloads_changed.emit(_total, open)
	$Transfer.visible = $Transfer.has_jobs()
	if open:
		$Shelf/NoPacks.visible = _total == 0
		$Shelf/Position.visible = _total > 0
		$Shelf/Bar.visible = _total > _rows.PAGE_SIZE
		$Shelf/Bar.set_block_signals(true)
		$Shelf/Bar.max_value = _total
		$Shelf/Bar.page = mini(_total, _rows.PAGE_SIZE)
		$Shelf/Bar.set_block_signals(false)
		_rows.load_list(_total, focus, _motion)
	else:
		_rows.release()
		$BmsSongs.clear()
		$Detail.hide()

func toggle(open: bool) -> void:
	if active():
		downloads_changed.emit(_total, true)
		show_queue()
		return
	_manual = open
	if not open:
		$Transfer.clear()
		_filter.select(0)
		_refresh_filter()
	_display(open)
	browse_changed.emit(open)

func select_local() -> bool:
	if active():
		show_queue()
		return false
	if browsing() and _has_local:
		_manual = false
		$Transfer.clear()
		_display(false)
	return true

func pan(event: InputEventPanGesture) -> bool:
	if not browsing() or not _total or not _rows.get_global_rect().has_point(event.position):
		return false
	_rows.wheel(event.delta.y * 0.25)
	return true

func wheel(event: InputEventMouseButton) -> bool:
	if not browsing() or not _rows.get_global_rect().has_point(event.position):
		return false
	if event.button_index not in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
		return false
	if _total:
		var direction := 1 if event.button_index == MOUSE_BUTTON_WHEEL_DOWN else -1
		_rows.wheel(direction * (event.factor if event.factor > 0 else 1.0))
	return true

func handle(event: InputEventKey) -> bool:
	return browsing() and _rows.handle(event)

func filter_open() -> bool:
	return _filter.get_popup().visible

func _install_series() -> void:
	if _bridge.BmsPacks():
		_install(0)
		return
	for id in _batch:
		if not _install(id):
			break

func _install(id: int, slot := -1) -> bool:
	var queued: bool = _model.InstallBmsGrade(_bridge, id, slot) if id <= 0 else _model.InstallDan(id)
	if not queued:
		$Transfer.show_queue(true)
		return false
	return true

func _published(key: String, identity: String, _visit: bool) -> void:
	_identity = identity
	_set_id = _bridge.PackForKey(key)
	_saved[key] = true

func _update_rows(states: Dictionary) -> void:
	$Shelf/All.disabled = active()
	$BmsSongs.update_state(states, _saved)
	$Detail.update_state(states, _saved)
	_rows.update_state(states, _saved)

func _changed(states: Dictionary) -> void:
	transfer_changed.emit(active())
	_update_rows(states)
	# Publish a single replacement snapshot at the end of the batch, including
	# partial success followed by cancellation or a failed mirror.
	if not active() and _identity:
		var identity := _identity
		_identity = ""
		_saved.clear()
		_manual = false
		imported.emit(identity, _set_id)
