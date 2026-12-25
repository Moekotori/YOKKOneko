extends RefCounted
## Keep scan and filter callbacks in order, including synchronous preview results.
signal scan_started
signal source_ready(builtin: bool, group: int, chart: int)
signal status_changed(message: String)
signal listed(count: int, selected: int, level: int)
signal replay_requested(path: String)

const Navigation := preload("res://pages/song_select/navigation.gd")
const DEMOS := "res://assets/audio"
var managed := false
var loading := false
var filtering := false
var _catalog: Node
var _navigation: Navigation
var _debounce: Timer
var _pending_replay := ""
var _target_chart := -1
var _demo_source := false

func bind(catalog: Node, navigation: Navigation, debounce: Timer) -> void:
	_catalog = catalog
	_navigation = navigation
	_debounce = debounce
	managed = _catalog.has_method("LibraryChanged")
	_catalog.Scanned.connect(_scanned)
	_catalog.Listed.connect(_listed)

func start(source: String) -> void:
	if source and _is_replay(source):
		_pending_replay = source
		source = ""
	scan(source if not source.is_empty() else ("@restore" if managed else DEMOS))

func poll() -> void:
	_catalog.StoreFocus()
	var error: String = _catalog.SaveError()
	if error:
		status_changed.emit(error)
	if _navigation.pack < 0 and _catalog.LibraryChanged():
		scan("@update")

func _is_replay(path: String) -> bool:
	return _catalog.has_method("IsReplayFile") and _catalog.IsReplayFile(path)

func open_file(path: String) -> void:
	if _is_replay(path):
		if loading or filtering:
			_pending_replay = path
		else:
			replay_requested.emit(path)
	else:
		scan(path)

func scan(path: String, add := false, identity := "") -> void:
	_navigation.begin_scan(path)
	loading = true
	filtering = false
	_demo_source = path == DEMOS
	_debounce.stop()
	scan_started.emit()
	if path == "@downloads":
		_catalog.ScanDownloads(identity)
		return
	_catalog.Scan(path if path.begins_with("@") else ProjectSettings.globalize_path(path),
		"@add" if add else ("YOKKO Originals" if _demo_source else ""))

func _scanned(message: String) -> void:
	status_changed.emit(message)
	loading = false
	var builtin: bool = _catalog.ActiveSource() == "@builtin" if managed else _demo_source
	_navigation.finish_scan()
	if managed and not _navigation.browsing():
		source_ready.emit(builtin, _catalog.FocusGroup(), _catalog.FocusChart())
	else:
		source_ready.emit(builtin, -1, -1)

func queue_filter(_text: String) -> void:
	filtering = true
	_debounce.start()

func filter(text: String, target: int, chart: int) -> void:
	_debounce.stop()
	filtering = true
	_target_chart = chart
	_catalog.Filter(text, _navigation.mode, _navigation.shelf, _navigation.order,
		target, _navigation.pack, _navigation.pack_kind)

func _listed(count: int, selected: int) -> void:
	filtering = not _debounce.is_stopped()
	var level := maxi(0, _catalog.FindLevel(selected, _target_chart)) if selected >= 0 else 0
	listed.emit(count, maxi(0, selected), level)
	if _pending_replay and not filtering:
		var path := _pending_replay
		_pending_replay = ""
		replay_requested.emit(path)
