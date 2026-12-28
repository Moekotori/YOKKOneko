extends Node

signal rate(speed: float)
signal seek(position_ms: int, speed: float)
signal watch(index: int, id: String)
signal section(index: int, practice: bool)
signal moment_requested(time_ms: int, practice: bool)

const IssueText := preload("res://components/issue_text.gd")
const Tuning := preload("res://app/play_tuning.gd")
const Plot := preload("res://components/performance_plot.gd")
const UI := preload("res://pages/song_select/palette.gd")
const Take := preload("res://components/replay_export.gd")
const ReplaySeek := preload("res://pages/play/replay_seek.tscn")
var settings: Tuning
const History := preload("res://pages/play/results/board/history.tscn")
const Misses := preload("res://pages/play/review/misses.tscn")
const Trial := preload("res://pages/play/review/trial.tscn")
const OffsetPlot := preload("res://pages/play/review/offset_plot.tscn")
const Rating := preload("res://components/difficulty/rating_sheet.gd")
const ReplayComparison := preload("res://pages/play/review/replay_comparison.tscn")
var _sheet: Control
var _round: Node
var _trial: Control

func bind(sheet: Control, tuning: Tuning, round_source: Node = null) -> void:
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
	_sheet.action("trial.return", report.bind(result, false))
	_sheet.action("studio.reset", _trial.reset)

func _offsets(result: Dictionary) -> void:
	var data: RefCounted = _round.OffsetPlot()
	if not data:
		return
	_sheet.present("scatter.title", "scatter.hint", Vector2(1180, 856), false)
	var view := OffsetPlot.instantiate()
	_sheet.items.add_child(view)
	_sheet.dismissed.connect(view.queue_free, CONNECT_ONE_SHOT)
	view.present(data)
	_sheet.action("trial.return", report.bind(result, false), true)

func _rating(result: Dictionary) -> void:
	Rating.round_score(_sheet, result)
	_sheet.action("trial.return", report.bind(result, false), true)

func report(result: Dictionary, motion: bool) -> void:
	_end_trial()
	var hint := "studio.unsigned" if result.practice or result.watched else "studio.first"
	var sections: PackedInt32Array = result.get("sections", PackedInt32Array())
	_sheet.present("studio.report", hint, Vector2(1060, 850 if sections.is_empty() else 960), motion)
	if not result.practice and not result.watched and result.previous >= 0:
		_sheet.note.display("studio.comparison",
			[result.previous, result.score - result.previous, result.accuracy - result.personal])
	if not sections.is_empty():
		var row := Misses.instantiate()
		_sheet.items.add_child(row)
		row.present(sections, result.end, result.review)
		row.chosen.connect(_section)
	if not result.get("comparison", {}).is_empty():
		var comparison := ReplayComparison.instantiate()
		_sheet.items.add_child(comparison)
		comparison.present(result.comparison)
	var top: HBoxContainer = _sheet.row()
	_sheet.label(top, "studio.early", Plot.MINT, 26, [result.early])
	_sheet.label(top, "studio.median", UI.LIGHT, 26, [result.median])
	_sheet.label(top, "studio.late", UI.PINK, 26, [result.late])
	var bars := Plot.new()
	bars.histogram = result.histogram
	_sheet.items.add_child(bars)
	_sheet.label(_sheet.row(), "studio.precision", UI.MUTED, 19, [result.mean, result.spread, result.hits])
	_sheet.label(_sheet.row(), "studio.curve", UI.LIGHT, 22,
		[result.accuracy, result.get("star_system", "Neko"), UI.rating_text(UI.score_rating(result))])
	if result.has("performance"):
		var history := History.instantiate()
		_sheet.items.add_child(history)
		history.present(result)
		history.moment_requested.connect(_moment)
	else:
		var line := Plot.new()
		line.curve = result.curve
		_sheet.items.add_child(line)
	if result.get("score_warning", "") and result.warning:
		_sheet.status("studio.save_warnings", [IssueText.new(result.score_warning), IssueText.new(result.warning)])
	elif result.get("score_warning", ""):
		_sheet.status("%s · %s", [&"studio.score_failed", IssueText.new(result.score_warning)])
	elif result.warning:
		_sheet.status("studio.trace_error", [IssueText.new(result.warning)])
	if result.get("has_offsets", false) and _round:
		_sheet.action("scatter.title", _offsets.bind(result), true)
	if result.has("ssr"):
		_sheet.action("SSR   %.2f" % result.ssr[0], _rating.bind(result))
	if result.get("review", false) and _round:
		_sheet.action("trial.title", _try_changes.bind(result), true)
	if result.replay:
		_sheet.action("studio.watch", _view.bind(result.index, result.replay), true)
		Take.add(_sheet, result.replay)
	elif result.get("can_save_failure", false):
		Take.failure(_sheet, _round, func(id: String) -> void:
			result.replay = id
			report(result, false)
			_sheet.status("take.ready")
		)
	if result.get("suggestion") is int and result.suggestion != settings.value("song", result.chart):
		_sheet.action("studio.correct", _calibrate.bind(result.chart, result.suggestion), false, [result.suggestion])

func _moment(at: int, practice: bool) -> void:
	_sheet.close()
	moment_requested.emit(at, practice)

func _section(index: int, practice: bool) -> void:
	_sheet.close()
	section.emit(index, practice)

func _view(index: int, id: String) -> void:
	_sheet.close()
	watch.emit(index, id)

func _calibrate(chart: String, value: int) -> void:
	if settings.write({"song": value}, chart) == OK:
		_sheet.status("studio.corrected")
	else:
		_sheet.status("studio.save_error")
