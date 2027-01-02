extends Control

signal pattern_loaded(lanes: Array, projection: RefCounted)
signal progress_loaded(index: int, profile: Dictionary)
signal timeline_changed(profile: Dictionary, duration: float, paused: bool)
signal practice_requested
signal marks_changed(first: float, last: float)
signal practice_region(start: float, end: float)
signal skills_invalidated
signal skills_loaded(profile: Dictionary)
signal playhead_changed(seconds: float)
const UI := preload("res://pages/song_select/palette.gd")
const Audition := preload("res://pages/song_select/practice/audition.gd")
const IssueText := preload("res://components/issue_text.gd")
const WAVES := preload("res://pages/home/envelopes.gd")
var _audition: Audition
var listen_hint := "":
	set(value):
		listen_hint = value
		if is_node_ready() and not _error:
			$Listen.tooltip_text = value
var _timeline_view: Control
var mark_key := "F8"
var _preview: Node
@onready var _transition := preload("res://pages/song_select/transport_transition.gd").new(
		$Seek, $Outgoing, $Stamp, $Seek/Guide)
var _preparing := -1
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
var _switching_output := false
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
		if is_node_ready():
			$Seek.motion = value
		if not value:
			set_process(false)
			if is_node_ready():
				_transition.reset()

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
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and not _switching_output:
		_release_exclusive()
	elif what == NOTIFICATION_APPLICATION_FOCUS_IN:
		_exclusive_background = false
		if _audition:
			_wake_audition()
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

func switching_output(busy: bool) -> void:
	_switching_output = busy
	if not busy and not _activity.focused:
		_release_exclusive()

func _release_exclusive() -> void:
	if not _preview or not _preview.ExclusivePreview():
		return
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

func _ready() -> void:
	set_process(false)
	visibility_changed.connect(func() -> void:
		if not is_visible_in_tree():
			set_process(false)
			_transition.reset()
	)
	$Listen.pressed.connect(toggle)
	$Practice.pressed.connect(practice_requested.emit)
	$Seek.motion = motion
	$Seek.scrubbed.connect(_scrub_position)
	$Seek.seek_requested.connect(_seek)
	$Seek.region_selected.connect(practice_region.emit)
	$Seek.preview_changed.connect(_scrub)
	$Sample.timeout.connect(_tick)

func bind(preview: Node) -> void:
	_preview = preview
	$Practice.visible = preview != null
	if preview:
		preview.PatternReady.connect(_pattern)
		if preview.has_signal("ProgressReady"):
			preview.ProgressReady.connect(_progress)
		if preview.has_signal("SkillsReady"):
			preview.SkillsReady.connect(_skills)

func progress_for(index: int) -> Dictionary:
	return $Seek.data if index == _chart else {}

func audition(index: int, pattern: Callable) -> Audition:
	if not _preview or (not is_selected(index) and index != _preparing) or _error or _start_on_click:
		return null
	if is_selected(index) and _has_pattern:
		pattern.call(_lanes, _projection)
	pattern_loaded.connect(pattern)
	var previous := _audition
	_end_audition()
	_audition = Audition.new()
	if previous:
		_audition.inherit_position(previous)
	_audition.wake.connect(_wake_audition)
	return _audition

func _wake_audition() -> void:
	if _chart >= 0:
		$Sample.start()
		# Starting a round suspends the transport just after the sheet closes.
		if not _audition.closing:
			_tick()

func _end_audition() -> void:
	if _audition:
		_audition.wake.disconnect(_wake_audition)
		_audition.cancel()
		_audition = null

func refresh_scroll(index: int) -> void:
	# Replace only the projection and trace. A paused seek stays on the same frame.
	if _preview and index >= 0 and _chart == index and not _pending_pattern:
		_preview.RequestPattern(index, _duration)

func bind_timeline(view: Control) -> void:
	_timeline_view = view
	marks_changed.connect(view.highlight)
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
	_transition.show_wave()
	$Seek.accessibility_description = "progress.hint"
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
		if $Seek.data.is_empty():
			_transition.show_wave()
	_lanes = lanes
	_projection = projection
	pattern_loaded.emit(_lanes, _projection)

func mark_time(index: int) -> int:
	if not is_selected(index) or $Seek.data.is_empty() or not $Seek.is_visible_in_tree():
		return -1
	var seconds: float = $Seek.hover_seconds()
	if seconds < 0 and _timeline_view:
		seconds = _timeline_view.hover_seconds()
	if seconds < 0:
		if not _preview or _preview.Busy():
			return -1
		seconds = _preview.Position()
	return roundi(seconds * 1000)

func show_marks(span: Vector2i) -> void:
	var first := span.x / 1000.0 if span.x >= 0 else -1.0
	var last := span.y / 1000.0 if span.y >= 0 else -1.0
	$Seek.highlight(first, last)
	marks_changed.emit(first, last)
	_scrub($Seek.hover_seconds() / _duration if _duration > 0 else -1.0)

func _scrub(fraction: float) -> void:
	if _chart >= 0 and _duration > 0.0 and fraction >= 0.0 and $Seek.visible:
		var guide: String = $Seek.accessibility_description if _preview else ""
		if _preview and not $Seek.data.is_empty():
			var pending: bool = $Seek.selection.x >= 0 and $Seek.selection.y < 0
			guide = tr("startpos.end" if pending else "startpos.hint") % mark_key
		$Seek/Cue.present(fraction, UI.clock(snappedf(fraction * _duration, 0.001)), $Seek.readout(fraction), guide)
	else:
		$Seek/Cue.hide()

func is_selected(index: int) -> bool:
	return index >= 0 and _chart == index

func prepare(index: int) -> bool:
	if is_selected(index):
		# Leaving the pack overview can reveal a freshly reset lane display for the same audio.
		if _has_pattern:
			pattern_loaded.emit(_lanes, _projection)
			_timeline()
			_position = -1.0
			set_process(false)
			_tick()
		return false
	if _animate and index >= 0 and _preview:
		_transition.begin()
	else:
		_transition.reset()
	_clear_selection()
	_preparing = index
	$Listen.disabled = not _preview or index < 0
	return true

func select(index: int, wave: int, sample_duration: float) -> void:
	set_process(false)
	if index != _preparing:
		_clear_requests()
		_transition.reset()
	_preparing = -1
	_duration = 0.0
	_position = -1.0
	_chart = index
	$Seek.configure({}, 0)
	_timeline()
	_start_on_click = false
	_pending_pattern = true
	_use_density = wave < 0
	$Seek.accessibility_description = "select.density" if _use_density else "select.wave"
	_error = ""
	_last_second = -1
	$Seek.peaks = PackedByteArray(WAVES.SAMPLES[wave]) if wave >= 0 else PackedByteArray()
	if wave >= 0:
		_transition.show_wave()
	$Seek.set_playback(0.0)
	$Seek.visible = index >= 0
	$Practice.visible = index >= 0
	$Stamp.visible = index >= 0
	$Stamp/Elapsed.text = UI.clock(0)
	$Stamp/Total.text = UI.clock(sample_duration)
	$Unavailable.hide()
	if not _preview or index < 0:
		$Listen.disabled = true
		if wave < 0:
			_unavailable("")
		else:
			_duration = 30.0 if wave == 0 else 35.0
			$Stamp/Total.text = UI.clock(_duration)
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
	_transition.reset()
	set_process(false)
	_pending_pattern = not _has_pattern
	_start_on_click = true
	_timeline()
	$Sample.stop()
	$Listen.disabled = false
	$Seek.hide()

func _unavailable(message: String) -> void:
	_end_audition()
	_transition.reset()
	_timeline()
	$Stamp.hide()
	$Practice.hide()
	$Seek.hide()
	$Unavailable.show()
	$Listen.disabled = not _preview or _chart < 0
	$Listen.tooltip_text = IssueText.render(message) if message else listen_hint

# The needle, notes and beat share a frame sample. Status still polls at 30 Hz.
func _process(_delta: float) -> void:
	if not _preview.Busy():
		_sample_position()

func _sample_position() -> void:
	var current: float = _preview.Position()
	if current == _position:
		return
	_position = current
	if not $Seek.scrubbing():
		_show_position(current)

func _scrub_position(fraction: float) -> void:
	if _duration > 0:
		_show_position(fraction * _duration if fraction >= 0 else maxf(0, _position))
	else:
		$Seek.set_playback(maxf(0, fraction))

func _show_position(current: float) -> void:
	$Seek.set_playback(current / _duration)
	if _last_second != int(current):
		if _last_second < 0:
			_transition.show_time()
		_last_second = int(current)
		$Stamp/Elapsed.text = UI.clock(current)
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
	if _audition and not _exclusive_background and not _activity.suspended:
		if _audition.advance(_preview, duration):
			set_process(false)
			return
		if _audition.closing:
			_end_audition()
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
	$Practice.show()
	if _paused:
		$Sample.stop()

func toggle() -> void:
	if _preview and _preparing >= 0 and _activity.accepts_input and not _exclusive_background:
		_queued_toggle = not _queued_toggle
		return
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
	# Keep the most recent release on screen while the audio thread catches up.
	var target := clampf(fraction, 0.0, 0.999)
	if _duration > 0:
		_position = target * _duration
		_show_position(_position)
	else:
		$Seek.set_playback(target)
	if _preview and _chart >= 0 and _activity.accepts_input and not _exclusive_background and not _start_on_click:
		set_process(false)
		_queued_seconds = -1.0
		_queued_seek = target
		$Sample.start()
		_tick()

func _clear_requests() -> void:
	_queued_seconds = -1.0
	_queued_toggle = false
	_queued_seek = -1.0

func suspend() -> void:
	_transition.reset()
	_clear_selection()

func _clear_selection() -> void:
	_end_audition()
	set_process(false)
	_preparing = -1
	_clear_requests()
	if _chart >= 0 and _preview and _preview.has_method("InvalidateSelection"):
		_preview.InvalidateSelection()
	skills_invalidated.emit()
	_restart = false
	$Sample.stop()
	$Seek/Cue.hide()
	if _has_pattern:
		_lanes = []
		_projection = null
		pattern_loaded.emit(_lanes, null)
	$Seek.configure({}, 0)
	$Seek.peaks = PackedByteArray()
	$Seek.set_playback(0.0)
	_duration = 0.0
	_chart = -1
	_timeline()
