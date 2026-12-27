extends Control

signal score_requested(score: Dictionary)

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
var _entry_alpha := 1.0:
	set(value):
		_entry_alpha = value
		modulate.a = value * _uncovered
var _motion := true
var _shift: Tween
var _origins := PackedFloat32Array()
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
	_place_replays()
	mouse_exited.connect(func() -> void:
		_cancel_press()
		_highlight(-1)
	)

func zoom_preview(expanded: bool) -> void:
	$Keys.offset_top = -offset_top if expanded else 0.0
	$Keys.offset_right = 736.0 if expanded else _preview_width
	_place_replays()

func _place_replays() -> void:
	if _total:
		$Replays.position = Vector2(0, size.y + 4)
	else:
		var preview: Rect2 = $Keys.get_rect()
		$Replays.position = Vector2(preview.end.x + 8, preview.position.y)

func cover(progress: float) -> void:
	# The chart-entry fade can still be running when the user opens the radar.
	_uncovered = 1.0 - smoothstep(0.0, 0.19, progress)
	modulate.a = _entry_alpha * _uncovered
	visible = _uncovered > 0.0
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED if progress > 0.0 else MOUSE_BEHAVIOR_INHERITED

func clear() -> void:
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

func present(catalog: Node, data: Dictionary, motion: bool) -> void:
	_catalog = catalog
	_motion = motion
	$Keys.enable(motion)
	var fresh: bool = _chart != data.index
	if fresh:
		_cancel_press()
		$Keys.reset(data.get("lanes", data.keys), data.get("scratch", false))
		_first = 0
	var reveal := _chart < 0 and not (_tween and _tween.is_running())
	if not motion:
		if _tween:
			_tween.kill()
		position.x = 0.0
		_entry_alpha = 1.0
	elif reveal:
		_tween = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_tween.tween_property(self, "position:x", 0.0, 0.27).from(-13.0)
		_tween.tween_property(self, "_entry_alpha", 1.0, 0.25).from(0.0)
	_chart = data.index
	_refresh(reveal)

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

func _refresh(animate := false, reorder := false, direction := 0) -> void:
	var data: Dictionary = _catalog.Scores(_chart, _recent, _first, PAGE)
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
			_origins.append(_views[before].position.y - i * STEP if before >= 0 else float(direction * 18))
		_shift = create_tween()
		_shift.tween_method(_position_rows, 0.0, 1.0, 0.16 if direction else 0.36)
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
	_place_replays()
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
		tooltip_text = Time.get_datetime_string_from_unix_time(local, true)
		if row.best:
			tooltip_text = tr("select.personal_best") + "    ·    " + tooltip_text
		tooltip_text = _display_name() + "    ·    " + tooltip_text
		if row.get("judgement", ""):
			tooltip_text += "    ·    %s  %s" % [tr("keys.judgement"), row.judgement]
		if row.get("stars", 0) > 0:
			tooltip_text += "    ·    %s %.2f" % [row.star_system, row.stars]
		if row.mods:
			tooltip_text += "    ·    " + row.mods
		if row.get("replay", ""):
			tooltip_text += "\n" + tr("studio.watch")

func _row_at(point: Vector2) -> int:
	# The frontmost visible row may still be moving after a sort.
	for i in range(_rows.size() - 1, -1, -1):
		if _views[i].get_rect().has_point(point):
			return i
	return -1

func _cancel_press() -> void:
	_drag = false
	_press = -1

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

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if event.canceled:
			_cancel_press()
			return
		var index := _row_at(event.position)
		if event.pressed:
			_drag = true
			_down = event.position.y
			_press = index
		else:
			var open := _drag and _press == index and index >= 0 and absf(_down - event.position.y) < 10.0
			_cancel_press()
			if open:
				score_requested.emit(_rows[index])
	elif event is InputEventMouseMotion:
		if _drag and not (event.button_mask & MOUSE_BUTTON_MASK_LEFT):
			_cancel_press()
		if _drag and absf(_down - event.position.y) >= 10.0:
			_press = -1
		if _drag and absf(_down - event.position.y) > 38:
			scroll(1 if _down > event.position.y else -1)
			_down = event.position.y
		_highlight(_row_at(event.position))

func _position_rows(amount: float) -> void:
	for i in _rows.size():
		var at := Vector2(0, i * STEP)
		if amount < 1.0:
			var progress := clampf((amount - i * 0.041) / 0.74, 0.0, 1.0)
			at += Vector2(0.0 if _origins[i] != 0 else -14.0, _origins[i]) * ((1.0 - progress) ** 3)
		_views[i].position = at
