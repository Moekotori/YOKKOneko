extends Control
## One selection owns the report until it is closed. Present saved values
## immediately and fill in the breakdown without restarting the entrance.
signal watch_requested(path: String)
signal copy_mods(preset: String)
signal rival_requested(index: int, path: String)

const Overlay := preload("res://pages/play/results/overlay.tscn")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const ScoreRow := preload("res://pages/song_select/score_row.gd")
const Actions := preload("res://pages/song_select/score_details.gd")
var _actions: Actions
var _overlay: Control
var _reader := preload("res://bridge/ScoreReviewBridge.cs").new()
var _first := Vector2.ZERO
var _last := Vector2.ZERO
var _row: Dictionary
var _snapshot: Dictionary
var _catalog: Node
var _motion := false
var player_name := ""

func bind(sheet: Control) -> void:
	add_child(_reader)
	_reader.Loaded.connect(_loaded)
	_actions = Actions.new(sheet)
	_actions.copy_mods.connect(func(preset: String) -> void:
		close()
		copy_mods.emit(preset))
	_actions.rival_requested.connect(func(index: int, path: String) -> void:
		close()
		rival_requested.emit(index, path))

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	_first = first
	_last = last
	if _overlay:
		_overlay.fit_safe_area(first, last)

func present(row: Dictionary, chart: Dictionary, cover: Texture2D, catalog: Node, motion: bool) -> void:
	if not _overlay:
		_overlay = Overlay.instantiate()
		add_child(_overlay)
		_overlay.fit_safe_area(_first, _last)
		_overlay.card.leave_requested.connect(_back)
		_overlay.card.watch_requested.connect(_watch)
		_overlay.card.analysis_requested.connect(_more)
	_row = row
	_catalog = catalog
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

func _more() -> void:
	_actions.present(_row, _snapshot.title, _motion, _snapshot.index, _catalog)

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
	_row = {}
	_snapshot = {}
	_catalog = null

func handle(event: InputEvent) -> bool:
	if _overlay.card.editing_layout():
		return _overlay.card.editor_input(event)
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_XBUTTON1:
		_back()
		return true
	if event is InputEventKey and event.pressed:
		if event.keycode == KEY_ESCAPE:
			if not event.echo:
				_back()
			return true
		return _overlay.card.navigate(event)
	return false
