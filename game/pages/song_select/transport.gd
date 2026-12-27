extends Control

signal move_requested(step: int)
signal pattern_loaded(lanes: Array, projection: RefCounted)
signal progress_loaded(index: int, profile: Dictionary)
signal timeline_changed(profile: Dictionary, duration: float, paused: bool)
signal practice_region(start: float, end: float)
signal skills_invalidated
signal skills_loaded(profile: Dictionary)
signal playhead_changed(seconds: float)
const UI := preload("res://pages/song_select/palette.gd")
const IssueText := preload("res://components/issue_text.gd")
const WAVES := preload("res://pages/home/envelopes.gd")
var listen_hint := "":
	set(value):
		listen_hint = value
		if is_node_ready() and not _error:
			$Listen.tooltip_text = value
var _preview: Node
var _chart := -1
var _paused := false
var _last_second := -1
var _error := ""
var _pending_pattern := false
var _use_density := false
var _lanes: Array = []
var _projection: RefCounted
var _has_pattern: bool:
	get: return _projection != null or not _lanes.is_empty()
var _duration := 0.0
var _activity := preload("res://app/window_activity.gd").new()
var _restart := false
var _exclusive_background := false
var _start_on_click := false
var _queued_toggle := false
var _queued_seek := -1.0
var _queued_seconds := -1.0
var pause_on_focus_loss := false
var _animate: bool:
	get: return motion and not _activity.should_pause(pause_on_focus_loss) and is_visible_in_tree()
var _position := -1.0
var motion := true:
	set(value):
		motion = value
		if not value:
			set_process(false)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _error:
		$Listen.tooltip_text = IssueText.render(_error)
	if what in [NOTIFICATION_DISABLED, NOTIFICATION_APPLICATION_FOCUS_OUT,
			NOTIFICATION_WM_WINDOW_FOCUS_OUT, NOTIFICATION_APPLICATION_PAUSED]:
		_clear_requests()
	if not _activity or not _activity.update(what):
		return
	if not _animate:
		set_process(false)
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
		if _preview and _chart >= 0 and not _preview.get("Measuring") and not _preview.Paused():
			_restart = true
			$Sample.stop()
			_preview.StopPreview()
	elif what == NOTIFICATION_APPLICATION_RESUMED:
		if _restart and _preview and _chart >= 0:
			_pending_pattern = not _has_pattern
			_preview.Listen(_chart)
			$Sample.start()
		_restart = false

func _ready() -> void:
	set_process(false)
	visibility_changed.connect(func() -> void:
		if not is_visible_in_tree():
			set_process(false)
	)
	$Prev.pressed.connect(move_requested.emit.bind(-1))
	$Next.pressed.connect(move_requested.emit.bind(1))
	$Listen.pressed.connect(toggle)
	$Seek.seek_requested.connect(_seek)
	$Seek.region_selected.connect(practice_region.emit)
	$Seek.preview_changed.connect(_scrub)
	$Sample.timeout.connect(_tick)

func bind(preview: Node) -> void:
	_preview = preview
	if preview:
		preview.PatternReady.connect(_pattern)
		if preview.has_signal("ProgressReady"):
			preview.ProgressReady.connect(_progress)
		if preview.has_signal("SkillsReady"):
			preview.SkillsReady.connect(_skills)

func progress_for(index: int) -> Dictionary:
	return $Seek.data if index == _chart else {}

func refresh_scroll(index: int) -> void:
	# Replace only the projection and trace. A paused seek stays on the same frame.
	if _preview and index >= 0 and _chart == index and not _pending_pattern:
		_preview.RequestPattern(index, _duration)

func bind_timeline(view: Control) -> void:
	timeline_changed.connect(view.set_timeline)
	view.seek_requested.connect(_seek)
	view.toggle_requested.connect(toggle)
	view.region_selected.connect(practice_region.emit)

func _timeline() -> void:
	timeline_changed.emit($Seek.data, _duration if _error.is_empty() and not _start_on_click else 0.0, _paused)

func _progress(index: int, profile: Dictionary) -> void:
	if index != _chart:
		return
	$Seek.configure(profile, _duration if _duration > 0 else profile.duration)
	$Seek.tooltip_text = "progress.hint"
	_timeline()
	progress_loaded.emit(index, profile)

func _skills(index: int, profile: Dictionary) -> void:
	if index == _chart:
		skills_loaded.emit(profile)

func _pattern(index: int, lanes: Array, density: PackedByteArray, projection: RefCounted = null) -> void:
	if index != _chart:
		return
	if _use_density:
		$Seek.peaks = density
	_lanes = lanes
	_projection = projection
	pattern_loaded.emit(_lanes, _projection)

func _scrub(fraction: float) -> void:
	$Cue.visible = _chart >= 0 and _duration > 0.0 and fraction >= 0.0 and $Seek.visible
	if $Cue.visible:
		var stats: String = $Seek.readout(fraction)
		$Cue.text = UI.clock(fraction * _duration) + ("" if stats.is_empty() else "     " + stats)
		$Cue.size.x = maxf(85, $Cue.get_minimum_size().x + 26)
		$Cue.position.x = clampf($Seek.position.x + fraction * $Seek.size.x - $Cue.size.x / 2, 0, maxf(0, size.x - $Cue.size.x))

func set_song_count(count: int) -> void:
	$Prev.disabled = count < 2
	$Next.disabled = count < 2

func is_selected(index: int) -> bool:
	return index >= 0 and _chart == index

func prepare(index: int, count: int) -> bool:
	set_song_count(count)
	if is_selected(index):
		# Leaving the pack overview can reveal a freshly reset lane display for the same audio.
		if _has_pattern:
			pattern_loaded.emit(_lanes, _projection)
			_timeline()
			_position = -1.0
			set_process(false)
			_tick()
		return false
	# Ignore notes from the previous song during the switch debounce.
	suspend()
	$Listen.disabled = true
	return true

func select(index: int, wave: int, sample_duration: float) -> void:
	set_process(false)
	_clear_requests()
	_duration = 0.0
	_position = -1.0
	_chart = index
	$Seek.configure({}, 0)
	_timeline()
	_start_on_click = false
	_pending_pattern = true
	_use_density = wave < 0
	$Seek.tooltip_text = "select.density" if _use_density else "select.wave"
	_error = ""
	_last_second = -1
	$Seek.peaks = PackedByteArray(WAVES.SAMPLES[wave]) if wave >= 0 else PackedByteArray([0])
	$Seek.set_playback(0.0)
	$Seek.visible = index >= 0
	$Stamp.visible = index >= 0
	$Stamp/Elapsed.text = UI.clock(0)
	$Stamp/Total.text = UI.clock(sample_duration)
	$Unavailable.hide()
	if not _preview or index < 0:
		$Listen.disabled = true
		$Listen.set_icon("play")
		if wave < 0:
			_unavailable("")
		else:
			$Stamp/Total.text = UI.clock(30.0 if wave == 0 else 35.0)
		return
	if _exclusive_background:
		_defer_preview()
		return
	if _activity.suspended:
		_restart = true
		return
	$Listen.disabled = false
	_preview.Listen(index)
	$Sample.start()
	_tick()

func _defer_preview() -> void:
	set_process(false)
	_pending_pattern = not _has_pattern
	_start_on_click = true
	_timeline()
	$Sample.stop()
	$Listen.disabled = false
	$Listen.set_icon("play")
	$Seek.hide()

func _unavailable(message: String) -> void:
	_timeline()
	$Listen.set_icon("play")
	$Stamp.hide()
	$Seek.hide()
	$Unavailable.show()
	$Listen.disabled = not _preview or _chart < 0
	$Listen.tooltip_text = IssueText.render(message) if message else listen_hint

# Only the visible notes and beat need the audio clock on every rendered frame.
func _process(_delta: float) -> void:
	if not _preview.Busy():
		_sample_position()

func _sample_position() -> void:
	var current: float = _preview.Position()
	if current == _position:
		return
	_position = current
	if _animate:
		playhead_changed.emit(current)

func _tick() -> void:
	if not _preview or _preview.Busy() or _chart < 0:
		set_process(false)
		return
	_error = _preview.ErrorMessage()
	var duration: float = 0.0 if _error else _preview.Duration()
	# The chart can still be read when there is no usable audio track.
	if _pending_pattern:
		_pending_pattern = false
		_preview.RequestPattern(_chart, duration)
	if _error:
		set_process(false)
		$Sample.stop()
		_clear_requests()
		_unavailable(_error)
		return
	if duration <= 0:
		set_process(false)
		return
	var duration_changed := _duration != duration
	_duration = duration
	if duration_changed:
		$Stamp/Total.text = UI.clock(duration)
		if not $Seek.data.is_empty():
			$Seek.configure($Seek.data, duration)
			_timeline()
	# Each command may make the audio session busy again. Recheck on the next sample.
	if _queued_toggle:
		_queued_toggle = false
		_preview.Toggle()
		return
	if _queued_seconds >= 0.0:
		_queued_seek = clampf(_queued_seconds / duration, 0.0, 0.999)
		_queued_seconds = -1.0
	if _queued_seek >= 0.0:
		var target := _queued_seek
		_queued_seek = -1.0
		_preview.Seek(target)
		return
	var paused: bool = _preview.Paused()
	if paused != _paused:
		_paused = paused
		_timeline()
	if not is_processing() or _paused:
		_sample_position()
	var current := _position
	if not _paused and current >= duration:
		set_process(false)
		_preview.Seek(0.0)
		return
	set_process(_animate and not _paused)
	$Listen.disabled = false
	$Listen.tooltip_text = listen_hint
	$Unavailable.hide()
	$Seek.show()
	$Stamp.show()
	if $Listen.glyph != ("play" if _paused else "pause"):
		$Listen.set_icon("play" if _paused else "pause")
	if _last_second != int(current):
		_last_second = int(current)
		$Stamp/Elapsed.text = UI.clock(current)
	$Seek.set_playback(current / duration)
	if _paused:
		$Sample.stop()

func toggle() -> void:
	if _preview and _chart >= 0 and _activity.accepts_input and not _exclusive_background:
		set_process(false)
		if _error or _start_on_click:
			_start_on_click = false
			_duration = 0.0
			_error = ""
			_pending_pattern = not _has_pattern
			_preview.Listen(_chart)
		else:
			_queued_toggle = not _queued_toggle
		$Sample.start()
		_tick()

func seek_seconds(seconds: float) -> void:
	if not _preview or _chart < 0 or not _activity.accepts_input or _exclusive_background or _error:
		return
	if _start_on_click:
		toggle()
	_queued_seconds = seconds
	if _paused and not _preview.Busy() and _preview.Paused():
		_queued_toggle = true
	$Sample.start()
	_tick()

func _seek(fraction: float) -> void:
	if _preview and _chart >= 0 and _activity.accepts_input and not _exclusive_background and not _start_on_click:
		set_process(false)
		_queued_seconds = -1.0
		_queued_seek = clampf(fraction, 0.0, 0.999)
		$Sample.start()
		_tick()

func _clear_requests() -> void:
	_queued_seconds = -1.0
	_queued_toggle = false
	_queued_seek = -1.0

func suspend() -> void:
	set_process(false)
	_clear_requests()
	if _chart >= 0 and _preview and _preview.has_method("InvalidateSelection"):
		_preview.InvalidateSelection()
	skills_invalidated.emit()
	_restart = false
	$Sample.stop()
	$Cue.hide()
	if _has_pattern:
		_lanes = []
		_projection = null
		pattern_loaded.emit(_lanes, null)
	$Seek.configure({}, 0)
	_duration = 0.0
	_chart = -1
	_timeline()
