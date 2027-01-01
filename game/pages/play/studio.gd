extends Node

signal rate(speed: float)
signal seek(position_ms: int, speed: float)
signal watch(index: int, id: String)
signal section(index: int, practice: bool)
signal moment_requested(time_ms: int, practice: bool)

const Tuning := preload("res://app/play_tuning.gd")
const Take := preload("res://components/replay_export.gd")
const ReplaySeek := preload("res://pages/play/replay_seek.tscn")
var settings: Tuning
const Trial := preload("res://pages/play/review/trial.tscn")
const OffsetPlot := preload("res://pages/play/review/offset_plot.tscn")
const Rating := preload("res://components/difficulty/rating_sheet.gd")
var _report: Control
var _sheet: Control
var _round: Node
var _trial: Control

func bind(sheet: Control, page: Control, tuning: Tuning, round_source: Node = null) -> void:
	_report = page
	_report.moment_requested.connect(_moment)
	_report.section_requested.connect(_section)
	_round = round_source
	sheet.dismissed.connect(_end_trial)
	settings = tuning
	_sheet = sheet

func paused(position: Dictionary, motion: bool) -> void:
	_sheet.present("studio.speed", "studio.watch_tip", Vector2(970, 625 if position.get("clip", false) else 550), motion)
	var timeline := ReplaySeek.instantiate()
	_sheet.items.add_child(timeline)
	timeline.present(position)
	timeline.selected.connect(_seek)
	if _round:
		timeline.trace_changed.connect(func(enabled: bool) -> void: _round.ShowPresses = enabled)
		timeline.offsets_changed.connect(func(enabled: bool) -> void: _round.ShowReplayOffsets = enabled)
		if position.get("clip", false):
			_sheet.button(_sheet.row(), "review.practice", _section.bind(-1, true), true)
	for speed: float in [0.5, 0.75, 1.0, 1.25, 1.5, 2.0]:
		_sheet.action("%.2f×" % speed, _speed.bind(speed, timeline), is_equal_approx(position.speed, speed))

func _seek(position_ms: int, speed: float) -> void:
	_sheet.close()
	if position_ms < 0:
		rate.emit(speed)
	else:
		seek.emit(position_ms, speed)

func _speed(speed: float, timeline: Node) -> void:
	if timeline.moved():
		_seek(timeline.target(), speed)
		return
	_sheet.close()
	rate.emit(speed)

func trial_active() -> bool:
	return is_instance_valid(_trial)

func _end_trial() -> void:
	if trial_active():
		_trial.finish()
		_trial.queue_free()
	_trial = null

func _try_changes(result: Dictionary) -> void:
	_sheet.present("trial.title", "trial.hint", Vector2(1100, 856), false)
	_trial = Trial.instantiate()
	_sheet.items.add_child(_trial)
	_trial.present(_round, result)
	_sheet.action("trial.return", _sheet.close)
	_sheet.action("studio.reset", _trial.reset)

func _offsets() -> void:
	var data: RefCounted = _round.OffsetPlot()
	if not data:
		return
	_sheet.present("scatter.title", "scatter.hint", Vector2(1180, 856), false)
	var view := OffsetPlot.instantiate()
	_sheet.items.add_child(view)
	_sheet.dismissed.connect(view.queue_free, CONNECT_ONE_SHOT)
	view.present(data)
	_sheet.action("trial.return", _sheet.close, true)

func _rating(result: Dictionary) -> void:
	Rating.round_score(_sheet, result)
	_sheet.action("trial.return", _sheet.close, true)

func report(result: Dictionary, motion: bool) -> void:
	_report.present(result, motion)
	_actions(result)

func _actions(result: Dictionary) -> void:
	_report.clear_actions()
	if result.get("has_offsets", false) and _round:
		_report.action("scatter.title", _offsets, true)
	if result.has("ssr"):
		_report.action("SSR   %.2f" % result.ssr[0], _rating.bind(result))
	if result.get("review", false) and _round:
		_report.action("trial.title", _try_changes.bind(result), true)
	if result.replay:
		_report.action("studio.watch", _view.bind(result.index, result.replay), true)
		Take.add(_report, result.replay)
	elif result.get("can_save_failure", false) and _round:
		Take.failure(_report, _round, func(id: String) -> void:
			result.replay = id
			_actions(result)
			_report.status("take.ready")
		)
	if settings and result.get("suggestion") is int and result.suggestion != settings.value("song", result.chart):
		_report.action("studio.correct", _calibrate.bind(result.chart, result.suggestion), false, [result.suggestion])

func _moment(at: int, practice: bool) -> void:
	_report.close(false)
	moment_requested.emit(at, practice)

func _section(index: int, practice: bool) -> void:
	_sheet.close()
	_report.close(false)
	section.emit(index, practice)

func _view(index: int, id: String) -> void:
	_report.close(false)
	watch.emit(index, id)

func _calibrate(chart: String, value: int) -> void:
	if settings.write({"song": value}, chart) == OK:
		_report.status("studio.corrected")
	else:
		_report.status("studio.save_error")
