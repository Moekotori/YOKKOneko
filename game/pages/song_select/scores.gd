extends Control

signal score_requested(score: Dictionary)
signal menu_requested(score: Dictionary, point: Vector2)
signal menu_invalidated
signal watch_requested(path: String)

const PageTurn := preload("res://components/transitions/page_turn.gd")
const ScoreRow := preload("res://pages/song_select/score_row.gd")
const ROW_SCENE := preload("res://pages/song_select/score_row.tscn")
const PAGE := 8
const STEP := 68
var _catalog: Node
var _chart := -1
var _recent := false
var _first := 0
var _total := 0
var _rows: Array = []
var _hover := -1
var _down := 0.0
var _drag := false
var _press := -1
var _tween: Tween
var _uncovered := 1.0
var read_rankings: Callable
var _play_pressed := false
var _entry_alpha := 1.0:
	set(value):
		_entry_alpha = value
		modulate.a = value * _uncovered
var _motion := true
var _shift: Tween
var _origins := PackedVector2Array()
var _views: Array[ScoreRow] = []
var _avatar: Texture2D
var _player_name := ""
@onready var _preview_width: float = $Keys.size.x

func set_avatar(texture: Texture2D) -> void:
	_avatar = texture
	for view in _views:
		view.set_avatar(texture)

func set_player_name(value: String) -> void:
	_player_name = value
	for view in _views:
		view.set_player_name(_display_name())
	_highlight(-1)

func _display_name() -> String:
	return tr("profile.player") if _player_name.is_empty() else _player_name

func _ready() -> void:
	hidden.connect(menu_invalidated.emit)
	mouse_exited.connect(func() -> void:
		_cancel_press()
		_highlight(-1)
	)

func zoom_preview(expanded: bool) -> void:
	# The outgoing larger rectangle also covers the chart info that changes underneath it.
	if not expanded:
		PageTurn.popover($Keys, _motion)
	$Keys.offset_top = -offset_top if expanded else 0.0
	$Keys.offset_right = 736.0 if expanded else _preview_width
	if expanded:
		PageTurn.popover($Keys, _motion)

func refresh_rankings() -> void:
	if _chart >= 0 and _catalog:
		_refresh(true, true, 0, true)

func cover(progress: float) -> void:
	# The chart-entry fade can still be running when the user opens the radar.
	_uncovered = 1.0 - smoothstep(0.0, 0.19, progress)
	modulate.a = _entry_alpha * _uncovered
	visible = _uncovered > 0.0
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED if progress > 0.0 else MOUSE_BEHAVIOR_INHERITED

func clear() -> void:
	menu_invalidated.emit()
	_cancel_press()
	if _shift:
		_shift.kill()
	for view in _views:
		view.hide()
	_chart = -1
	_rows = []
	_first = 0
	_total = 0
	$Keys.reset(4)

func enable_motion(enabled: bool) -> void:
	$Keys.enable(enabled)
	if _motion == enabled:
		return
	_motion = enabled
	for i in _views.size():
		_views[i].enable_motion(enabled, i == _hover)
	if not enabled:
		if _tween:
			_tween.kill()
		if _shift:
			_shift.kill()
		position.x = 0.0
		_entry_alpha = 1.0
		_position_rows(1.0)

func present(catalog: Node, data: Dictionary, motion: bool) -> void:
	_catalog = catalog
	enable_motion(motion)
	var fresh: bool = _chart != data.index
	if fresh:
		_cancel_press()
		$Keys.reset(data.get("lanes", data.keys), data.get("scratch", false))
		_first = 0
	var settled := not (_tween and _tween.is_running())
	var reveal := _chart < 0 and settled
	if motion and reveal:
		_tween = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_tween.tween_property(self, "position:x", 0.0, 0.27).from(-13.0)
		_tween.tween_property(self, "_entry_alpha", 1.0, 0.25).from(0.0)
	elif motion and fresh and settled:
		# Quick repeats swap data without restarting a fade on every key.
		_tween = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_tween.tween_property(self, "_entry_alpha", 1.0, 0.16).from(0.54)
	_chart = data.index
	_refresh(reveal, false, 0, not fresh)

func current_order() -> String:
	if _total < 2:
		return ""
	return "select.by_time" if _recent else "select.by_score"

func sort_scores(recent: bool) -> void:
	if _recent == recent:
		return
	_recent = recent
	_first = 0
	_refresh(true, true)

func scroll(step: int) -> void:
	var target := clampi(_first + step, 0, maxi(0, _total - PAGE))
	if _first != target:
		var distance := signi(target - _first)
		_first = target
		_refresh(true, false, distance)

func _refresh(animate := false, reorder := false, direction := 0, only_if_changed := false) -> void:
	var data: Dictionary
	if read_rankings.is_valid():
		data = read_rankings.call(_chart, _recent, _first, PAGE)
	elif _catalog.has_method("DisplayScores"):
		data = _catalog.DisplayScores(_chart, _recent, _first, PAGE)
	else:
		data = _catalog.Scores(_chart, _recent, _first, PAGE)
	if only_if_changed and _total == data.total and _rows == data.rows:
		return
	menu_invalidated.emit()
	var last := maxi(0, data.total - PAGE)
	if _first > last:
		_first = last
		_refresh(animate, reorder, direction, only_if_changed)
		return
	if _press >= 0 and (direction != 0 or reorder or _press >= data.rows.size() or _rows[_press] != data.rows[_press]):
		_press = -1
	_total = data.total
	if _total:
		$Keys.button_pressed = false
	$Keys.visible = _total == 0
	if _shift:
		_shift.kill()
	var animate_rows := animate and _motion and _total > 0
	if animate_rows:
		_origins.clear()
		for i in data.rows.size():
			var before := _rows.find(data.rows[i]) if reorder else -1
			var origin := Vector2(0, direction * 18) if direction else Vector2(-14, 0)
			if before >= 0:
				# Background arrivals must not slide an old hit target across another rank.
				# Only an explicit sort carries cards between rows.
				if only_if_changed:
					origin = Vector2(_views[i].position.x if before == i else 9.0, 0)
				else:
					origin = _views[before].position - Vector2(0, i * STEP)
			_origins.append(origin)
		_shift = create_tween()
		var duration := 0.16 if direction else 0.21 if only_if_changed else 0.36
		_shift.tween_method(_position_rows, 0.0, 1.0, duration)
	_rows = data.rows
	while _views.size() < _rows.size():
		var view := ROW_SCENE.instantiate() as ScoreRow
		add_child(view)
		view.set_player_name(_display_name())
		if _avatar:
			view.set_avatar(_avatar)
		move_child(view, _views.size())
		_views.append(view)
	for i in _views.size():
		if i < _rows.size():
			_views[i].present(_rows[i], 0 if _recent else _first + i + 1, _motion)
		else:
			_views[i].hide()
	_position_rows(0.0 if animate_rows else 1.0)
	size.y = _rows.size() * STEP if _total else $Keys.offset_bottom
	mouse_filter = MOUSE_FILTER_STOP if _total else MOUSE_FILTER_IGNORE
	_highlight(-1)

func _highlight(index: int) -> void:
	if _hover == index:
		return
	if _hover >= 0 and _hover < _views.size():
		_views[_hover].highlight(false)
	_hover = index
	tooltip_text = ""
	if index >= 0 and index < _rows.size():
		_views[index].highlight(true)
		var row: Dictionary = _rows[index]
		var local: int = row.played + Time.get_time_zone_from_system().bias * 60
		tooltip_text = _views[index].display_name()
		if row.best:
			tooltip_text += "  ·  " + tr("select.personal_best")
		if row.has("game"):
			tooltip_text += "  ·  " + row.game
			if row.rival:
				tooltip_text += "  ·  " + tr("race.guest")
		if row.played > 0:
			tooltip_text += "\n" + Time.get_datetime_string_from_unix_time(local, true)
		var settings := PackedStringArray()
		if row.get("judgement", ""):
			settings.append("%s  %s" % [tr("keys.judgement"), row.judgement])
		if row.get("stars", 0) > 0:
			settings.append("%s %.2f" % [row.star_system, row.stars])
		if row.mods:
			settings.append(row.mods)
		if not settings.is_empty():
			tooltip_text += "\n" + "  ·  ".join(settings)
		if _views[index].playback_path():
			tooltip_text += "\n" + tr("studio.watch")

func tooltip_anchor() -> Rect2:
	return _views[_hover].get_rect() if _hover >= 0 and _hover < _rows.size() else Rect2()

func _row_at(point: Vector2) -> int:
	# The frontmost visible row may still be moving after a sort.
	for i in range(_rows.size() - 1, -1, -1):
		if _views[i].get_rect().has_point(point):
			return i
	return -1

func _release_row() -> void:
	if _press >= 0:
		_views[_press].highlight(_hover == _press)
		_press = -1

func _cancel_press() -> void:
	_drag = false
	_release_row()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		for view in _views:
			if _player_name.is_empty():
				view.set_player_name(_display_name())
			view.queue_redraw()
		_highlight(-1)
	if what in [NOTIFICATION_DISABLED, NOTIFICATION_APPLICATION_FOCUS_OUT,
			NOTIFICATION_WM_WINDOW_FOCUS_OUT, NOTIFICATION_APPLICATION_PAUSED]:
		_cancel_press()
		menu_invalidated.emit()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_RIGHT:
		accept_event()
		if event.pressed and not event.canceled:
			_cancel_press()
			var index := _row_at(event.position)
			if index >= 0:
				menu_requested.emit(_rows[index], get_global_transform() * event.position)
		return
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if event.canceled:
			_cancel_press()
			return
		var index := _row_at(event.position)
		if event.pressed:
			_drag = true
			_down = event.position.y
			_press = index
			if index >= 0:
				_views[index].highlight(true, true)
			_play_pressed = index >= 0 and _views[index].over_play(event.position - _views[index].position)
		else:
			var open := _drag and _press == index and index >= 0 and absf(_down - event.position.y) < 10.0
			var play: bool = open and _play_pressed and _views[index].over_play(event.position - _views[index].position)
			_cancel_press()
			if play:
				watch_requested.emit(_views[index].playback_path())
			elif open:
				score_requested.emit(_rows[index])
	elif event is InputEventMouseMotion:
		if _drag and not (event.button_mask & MOUSE_BUTTON_MASK_LEFT):
			_cancel_press()
		if _drag and absf(_down - event.position.y) >= 10.0:
			_release_row()
		if _drag and absf(_down - event.position.y) > 38:
			scroll(1 if _down > event.position.y else -1)
			_down = event.position.y
		_highlight(_row_at(event.position))

func _position_rows(amount: float) -> void:
	for i in _rows.size():
		var at := Vector2(0, i * STEP)
		if amount < 1.0:
			var progress := clampf((amount - i * 0.041) / 0.74, 0.0, 1.0)
			at += _origins[i] * ((1.0 - progress) ** 3)
		_views[i].position = at
