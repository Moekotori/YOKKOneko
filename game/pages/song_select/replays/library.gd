extends Node
## Bridge playback paths and the source settings to selection. Scores owns the only standings view.
signal watch_requested(path: String)
signal browse_requested(folder: bool)
signal rankings_changed
signal record_removed(success: bool)
signal notice(message: String, fields: Array)

const Options := preload("res://pages/song_select/replays/import_options.tscn")
const ImportOptions := preload("res://pages/song_select/replays/import_options.gd")
var _catalog: Node
var _sheet: Control
var _options: ImportOptions
var _motion := true

func _ready() -> void:
	$Sync.started.connect(_started)
	$Sync.available.connect(func(_data: Dictionary) -> void: rankings_changed.emit())
	$Sync.changed.connect(_changed)
	$Sync.watch_requested.connect(watch_requested.emit)
	$Folders.folders_changed.connect(_folders_changed)
	%Records.Progressed.connect(_progress)
	%Records.Listed.connect(_unmatched)
	%Records.RecordRemoved.connect(record_removed.emit)

func bind(catalog: Node, sheet: Control) -> void:
	_catalog = catalog
	_sheet = sheet
	$Sync.bind(catalog)

func schedule() -> void:
	$Sync.schedule()

func release() -> void:
	if $Sync.importing:
		notice.emit("", [])
	close()
	$Sync.release()

func park() -> void:
	if $Sync.importing:
		notice.emit("", [])
	close()
	$Sync.park()

func selection(_chart: Dictionary) -> void:
	$Sync.navigated()

func standings(index: int, recent: bool, first: int, count: int) -> Dictionary:
	return %Records.Standings(_catalog, index, recent, first, count)

func rival(index: int, path: String) -> void:
	if %Records.ToggleRival(_catalog, index, path):
		rankings_changed.emit()

func remove_record(index: int, row: Dictionary) -> void:
	%Records.RemoveRecord(_catalog, index, row)

func import_files(paths: PackedStringArray, motion: bool, direct := false) -> void:
	_motion = motion
	$Sync.import_files(paths, direct and paths.size() == 1)
	if $Sync.importing and not _sheet.visible:
		notice.emit("replays.scanning", [])

func editing() -> bool:
	return _options != null

func open(motion: bool) -> void:
	if _options or not _sheet or _sheet.visible:
		return
	_motion = motion
	_sheet.present("select.replay", "replays.hint", Vector2(900, 416), motion)
	_sheet.dismissed.connect(_dismissed, CONNECT_ONE_SHOT)
	_options = Options.instantiate()
	_sheet.items.add_child(_options)
	_options.browse.connect(browse_requested.emit)
	_options.scan.connect(_scan)
	_options.automatic.connect(_automatic)
	_options.folders.connect(func() -> void: $Folders.open($Sync.preferences, _motion))
	_options.issues.connect(func() -> void: $IssuesDialog.popup_centered())
	_options.pending.connect(%Records.ListPending)
	_options.show_auto($Sync.preferences.automatic)
	if %Records.Busy:
		_started()
	elif $Sync.report.is_empty():
		$Sync.refresh()
	else:
		_report($Sync.report)

func _started() -> void:
	$IssuesDialog.hide()
	if _options:
		_options.started()

func _progress(done: int, total: int) -> void:
	if _options:
		_options.progress(done, total)

func _changed(data: Dictionary, manual: bool) -> void:
	if manual:
		notice.emit("", [])
	rankings_changed.emit()
	var problem: bool = data.has("failure") or data.get("pending", false) or data.get("skipped", 0) > 0
	if not manual or (_options and problem and not data.get("file", "")):
		if _options:
			_report(data)
		return
	if not problem or data.get("file", ""):
		close()
		notice.emit("replays.result", [data.added, data.duplicates, data.skipped])
	elif data.get("ready", 0) == 0 or data.get("unmatched_file", false) or data.added + data.duplicates == 0:
		open(_motion)
	else:
		# Keep the playable part of a mixed drop in view.
		notice.emit("replays.partial", [])

func _report(data: Dictionary) -> void:
	if not data.has("failure"):
		_sheet.fit_height(706 if data.total > data.ready else 416)
	$IssuesDialog.set_reasons(PackedStringArray([data.failure] if data.has("failure") else data.issues))
	_options.report(data)

func _unmatched(rows: Array, total: int) -> void:
	if _options:
		_options.unmatched(rows, total)

func _scan() -> void:
	if %Records.Busy:
		$Sync.cancel()
		notice.emit("", [])
		_options.stopped()
	else:
		$Sync.refresh(true)

func _automatic() -> void:
	if not $Sync.preferences.change(not $Sync.preferences.automatic):
		_sheet.status("studio.save_error")
		return
	_options.show_auto($Sync.preferences.automatic)
	if not $Sync.preferences.automatic and %Records.Busy and not $Sync.importing:
		_scan()
	elif $Sync.preferences.automatic:
		$Sync.refresh()

func _folders_changed() -> void:
	if $Sync.preferences.automatic:
		$Sync.refresh()

func close() -> void:
	if _options:
		_sheet.close()

func _dismissed() -> void:
	%Records.ClosePending()
	$Sync.dismiss()
	$Folders.close()
	$IssuesDialog.hide()
	_options.queue_free()
	_options = null
