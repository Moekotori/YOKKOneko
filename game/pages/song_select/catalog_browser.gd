extends RefCounted
## Keep scan and filter callbacks in order, including synchronous preview results.
signal scan_started(updating: bool)
signal source_ready(builtin: bool, group: int, chart: int)
signal status_changed(message: String, fields: Array)
signal rating_progress(done: int, total: int)
signal save_problem(message: String)
signal filter_requested
signal listed(count: int, selected: int, level: int)
signal replay_requested(path: String)
signal replay_batch_requested(paths: PackedStringArray)

const Navigation := preload("res://pages/song_select/navigation.gd")
const DEMOS := "res://assets/audio"
var managed := false
var can_return_to_library := false
var loading := false
var filtering := false
var _catalog: Node
var _navigation: Navigation
var _debounce: Timer
var _pending_replay := PackedStringArray()
var _drop_replay := PackedStringArray()
var _target := Vector2i(-1, -1)
var _demo_source := false
var _checking := false
var _examined := 0
var _rating := false
var _report_completion := false
var _previous_count := -1
var _save_error := ""
var _text_queued := false
var _range_queued := false
var _range_in_flight := false

func bind(catalog: Node, navigation: Navigation, debounce: Timer) -> void:
	_catalog = catalog
	_navigation = navigation
	_debounce = debounce
	_debounce.timeout.connect(_flush_range)
	managed = _catalog.has_method("LibraryChanged")
	_catalog.Scanned.connect(_scanned)
	_catalog.Listed.connect(_listed)
	if _catalog.has_signal("StarProgress"):
		_catalog.StarProgress.connect(_star_progress)

func _star_progress(done: int, total: int) -> void:
	if _rating and not _navigation.browsing():
		_target = Vector2i(_catalog.FocusGroup(), _catalog.FocusChart())
	_rating = total > 0
	rating_progress.emit(done, total)

func start(source: String, files := {}) -> void:
	_save_error = ""
	if files.has("osu_mount"):
		mount_osu(PackedStringArray([files.osu_mount]))
		return
	if files:
		if files.songs:
			drop_files(files)
			return
		if files.replay:
			_begin_scan("@verify")
			_pending_replay = _replays(files)
			_catalog.Scan("@verify", "")
			return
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
			status_changed.emit("library.scanning" if loading else "library.partial", [count])
	elif _checking and not _catalog.LibraryChecking() and not _catalog.LibraryChanged():
		_checking = false
		_complete_scan()

func _complete_scan() -> void:
	if not managed:
		status_changed.emit("", [])
		return
	var totals: Dictionary = _catalog.LibrarySummary()
	if _report_completion or (_previous_count >= 0 and totals.charts != _previous_count):
		status_changed.emit("library.synced", [totals.songs, totals.charts])
	else:
		status_changed.emit("", [])
	_previous_count = totals.charts
	_report_completion = false

# A short follow-up poll is useful only while a visible replacement is being prepared.
func poll() -> bool:
	_catalog.StoreFocus()
	var error: String = _catalog.SaveError()
	if error != _save_error:
		_save_error = error
		save_problem.emit(error)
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
		open_replays(PackedStringArray([path]))
	elif managed:
		_begin_scan(path)
		_catalog.ScanDropped(PackedStringArray([path]), false, 0)
	else:
		scan(path)

func open_replays(paths: PackedStringArray) -> void:
	_drop_replay = PackedStringArray()
	_pending_replay = paths
	_try_replay()

func _replays(files: Dictionary) -> PackedStringArray:
	if files.get("replays", PackedStringArray()):
		return files.replays
	return PackedStringArray([files.replay]) if files.replay else PackedStringArray()

func drop_files(files: Dictionary, add := false) -> void:
	if files.songs:
		_begin_scan(files.songs[0])
		_drop_replay = _replays(files)
		_catalog.ScanDropped(files.songs, add, files.skipped + files.skins.size())
	elif files.replay:
		open_replays(_replays(files))

func _try_replay() -> void:
	if not _pending_replay or loading or filtering:
		return
	# An imported replay may target a difficulty outside the first batch or the old snapshot.
	if managed and (_catalog.LibraryChecking() or _catalog.LibraryPartial() or _catalog.LibraryChanged()):
		return
	var paths := _pending_replay
	_pending_replay = PackedStringArray()
	if paths.size() == 1:
		replay_requested.emit(paths[0])
	else:
		replay_batch_requested.emit(paths)

func mount_osu(paths: PackedStringArray) -> void:
	_begin_scan("@osu")
	_catalog.MountOsu(paths)

func mount_libraries(paths: PackedStringArray) -> void:
	_begin_scan("@libraries")
	_catalog.MountLibraries(paths)

func _begin_scan(path: String) -> void:
	_rating = false
	cancel_queued()
	_target = Vector2i(-1, -1)
	if path != "@update":
		_pending_replay = PackedStringArray()
		_report_completion = path in ["@osu", "@libraries", "@rebuild"]
		_previous_count = -1
	_drop_replay = PackedStringArray()
	_navigation.begin_scan(path)
	_examined = 0
	_checking = false
	loading = true
	filtering = false
	_demo_source = path == DEMOS
	scan_started.emit(path == "@update")

func toggle_builtin() -> void:
	if not loading:
		scan("@return" if can_return_to_library else DEMOS)

func import_courses(paths: PackedStringArray) -> void:
	_begin_scan("@update")
	_catalog.ScanDanFiles(paths)

func scan(path: String, add := false, identity := "", replay := "") -> void:
	_begin_scan("@update" if path == "@downloads" and add else path)
	if replay:
		_pending_replay = PackedStringArray([replay])
	if path == "@downloads":
		if add:
			_catalog.ScanDanDownloads(identity)
		else:
			_catalog.ScanDownloads(identity)
		return
	_catalog.Scan(path if path.begins_with("@") else ProjectSettings.globalize_path(path),
		"@add" if add else ("YOKKO Originals" if _demo_source else ""))

func _scanned(message: String) -> void:
	if _drop_replay and _catalog.DropAccepted:
		_pending_replay = _drop_replay
	_drop_replay = PackedStringArray()
	# Save failures also arrive through the idle poll. Keep a single dismissible copy.
	if managed and message and message == _catalog.SaveError():
		if _save_error != message:
			_save_error = message
			save_problem.emit(message)
		message = ""
		_report_completion = false
		_previous_count = -1
	_checking = managed and (_catalog.LibraryChecking() or _catalog.LibraryPartial() or _catalog.LibraryChanged())
	if message:
		status_changed.emit(message, [])
		_report_completion = false
		_previous_count = -1
	if _checking and _catalog.LibraryPartial():
		status_changed.emit("library.partial", [_catalog.ScanCount()])
	elif _checking:
		status_changed.emit("library.checking", [])
	elif not message:
		_complete_scan()
	loading = false
	var builtin: bool = _catalog.ActiveSource() == "@builtin" if managed else _demo_source
	can_return_to_library = managed and builtin and not _catalog.Folders().is_empty()
	_navigation.finish_scan()
	if managed and not _navigation.browsing():
		source_ready.emit(builtin, _catalog.FocusGroup(), _catalog.FocusChart())
	else:
		source_ready.emit(builtin, -1, -1)

func queue_filter(_text: String, continuous := false) -> void:
	# A pending text edit reads the latest controls, including changes in this input batch.
	if _text_queued or (continuous and _range_queued):
		return
	# Run the sampling timer alongside the current query. Even when the timer
	# wins, let one result reach the screen before requesting the latest range.
	_range_queued = continuous
	if continuous:
		_debounce.start()
		if _range_in_flight:
			return
	if managed and (filtering or _rating):
		_catalog.CancelFilter()
	_range_in_flight = false
	filtering = true
	if not continuous:
		_debounce.stop()
		_text_queued = true
		_flush_text.call_deferred()

func _flush_range() -> void:
	if not _range_in_flight and _debounce.is_stopped():
		commit_range()

func commit_range() -> void:
	if _range_queued:
		filter_requested.emit()

func _flush_text() -> void:
	if _text_queued:
		filter_requested.emit()

func cancel_queued() -> void:
	_text_queued = false
	_range_queued = false
	_range_in_flight = false
	_debounce.stop()

func has_queued_filter() -> bool:
	return _text_queued or _range_queued

func selection_or_target(group: Dictionary, chart: Dictionary) -> Vector2i:
	# Keep the previous selection when leaving a layer that currently has no matches.
	return _target if group.is_empty() else Vector2i(group.id, chart.get("index", -1))

func filter(text: String, target: int, chart: int) -> void:
	var prefer_best := _text_queued
	_text_queued = false
	_debounce.stop()
	_range_in_flight = managed and _range_queued
	_range_queued = false
	if _rating:
		_star_progress(0, 0)
	filtering = true
	# No matches means there is no visible row to give back to the next query.
	if target != Navigation.KEEP_FOCUS:
		_target = Vector2i(target, chart)
	_catalog.Filter(text, _navigation.mode, _navigation.shelf, _navigation.order,
		_target.x, _navigation.pack, _navigation.grouping if _navigation.shelf == Navigation.COLLECTIONS else 0,
		_target.y, prefer_best)

func _listed(count: int, selected: int) -> void:
	_range_in_flight = false
	if _range_queued and _debounce.is_stopped():
		_flush_range.call_deferred()
	filtering = has_queued_filter() or (_rating and count == 0)
	var level := maxi(0, _catalog.FindLevel(selected, _target.y)) if selected >= 0 else 0
	listed.emit(count, maxi(0, selected), level)
	_try_replay()
