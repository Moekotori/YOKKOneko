extends HBoxContainer

signal busy_changed(value: bool)
signal saved(index: int, identity: String, existing: bool)
const Style := preload("res://pages/downloads/style.gd")
const UI := preload("res://pages/song_select/palette.gd")
var _model: Node
var _index := -1
var _difficulty := -1
var _failed := -1
var _source := ""
var _motion := false

func _ready() -> void:
	$Cancel.pressed.connect(cancel)
	$Retry.pressed.connect(_retry)
	$Meter.add_theme_stylebox_override("background", UI.panel(Color("414055"), 3))
	$Meter.add_theme_stylebox_override("fill", UI.panel(Style.MINT, 3))
	$Timer.timeout.connect(clear)

func bind(model: Node) -> void:
	_unbind()
	_model = model
	_model.Progressed.connect(_progress)
	_model.Saved.connect(_saved)

func _unbind() -> void:
	if is_instance_valid(_model):
		_model.Progressed.disconnect(_progress)
		_model.Saved.disconnect(_saved)
		if active():
			_model.CancelTransfer()
	_model = null

func _exit_tree() -> void:
	_unbind()

func active() -> bool:
	return _index >= 0

func visit(index: int) -> void:
	clear()
	if not _model:
		_status("select.demo_only")
	elif not _model.OpenSource(index):
		_status("download.link", Style.ACCENT)

func install(index: int, difficulty: int, motion: bool) -> void:
	if not _model:
		_status("select.demo_only")
		return
	if active():
		return
	$Retry.hide()
	_failed = -1
	_source = ""
	_index = index
	_difficulty = difficulty
	_motion = motion
	$Meter.value = 0
	$Meter.indeterminate = motion
	$Meter.show()
	$Cancel.disabled = false
	$Cancel.show()
	busy_changed.emit(true)
	_status("download.connecting")
	_model.Install(index, difficulty)

func _retry() -> void:
	if _failed >= 0:
		install(_failed, _difficulty, _motion)

func _progress(received: int, total: int, checking: bool, source: String) -> void:
	if not active() or $Cancel.disabled:
		return
	_source = source
	var prefix := "" if source.is_empty() else source + "  ·  "
	if checking:
		$Meter.indeterminate = false
		$Meter.value = 100
		_status(prefix + tr("download.checking"), Style.MINT)
	elif received == 0:
		$Meter.indeterminate = _motion
		$Meter.value = 0
		_status(prefix + tr("download.connecting"))
	elif total > 0:
		var percent := 100.0 * received / total
		$Meter.indeterminate = false
		$Meter.value = percent
		_status(prefix + "%.1f / %.1f MiB    %d%%" % [received / 1048576.0, total / 1048576.0, percent])
	else:
		_status(prefix + tr("download.bytes") % (received / 1048576.0))

func cancel() -> void:
	if active() and not $Cancel.disabled:
		$Cancel.disabled = true
		_status("download.canceling")
		_model.CancelTransfer()

func _saved(identity: String, title: String, existing: bool, problem: String) -> void:
	if not active():
		return
	var index := _index
	_index = -1
	$Cancel.hide()
	$Meter.indeterminate = false
	$Meter.hide()
	busy_changed.emit(false)
	if problem:
		if problem in ["busy", "timeout", "network", "unavailable", "service", "archive", "webpage", "no_mania", "no_bms", "no_keys", "pack_incomplete"]:
			_failed = index
			$Retry.show()
		var prefix := _source + "  ·  " if _failed >= 0 and _source else ""
		_status(prefix + tr("download." + problem), Style.SECONDARY if problem == "canceled" else Style.ACCENT)
		return
	_status(tr("download.added") % title, Style.MINT)
	saved.emit(index, identity, existing)

func _status(message: String, color := Style.SECONDARY) -> void:
	show()
	$Timer.stop()
	$Status.text = message
	$Status.tooltip_text = message
	$Status.add_theme_color_override("font_color", color)
	if not active() and _failed < 0:
		$Timer.start()

func clear() -> void:
	hide()
	_failed = -1
	$Retry.hide()
	$Timer.stop()
	$Status.text = ""
	$Status.tooltip_text = ""
