extends Node
## Connect the picker and pause menu to one tuning profile. Change the session
## through the round writer during play. Persist once the transport has stopped.

const Tuning := preload("res://app/play_tuning.gd")
var _settings: Tuning
var _select: Control
var _pause: Control
var _panel: Control
var _round: Node
var _active: Dictionary = {}
var _owner: Control
var _pending := false
var _changed := false
var _motion := true
var _suggestion: Variant
var _adjusted: Variant

func adjust(step: int) -> Variant:
	if _active.is_empty() or not _active.get("identity", "") or not _round.ManualInput():
		return null
	var value: int = _round.AdjustSong(step)
	if value < -1000:
		return null
	_adjusted = value
	return value

func store_adjustment() -> void:
	if _adjusted == null:
		return
	if _settings.write({"song": _adjusted}, _active.identity) != OK:
		push_warning(tr("settings.save_error"))
	_adjusted = null
	_changed = false

func bind(settings: Tuning, selection: Control, panel: Control, pause: Control = null, bridge: Node = null) -> void:
	_settings = settings
	_select = selection
	_pause = pause
	_panel = panel
	_round = bridge
	if _select:
		_select.chart_changed.connect(_refresh.unbind(1))
		_select.offset_requested.connect(_open_selection)
	if _pause:
		_pause.offset_requested.connect(open_paused)
	_settings.offsets_changed.connect(_saved)
	_panel.dismissed.connect(_dismiss)
	_refresh()

func _refresh() -> void:
	if _select:
		var chart: Dictionary = _select.offset_chart()
		_select.bars.set_timing_offset(_settings.total_offset(chart, _settings.offsets(chart)))
	if _pause:
		_pause.set_timing_offset(not _active.is_empty(), _settings.total_offset(_active, _settings.offsets(_active)))

func _saved() -> void:
	_changed = not _active.is_empty()
	_refresh()

func round_chart(chart: Dictionary) -> void:
	_pending = false
	_changed = false
	_active = {} if chart.has("replay_path") or chart.get("match", false) else chart
	_refresh()

func request_pause() -> void:
	if not _active.is_empty() and _round.PausesLeft() > 0:
		_pending = true
		_round.PauseRound()

func paused(position: Dictionary, motion: bool) -> void:
	_suggestion = position.get("suggestion")
	_motion = motion
	if _pending:
		_pending = false
		open_paused()

func open_paused() -> void:
	if _active.is_empty() or not _pause.visible or not _pause.can_process() or _pause.skin_picker.visible:
		return
	_owner = _pause
	_owner.process_mode = PROCESS_MODE_DISABLED
	_panel.open(_settings, _active, _motion, true, null if _changed else _suggestion)

func _open_selection(chart: Dictionary, motion: bool) -> void:
	_owner = _select
	_panel.open(_settings, chart, motion)

func _dismiss() -> void:
	_owner.process_mode = PROCESS_MODE_INHERIT
	_owner = null

func before_restart() -> void:
	if not _changed:
		return
	var values := _settings.offsets(_active)
	_round.SetOffsets(values.global, values.song, Tuning.stable_ms(_active, values), values.visual)
	_changed = false
