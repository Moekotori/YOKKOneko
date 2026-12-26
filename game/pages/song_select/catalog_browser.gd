extends RefCounted
## Keep scan and filter callbacks in order, including synchronous preview results.
signal scan_started(updating: bool)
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
var _drop_replay := ""
var _target_chart := -1
var _demo_source := false
var _checking := false
var _examined := 0
var _rating := false

func bind(catalog: Node, navigation: Navigation, debounce: Timer) -> void:
	_catalog = catalog
	_navigation = navigation
	_debounce = debounce
	managed = _catalog.has_method("LibraryChanged")
	_catalog.Scanned.connect(_scanned)
	_catalog.Listed.connect(_listed)
	if _catalog.has_signal("StarProgress"):
		_catalog.StarProgress.connect(_star_progress)

func _star_progress(done: int, total: int) -> void:
	if _rating and not _navigation.browsing():
		_target_chart = _catalog.FocusChart()
	_rating = total > 0
	status_changed.emit(tr("select.star_progress") % [done, total] if _rating else _catalog.SaveError())

func start(source: String, files := {}) -> void:
	if files:
		if files.songs:
			drop_files(files)
			return
		source = files.replay
	if source.begins_with("@downloads:"):
		scan("@downloads", false, source.trim_prefix("@downloads:"))
		return
	if source and _is_replay(source):
		scan("@verify" if managed else DEMOS, false, "", source)
		return
	scan(source if not source.is_empty() else ("@restore" if managed else DEMOS))

func poll_progress() -> void:
	if loading or (_checking and _catalog.LibraryPartial()):
		var count: int = _catalog.ScanCount()
		if count > _examined:
			_examined = count
			status_changed.emit(tr("library.scanning" if loading else "library.partial") % count)
	elif _checking and not _catalog.LibraryChecking():
		_checking = false
		status_changed.emit(_catalog.SaveError())

# A short follow-up poll is useful only while a visible replacement is being prepared.
func poll() -> bool:
	_catalog.StoreFocus()
	var error: String = _catalog.SaveError()
	if error:
		status_changed.emit(error)
	if _navigation.pack >= 0 and not _pending_replay:
		return false
	if _catalog.LibraryChanged():
		if not _catalog.PrepareLibraryUpdate():
			return true
		scan("@update")
		return false
	_try_replay()
	return _checking or not _pending_replay.is_empty()

func _is_replay(path: String) -> bool:
	return _catalog.has_method("IsReplayFile") and _catalog.IsReplayFile(path)

func open_file(path: String) -> void:
	if _is_replay(path):
		_drop_replay = ""
		_pending_replay = path
		_try_replay()
	else:
		scan(path)

func drop_files(files: Dictionary, add := false) -> void:
	if files.songs:
		_begin_scan(files.songs[0])
		_drop_replay = files.replay
		_catalog.ScanDropped(files.songs, add, files.skipped + files.skins.size())
	elif files.replay:
		open_file(files.replay)

func _try_replay() -> void:
	if not _pending_replay or loading or filtering:
		return
	# An imported replay may target a difficulty outside the first batch or the old snapshot.
	if managed and (_catalog.LibraryChecking() or _catalog.LibraryPartial() or _catalog.LibraryChanged()):
		return
	var path := _pending_replay
	_pending_replay = ""
	replay_requested.emit(path)

func mount_osu(paths: PackedStringArray) -> void:
	_begin_scan("@osu")
	_catalog.MountOsu(paths)

func _begin_scan(path: String) -> void:
	_rating = false
	if path != "@update":
		_pending_replay = ""
	_drop_replay = ""
	_navigation.begin_scan(path)
	_examined = 0
	_checking = false
	loading = true
	filtering = false
	_demo_source = path == DEMOS
	_debounce.stop()
	scan_started.emit(path == "@update")

func scan(path: String, add := false, identity := "", replay := "") -> void:
	_begin_scan(path)
	if replay:
		_pending_replay = replay
	if path == "@downloads":
		_catalog.ScanDownloads(identity)
		return
	_catalog.Scan(path if path.begins_with("@") else ProjectSettings.globalize_path(path),
		"@add" if add else ("YOKKO Originals" if _demo_source else ""))

func _scanned(message: String) -> void:
	if _drop_replay and _catalog.DropAccepted:
		_pending_replay = _drop_replay
	_drop_replay = ""
	_checking = managed and message.is_empty() and (_catalog.LibraryChecking() or _catalog.LibraryPartial())
	if _checking and _catalog.LibraryPartial():
		message = tr("library.partial") % _catalog.ScanCount()
	elif _checking:
		message = tr("library.checking")
	status_changed.emit(message)
	loading = false
	var builtin: bool = _catalog.ActiveSource() == "@builtin" if managed else _demo_source
	_navigation.finish_scan()
	if managed and not _navigation.browsing():
		source_ready.emit(builtin, _catalog.FocusGroup(), _catalog.FocusChart())
	else:
		source_ready.emit(builtin, -1, -1)

func queue_filter(_text: String) -> void:
	if managed and (filtering or _rating):
		_catalog.CancelFilter()
	filtering = true
	_debounce.start()

func filter(text: String, target: int, chart: int) -> void:
	_debounce.stop()
	if _rating:
		_star_progress(0, 0)
	filtering = true
	_target_chart = chart
	_catalog.Filter(text, _navigation.mode, _navigation.shelf, _navigation.order,
		target, _navigation.pack, _navigation.pack_kind)

func _listed(count: int, selected: int) -> void:
	filtering = not _debounce.is_stopped()
	var level := maxi(0, _catalog.FindLevel(selected, _target_chart)) if selected >= 0 else 0
	listed.emit(count, maxi(0, selected), level)
	_try_replay()
