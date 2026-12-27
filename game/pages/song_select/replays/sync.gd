extends Node
## Import requests follow the lifetime of song selection, including its parked state.

signal changed(report: Dictionary, manual: bool)
signal available(report: Dictionary)
signal watch_requested(path: String)
signal started

var preferences := preload("res://app/replay_preferences.gd").new()
var report := {}
var importing: bool:
	get: return _manual
var _catalog: Node
var _active := false
var _manual := false
var _watch_single := false
var _last_discovery := -1
var _discover_by := 0

func _ready() -> void:
	$Discover.timeout.connect(refresh)
	$Records.Available.connect(func(data: Dictionary) -> void:
		report = data
		available.emit(report)
	)
	$Records.Finished.connect(_finished)

func bind(catalog: Node) -> void:
	_catalog = catalog
	preferences.load_device()

func schedule() -> void:
	if _catalog == null:
		return
	_active = true
	_schedule_discovery()

func _schedule_discovery() -> void:
	_discover_by = Time.get_ticks_msec() + 8000
	$Discover.start(1.5 if preferences.automatic else 0.45)

func navigated() -> void:
	# Defer only automatic work that hasn't started. Opening the panel still refreshes immediately.
	if preferences.automatic and not $Discover.is_stopped() and Time.get_ticks_msec() + 1500 <= _discover_by:
		$Discover.start()

func release() -> void:
	_active = false
	$Discover.stop()
	$Records.Reset()
	_manual = false
	_watch_single = false
	report = {}

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_IN and _active and can_process() and not $Records.Busy \
			and preferences.automatic and Time.get_ticks_msec() - _last_discovery > 15000:
		_schedule_discovery()

func refresh(force := false) -> void:
	if not _active or _manual:
		return
	$Discover.stop()
	var discover: bool = force or preferences.automatic
	if discover:
		_last_discovery = Time.get_ticks_msec()
	$Records.Refresh(_catalog, PackedStringArray(), discover, OS.get_name() == "Windows", preferences.folders)
	started.emit()

func import_files(paths: PackedStringArray, watch_single: bool) -> void:
	if not _active or paths.is_empty():
		return
	$Discover.stop()
	_manual = true
	_watch_single = watch_single
	$Records.Refresh(_catalog, paths, false, false, PackedStringArray())
	started.emit()

func _finished(data: Dictionary) -> void:
	report = data
	var manual := _manual
	var play: bool = _watch_single and not str(data.get("file", "")).is_empty()
	_manual = false
	_watch_single = false
	changed.emit(report, manual)
	if play:
		watch_requested.emit(report.file)

func cancel() -> void:
	$Discover.stop()
	$Records.Cancel()
	_manual = false
	_watch_single = false

func dismiss() -> void:
	_watch_single = false
