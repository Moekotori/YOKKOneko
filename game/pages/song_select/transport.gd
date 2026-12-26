extends Control

signal move_requested(step: int)
signal pattern_loaded(lanes: Array)
signal skills_loaded(profile: Dictionary)
signal playhead_changed(seconds: float)
const UI := preload("res://pages/song_select/palette.gd")
const WAVES := preload("res://pages/home/envelopes.gd")
var listen_hint := "":
	set(value):
		listen_hint = value
		if is_node_ready():
			$Listen.tooltip_text = value
var _preview: Node
var _chart := -1
var _paused := false
var _last_second := -1
var _error := ""
var _pending_pattern := false
var _use_density := false
var _lanes: Array = []
var _duration := 0.0
var _background := false
var _restart := false
var _exclusive_background := false
var _start_on_click := false

func _notification(what: int) -> void:
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and _preview and _preview.ExclusivePreview():
		_exclusive_background = true
		# The measurement owns the endpoint transition and cancels on focus loss.
		if _preview.get("Measuring"):
			return
		# A load that has not reached playback must not take the endpoint in the background.
		if _chart < 0 or _preview.Busy() or _preview.Duration() <= 0:
			_preview.StopPreview()
			if _chart >= 0:
				_defer_preview()
		elif not _preview.Paused():
			_preview.Toggle()
			$Sample.start()
	elif what == NOTIFICATION_APPLICATION_FOCUS_IN:
		_exclusive_background = false
	elif what == NOTIFICATION_APPLICATION_PAUSED:
		_background = true
		if _preview and _chart >= 0 and not _preview.get("Measuring") and not _preview.Paused():
			_restart = true
			$Sample.stop()
			_preview.StopPreview()
	elif what == NOTIFICATION_APPLICATION_RESUMED:
		_background = false
		if _restart and _preview and _chart >= 0:
			_pending_pattern = _lanes.is_empty()
			_preview.Listen(_chart)
			$Sample.start()
		_restart = false

func _ready() -> void:
	$Prev.pressed.connect(move_requested.emit.bind(-1))
	$Next.pressed.connect(move_requested.emit.bind(1))
	$Listen.pressed.connect(toggle)
	$Seek.seek_requested.connect(_seek)
	$Seek.preview_changed.connect(_scrub)
	$Sample.timeout.connect(_tick)

func bind(preview: Node) -> void:
	_preview = preview
	if preview:
		preview.PatternReady.connect(_pattern)
		if preview.has_signal("SkillsReady"):
			preview.SkillsReady.connect(_skills)

func _skills(index: int, profile: Dictionary) -> void:
	if index == _chart:
		skills_loaded.emit(profile)

func _pattern(index: int, lanes: Array, density: PackedByteArray) -> void:
	if index != _chart:
		return
	if _use_density:
		$Seek.peaks = density
		$Seek.queue_redraw()
	_lanes = lanes
	pattern_loaded.emit(_lanes)

func _scrub(fraction: float) -> void:
	$Cue.visible = _chart >= 0 and _duration > 0.0 and fraction >= 0.0 and $Seek.visible
	if $Cue.visible:
		$Cue.position.x = $Seek.position.x + fraction * $Seek.size.x - $Cue.size.x / 2
		$Cue.text = UI.clock(fraction * _duration)

func prepare(index: int, count: int) -> bool:
	$Prev.disabled = count < 2
	$Next.disabled = count < 2
	if index >= 0 and _chart == index:
		# Leaving the pack overview can reveal a freshly reset lane display for the same audio.
		if not _lanes.is_empty():
			pattern_loaded.emit(_lanes)
			_tick()
		return false
	# Ignore notes from the previous song during the switch debounce.
	suspend()
	$Listen.disabled = true
	return true

func select(index: int, wave: int, sample_duration: float) -> void:
	_chart = index
	_start_on_click = false
	_pending_pattern = true
	_use_density = wave < 0
	$Seek.tooltip_text = "select.density" if _use_density else "select.wave"
	_error = ""
	_last_second = -1
	$Seek.peaks = PackedByteArray(WAVES.SAMPLES[wave]) if wave >= 0 else PackedByteArray([0])
	$Seek.progress = 0.0
	$Seek.visible = index >= 0
	$Stamp.visible = index >= 0
	$Stamp.text = "0:00 / " + UI.clock(sample_duration)
	$Unavailable.hide()
	if not _preview or index < 0:
		$Listen.disabled = true
		$Listen.set_icon("play")
		if wave < 0:
			_unavailable("")
		else:
			$Stamp.text = "0:00 / " + UI.clock(30.0 if wave == 0 else 35.0)
		return
	if _exclusive_background:
		_defer_preview()
		return
	if _background:
		_restart = true
		return
	_preview.Listen(index)
	$Sample.start()
	_tick()

func _defer_preview() -> void:
	_pending_pattern = _lanes.is_empty()
	_start_on_click = true
	$Sample.stop()
	$Listen.disabled = false
	$Listen.set_icon("play")
	$Seek.hide()

func _unavailable(message: String) -> void:
	$Listen.set_icon("play")
	$Stamp.hide()
	$Seek.hide()
	$Unavailable.show()
	$Listen.disabled = not _preview or _chart < 0
	$Listen.tooltip_text = message if message else listen_hint

func _tick() -> void:
	if not _preview or _preview.Busy() or _chart < 0:
		return
	_error = _preview.ErrorMessage()
	var duration: float = 0.0 if _error else _preview.Duration()
	# The chart can still be read when there is no usable audio track.
	if _pending_pattern:
		_pending_pattern = false
		_preview.RequestPattern(_chart, duration)
	if _error:
		$Sample.stop()
		_unavailable(_error)
		return
	if duration <= 0:
		return
	_duration = duration
	var current: float = _preview.Position()
	playhead_changed.emit(current)
	_paused = _preview.Paused()
	if not _paused and current >= duration:
		_preview.Seek(0.0)
		return
	$Listen.disabled = false
	$Listen.tooltip_text = listen_hint
	$Unavailable.hide()
	$Seek.show()
	$Stamp.show()
	if $Listen.glyph != ("play" if _paused else "pause"):
		$Listen.set_icon("play" if _paused else "pause")
	if _last_second != int(current):
		_last_second = int(current)
		$Stamp.text = "%s / %s" % [UI.clock(current), UI.clock(duration)]
	$Seek.progress = current / duration
	if _paused:
		$Sample.stop()

func toggle() -> void:
	if _preview and _chart >= 0 and not _exclusive_background:
		if _error or _start_on_click:
			_start_on_click = false
			_pending_pattern = _lanes.is_empty()
			_preview.Listen(_chart)
		else:
			_preview.Toggle()
		$Sample.start()

func _seek(fraction: float) -> void:
	if _preview and _chart >= 0 and not _exclusive_background and not _start_on_click:
		_preview.Seek(minf(0.999, fraction))
		$Sample.start()

func suspend() -> void:
	if _chart >= 0 and _preview and _preview.has_method("InvalidateSelection"):
		_preview.InvalidateSelection()
	skills_loaded.emit({})
	_restart = false
	$Sample.stop()
	$Cue.hide()
	_lanes = []
	_duration = 0.0
	_chart = -1
