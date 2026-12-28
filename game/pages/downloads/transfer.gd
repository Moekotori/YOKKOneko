extends PanelContainer
## A compact view of the queue. Job identity and ordering belong to the runtime.
signal jobs_changed(states: Dictionary)
signal queue_toggled(opened: bool)
signal saved(key: String, identity: String, visit_library: bool)
const Style := preload("res://pages/downloads/style.gd")
const UI := preload("res://pages/song_select/palette.gd")
var motion := true:
	set(value):
		motion = value
		preload("res://components/motion/preference.gd").apply(self, value)
@onready var _arrival := preload("res://components/motion/reveal.gd").new(self)
var _model: Node
var _jobs: Array = []
var _last_title := ""
var _source := ""
var _stamp := 0
var _received := 0
var _icon := "download"
var _message := ""
var _argument: Variant
var _prefix := ""

func _ready() -> void:
	add_theme_stylebox_override("panel", UI.panel(Color("161320ee"), 10))
	%Open.pressed.connect(show_queue)
	%Open.draw.connect(_draw_icon)
	%Cancel.pressed.connect(cancel)
	%Retry.pressed.connect(func() -> void: _model.RetryTransfer(_jobs[0].key))
	%Meter.add_theme_stylebox_override("background", UI.panel(Color("48435a"), 2))
	%Meter.add_theme_stylebox_override("fill", UI.panel(Style.MINT, 2))
	$Queue.retry.connect(func(key: String) -> void: _model.RetryTransfer(key))
	$Queue.remove.connect(func(key: String) -> void: _model.RemoveTransfer(key))
	$Queue.clear_all.connect(func() -> void: _model.ClearTransfers())
	$Queue.visibility_changed.connect(func() -> void: queue_toggled.emit($Queue.visible))
	$Timer.timeout.connect(clear_notice)

func bind(model: Node) -> void:
	if _model == model:
		return
	unbind()
	_model = model
	_model.Progressed.connect(_progress)
	_model.Saved.connect(_saved)
	_model.TransfersChanged.connect(_changed)

func unbind() -> void:
	if is_instance_valid(_model):
		_model.Progressed.disconnect(_progress)
		_model.Saved.disconnect(_saved)
		_model.TransfersChanged.disconnect(_changed)
		if _jobs:
			_model.ClearTransfers()
	_jobs = []
	_model = null

func _exit_tree() -> void:
	unbind()

func has_jobs() -> bool:
	return not _jobs.is_empty()

func active() -> bool:
	return not _jobs.is_empty() and _jobs[0].problem == ""

func states() -> Dictionary:
	var result := {}
	for job: Dictionary in _jobs:
		if not job.problem:
			result[job.key] = "queued" if result else "downloading"
	return result

func visit(index: int) -> void:
	if not _model:
		_notice("select.demo_only")
	elif not _model.OpenSource(index) and _jobs.is_empty():
		_notice("download.link", Style.WARNING)

func install(index: int, difficulty: int) -> void:
	if not _model:
		_notice("select.demo_only")
	elif not _model.Install(index, difficulty):
		show_queue(true)

func queue_visible() -> bool:
	return $Queue.visible

func show_queue(full := false) -> void:
	if _jobs:
		$Queue.open(_jobs, full, _model.QueueArt())
		_queue_progress(%Status.text)
	else:
		clear_notice()

func escape() -> void:
	if _jobs.size() > 1:
		show_queue()
	else:
		cancel()

func _draw_icon() -> void:
	var tint := Style.ACCENT if _icon == "stack" else Style.MINT
	UI.icon(%Open, _icon, Vector2(25, %Open.size.y / 2.0 - (10 if _jobs else 0)), 22, tint)

func _changed(jobs: Array) -> void:
	var previous: String = _jobs[0].key if active() else ""
	_jobs = jobs
	jobs_changed.emit(states())
	if $Queue.visible:
		$Queue.refresh(jobs, _model.QueueArt())
	if jobs.is_empty():
		if _last_title:
			_notice("download.added", Style.MINT, _last_title)
		else:
			_notice("download.canceled")
		_last_title = ""
		return
	$Timer.stop()
	show()
	if jobs[0].key != previous:
		_arrival.play(0.34, 0.16)
	_icon = "stack"
	%Open.queue_redraw()
	%Open.accessibility_name = "download.queue"
	%Count.text = str(jobs.size())
	%Title.text = jobs[0].title
	%Title.show()
	%Cancel.disabled = jobs[0].canceling
	%Cancel.tooltip_text = "download.cancel" if active() else "common.remove"
	%Cancel.accessibility_name = %Cancel.tooltip_text
	%Retry.visible = not active()
	%Retry.text = "download.browser" if jobs[0].get("browser_retry", false) else "download.retry"
	%Retry.tooltip_text = "download.browser_note" if jobs[0].get("browser_retry", false) else ""
	%Meter.visible = active()
	if not active():
		_last_title = ""
		%Meter.indeterminate = false
		%Speed.text = ""
		_status(Style.problem_key(jobs[0].problem), Style.WARNING)
	elif jobs[0].canceling:
		%Meter.indeterminate = false
		%Speed.text = ""
		_status("download.canceling")
	elif jobs[0].key != previous:
		_last_title = ""
		_progress(0, 0, false, "")
	elif $Queue.visible:
		_queue_progress(%Status.text)

func _progress(received: int, total: int, checking: bool, source: String) -> void:
	if not active() or _jobs[0].canceling:
		return
	var now := Time.get_ticks_msec()
	if received == 0 or source != _source or received < _received or checking:
		_stamp = now
		_received = 0
		%Speed.text = ""
	elif now - _stamp >= 350:
		var speed := (received - _received) * 1000.0 / (now - _stamp) / 1048576.0
		%Speed.text = "%.1f MiB/s" % speed if speed >= 1 else "%.0f KiB/s" % (speed * 1024)
		_stamp = now
		_received = received
	_source = source
	var prefix := "" if source.is_empty() else source + "  ·  "
	%Meter.indeterminate = motion and not checking and total <= 0
	%Meter.value = 100 if checking else (100.0 * received / total if total > 0 else 0.0)
	if checking:
		_status("download.checking", Style.MINT, null, prefix)
	elif _jobs[0].get("browser", false) and received == 0:
		_status("download.browser_wait", Style.SECONDARY)
	elif received == 0:
		_status("download.connecting", Style.SECONDARY, null, prefix)
	elif total > 0:
		_status("%.1f / %.1f MiB    %d%%", Style.SECONDARY, [received / 1048576.0, total / 1048576.0, %Meter.value], prefix)
	else:
		_status("download.bytes", Style.SECONDARY, received / 1048576.0, prefix)

func cancel() -> void:
	if _jobs:
		_model.RemoveTransfer(_jobs[0].key)
	else:
		clear_notice()

func _saved(key: String, identity: String, title: String, visit_library: bool) -> void:
	_last_title = title
	saved.emit(key, identity, visit_library)

func _status(message: String, color := Style.SECONDARY, argument: Variant = null, prefix := "") -> void:
	_message = message
	_argument = argument
	_prefix = prefix
	%Status.add_theme_color_override("font_color", color)
	_translate()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _message:
		_translate()

func _translate() -> void:
	var message := tr(_message)
	if _argument != null:
		message = message % _argument
	message = _prefix + message
	# Keep the complete recovery steps in the queue, including on touch screens.
	var caption := message
	if (not _jobs.is_empty() and not active()) or _message == "download.link":
		var key := "download.brief." + _message.trim_prefix("download.")
		var brief := tr(key)
		if brief != key:
			caption = brief
	%Status.text = caption
	%Open.tooltip_text = (%Title.text + "\n" if %Title.visible else "") + message
	if $Queue.visible:
		_queue_progress(message)

func _queue_progress(message: String) -> void:
	$Queue.progress(message, %Meter.value, %Meter.indeterminate, %Speed.text)

func _notice(message: String, color := Style.SECONDARY, argument: Variant = null) -> void:
	show()
	_arrival.play(0.4, 0.15)
	%Retry.hide()
	%Meter.indeterminate = false
	%Meter.hide()
	%Title.hide()
	%Speed.text = ""
	%Count.text = ""
	%Cancel.disabled = false
	%Open.accessibility_name = "common.close"
	%Cancel.tooltip_text = "common.close"
	%Cancel.accessibility_name = "common.close"
	_icon = "check" if color == Style.MINT else "download"
	%Open.queue_redraw()
	_status(message, color, argument)
	$Timer.start()

func clear_notice() -> void:
	if _jobs.is_empty():
		hide()
		$Timer.stop()

func clear() -> void:
	if is_instance_valid(_model) and _jobs:
		_model.ClearTransfers()
	$Queue.hide()
	clear_notice()
