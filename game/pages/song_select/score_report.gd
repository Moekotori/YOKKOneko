extends Control
## One selection owns the report until it is closed. Present saved values
## immediately and fill in the breakdown without restarting the entrance.
signal watch_requested(path: String)

const Overlay := preload("res://pages/play/results/overlay.tscn")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const ScoreRow := preload("res://pages/song_select/score_row.gd")
const ReplayExport := preload("res://components/replay_export.gd")
const Kind := preload("res://components/notifications/card.gd").Kind
var _overlay: Control
var _reader := preload("res://bridge/ScoreReviewBridge.cs").new()
var _first := Vector2.ZERO
var _last := Vector2.ZERO
var _exporter: ReplayExport
var _row: Dictionary
var _snapshot: Dictionary
var _motion := false
var player_name := ""

func _ready() -> void:
	add_child(_reader)
	_reader.Loaded.connect(_loaded)

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	_first = first
	_last = last
	if _overlay:
		_overlay.fit_safe_area(first, last)

func present(row: Dictionary, chart: Dictionary, cover: Texture2D, catalog: Node, motion: bool,
		tuning: ReplayExport.Tuning = null) -> void:
	_exporter = ReplayExport.new(catalog, chart.index, tuning)
	if not _overlay:
		_overlay = Overlay.instantiate()
		add_child(_overlay)
		# Input follows tree order even when the notice draws above the full-screen card.
		move_child($ExportNotice, -1)
		_overlay.fit_safe_area(_first, _last)
		_overlay.card.leave_requested.connect(_back)
		_overlay.card.watch_requested.connect(_watch)
		_overlay.card.export_button.pressed.connect(_export_replay)
	_row = row
	_motion = motion
	var path := ScoreRow.path_for(row)
	var name_on_card := player_name
	if row.has("file") and not row.local:
		name_on_card = row.player if row.player else str(row.name).get_basename()
	_overlay.card.set_player_name(name_on_card)
	_snapshot = chart.merged(row, true)
	_snapshot.merge({
		"history": true, "can_watch": not path.is_empty(), "practice": false,
		"history_status": "select.score_loading" if path else "select.score_no_replay",
		"grade": "F" if row.get("failed", false) else row.get("grade", ""),
		"grades": [], "judgement": row.get("judgement", ""),
		"layout": chart.get("layout", "%dK" % chart.keys),
		"end": chart.get("end_ms", chart.get("length", 0) * 1000),
		"stars": row.get("stars", 0.0), "star_system": row.get("star_system", ""),
		"unit": row.get("unit", "unrated")
	}, true)
	if chart.get("taps", -1) >= 0 and chart.get("holds", -1) >= 0:
		_snapshot.objects = chart.taps + chart.holds
	if not visible:
		PageTurn.forward(self, motion)
		show()
	_overlay.present(_snapshot, "", cover, motion)
	if path:
		_reader.Read(catalog, chart.index, path)

func _loaded(data: Dictionary) -> void:
	if data.is_empty():
		_snapshot.history_status = "select.score_unavailable"
		_snapshot.can_watch = false
	else:
		_snapshot.merge(data, true)
		_snapshot.history_status = ""
		_snapshot.recomputed = _row.has("file") or _row.score != data.score
		# The ranking and headline use the source score, even across scoring systems.
		for field in ["score", "combo", "accuracy", "grade"]:
			if _row.has(field) and (field == "grade" or _row[field] >= 0):
				_snapshot[field] = _row[field]
		if _row.get("failed", false):
			_snapshot.grade = "F"
	_overlay.card.present(_snapshot, false, "", _motion)

func set_cover(index: int, texture: Texture2D) -> void:
	if visible and _snapshot.index == index and texture:
		_overlay.set_cover(texture)

func _export_replay() -> void:
	var archived := _row.has("file")
	_exporter.start(_overlay.card.export_button, _row.file if archived else _row.replay,
			archived, _export_finished.bind(_snapshot))

func _export_finished(message: String, fields: Array, snapshot: Dictionary) -> void:
	if is_same(snapshot, _snapshot):
		$ExportNotice.post(message, fields, Kind.SUCCESS if message == "take.saved" else Kind.ERROR)

func _watch() -> void:
	var path := ScoreRow.path_for(_row)
	close()
	watch_requested.emit(path)

func _back() -> void:
	if visible:
		PageTurn.back(self, _motion)
		close()

func close() -> void:
	if not visible:
		return
	_reader.Cancel()
	hide()
	_exporter = null
	_row = {}
	_snapshot = {}
	$ExportNotice.clear()

func handle(event: InputEvent) -> bool:
	if _overlay.card.editing_layout():
		return _overlay.card.editor_input(event)
	if not event.is_pressed():
		return false
	if (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_XBUTTON1) or \
			(event is InputEventKey and event.keycode == KEY_ESCAPE):
		if not event.is_echo() and not _overlay.card.back_to_summary():
			_back()
		return true
	return event is InputEventKey and _overlay.card.navigate(event)
