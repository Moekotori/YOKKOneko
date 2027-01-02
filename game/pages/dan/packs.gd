extends Control
## Only the visible six packs own controls. The shared queue owns transfers,
## including retries and downloads from previous filters.

signal downloads_changed(count: int, opened: bool)
signal browse_changed(open: bool)
signal manual_requested
signal transfer_changed(active: bool)
signal imported(identity: String, set_id: int)
const Row := preload("res://pages/dan/pack_row.tscn")
const PAGE := 6
var _model: Node
var _bridge: Node
var _total := 0
var _first := 0
var _series := ""
var _has_local := false
var _manual := false
var _identity := ""
var _set_id := 0
var _batch := PackedInt32Array()
var _saved := {}

@onready var _shelf_in := preload("res://components/motion/reveal.gd").new($Shelf)

func _ready() -> void:
	for i in PAGE:
		var row := Row.instantiate()
		$Shelf/Rows.add_child(row)
		row.requested.connect(_install)
		row.inspected.connect(_inspect)
	$BmsSongs.manual_requested.connect(manual_requested.emit)
	$BmsSongs.requested.connect(_install)
	$BmsSongs.back.connect(back_from_songs)
	$Shelf/All.toggle_mode = false
	$Shelf/All.pressed.connect(_install_series)
	$Shelf/Previous.pressed.connect(_turn.bind(-1))
	$Shelf/Next.pressed.connect(_turn.bind(1))
	$Transfer.saved.connect(_published)
	$Transfer.jobs_changed.connect(_changed)

func bind(model: Node, bridge: Node, motion: bool) -> void:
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
	$BmsSongs.clear()
	downloads_changed.emit(0, false)
	$Shelf.hide()
	$Transfer.hide()

func browsing() -> bool:
	return $Shelf.visible or $BmsSongs.visible

func _inspect(grade: Dictionary) -> void:
	$Shelf.hide()
	$BmsSongs.present(grade)
	$BmsSongs.update_state($Transfer.states(), _saved)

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
	_first = floori(index / float(PAGE)) * PAGE
	_manual = true
	_display(true)
	browse_changed.emit(true)
	_inspect(_bridge.ReadPacks(index, 1)[0])

func back_from_songs() -> bool:
	if not $BmsSongs.visible:
		return false
	_display(true)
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
	_total = _bridge.FilterPacks(query, keys, series)
	_series = series
	_first = 0
	var bms: bool = _bridge.BmsPacks()
	$Shelf/Title.text = tr("dan.bms_title") + "  ·  %d" % _total if bms else "dan.pack_title"
	$Shelf/Hint.display("dan.bms_hint" if bms else "dan.pack_hint")
	$Shelf/Hint.modulate = Color.WHITE
	_batch = _bridge.MissingSets() if series and not query and _total > 1 else PackedInt32Array()
	$Shelf/All.text = tr("dan.pack_all") % _bridge.MissingPackageCount()
	$Shelf/All.visible = not _batch.is_empty()
	if not _total:
		_manual = false
	_display((_total > 0 and (_manual or not local)) or $Transfer.has_jobs())

func show_problem(message: String) -> void:
	$Shelf/Hint.display(message)
	$Shelf/Hint.modulate = Color("ffcb81")
	_display(true)
	browse_changed.emit(true)

func _display(open: bool) -> void:
	$BmsSongs.clear()
	var showing: bool = open and not $Shelf.visible
	$Shelf.visible = open
	if showing:
		_shelf_in.play()
	downloads_changed.emit(_total if _has_local else 0, open)
	$Transfer.visible = $Transfer.has_jobs()
	if open:
		_page()

func toggle(open: bool) -> void:
	if active():
		downloads_changed.emit(_total, true)
		show_queue()
		return
	_manual = open
	if not _manual:
		$Transfer.clear()
	_display(_manual)
	browse_changed.emit(_manual)

func select_local() -> bool:
	if active():
		show_queue()
		return false
	if browsing() and _has_local:
		_manual = false
		$Transfer.clear()
		_display(false)
	return true

func _turn(step: int) -> void:
	_shelf_in.play(0.52, 0.145)
	_first = clampi(_first + step * PAGE, 0, maxi(0, floori((_total - 1) / float(PAGE)) * PAGE))
	_page()

func _page() -> void:
	var packs: Array = _bridge.ReadPacks(_first, PAGE)
	$Shelf/NoPacks.visible = _total == 0
	for row in $Shelf/Rows.get_children():
		var i := row.get_index()
		row.visible = i < packs.size()
		if row.visible:
			row.present(packs[i], _series)
	for control in [$Shelf/Previous, $Shelf/Page, $Shelf/Next]:
		control.visible = _total > PAGE
	$Shelf/Previous.disabled = _first == 0
	$Shelf/Next.disabled = _first + PAGE >= _total
	$Shelf/Page.text = "%02d    /    %02d" % [1 + floori(_first / float(PAGE)), ceili(_total / float(PAGE))]
	_update_rows($Transfer.states())

func wheel(event: InputEventMouseButton) -> bool:
	if not $Shelf.visible or not $Shelf.get_global_rect().has_point(event.position):
		return false
	if event.button_index not in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
		return false
	_turn(-1 if event.button_index == MOUSE_BUTTON_WHEEL_UP else 1)
	return true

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
	for row in $Shelf/Rows.get_children():
		if row.visible:
			row.update_state(states, _saved)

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
