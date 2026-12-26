extends Control

signal watch(id: String)

const UI := preload("res://pages/song_select/palette.gd")
const LAUREL := preload("res://pages/song_select/laurel.svg")
const PAGE := 7
const STEP := 67
const START := 52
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
var _motion := true
var _shift: Tween
var _origins := PackedFloat32Array()
var _reflow := 1.0:
	set(value):
		_reflow = value
		queue_redraw()
var _normal := UI.panel(Color("17192b95"), 13, Color("d7cfff0d"))
var _best := UI.panel(Color("332939c5"), 13, Color("ffdf8933"))
var _over := UI.panel(Color("ced9ff1c"), 13)

func _ready() -> void:
	$Order.pressed.connect(_sort)
	$Less.pressed.connect(scroll.bind(-1))
	$More.pressed.connect(scroll.bind(1))
	mouse_exited.connect(func() -> void:
		_drag = false
		_highlight(-1)
	)

func clear() -> void:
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
		$Keys.reset(data.get("lanes", data.keys), data.get("scratch", false))
		_first = 0
	if fresh or not motion:
		if _tween:
			_tween.kill()
		if motion:
			_tween = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
			_tween.tween_property(self, "position:x", 0.0, 0.27).from(-13.0)
			_tween.tween_property(self, "modulate:a", 1.0, 0.25).from(0.0)
		else:
			position.x = 0.0
			modulate.a = 1.0
	_chart = data.index
	_refresh(fresh)

func _sort() -> void:
	_recent = not _recent
	_first = 0
	$Order.set_icon("history" if _recent else "sort")
	$Order.set_caption("select.by_time" if _recent else "select.by_score")
	_refresh(true, true)

func scroll(step: int) -> void:
	var target := clampi(_first + step, 0, maxi(0, _total - PAGE))
	if _first != target:
		var distance := signi(target - _first)
		_first = target
		_refresh(true, false, distance)

func _refresh(animate := false, reorder := false, direction := 0) -> void:
	var data: Dictionary = _catalog.Scores(_chart, _recent, _first, PAGE)
	_total = data.total
	$Keys.visible = _total == 0
	if _shift:
		_shift.kill()
	_reflow = 1.0
	if animate and _motion and _total:
		_origins.clear()
		for i in data.rows.size():
			var before := _rows.find(data.rows[i]) if reorder else -1
			_origins.append((before - i) * STEP if before >= 0 else float(direction * 18))
		_shift = create_tween()
		_shift.tween_property(self, "_reflow", 1.0, 0.16 if direction else 0.36).from(0.0)
	_rows = data.rows
	$Order.visible = _total > 1
	$Less.visible = _first > 0
	$More.visible = _first + PAGE < _total
	size.y = START + (_rows.size() * STEP if _total else 123)
	_highlight(-1)
	queue_redraw()

func _highlight(index: int) -> void:
	if _hover == index:
		return
	_hover = index
	tooltip_text = ""
	if index >= 0 and index < _rows.size():
		var row: Dictionary = _rows[index]
		var local: int = row.played + Time.get_time_zone_from_system().bias * 60
		tooltip_text = Time.get_datetime_string_from_unix_time(local, true)
		tooltip_text += "    ·    " + row.get("judgement", "Neko")
		if row.get("stars", 0) > 0:
			tooltip_text += "    ·    %s %.2f" % [row.star_system, row.stars]
		if row.mods:
			tooltip_text += "    ·    " + row.mods
		if row.get("replay", ""):
			tooltip_text += "\n" + tr("studio.watch")
	queue_redraw()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		var index := floori((event.position.y - START) / STEP)
		if event.pressed:
			_press = index
		elif _drag and _press == index and index >= 0 and index < _rows.size() and absf(_down - event.position.y) < 10.0:
			var id: String = _rows[index].get("replay", "")
			if not id.is_empty():
				watch.emit(id)
		_drag = event.pressed
		_down = event.position.y
	elif event is InputEventMouseMotion:
		if _drag and absf(_down - event.position.y) >= 10.0:
			_press = -1
		if _drag and absf(_down - event.position.y) > 38:
			scroll(1 if _down > event.position.y else -1)
			_down = event.position.y
		_highlight(floori((event.position.y - START) / STEP))

func _elapsed(timestamp: int) -> String:
	var elapsed := maxi(0, int(Time.get_unix_time_from_system()) - timestamp)
	if elapsed < 60:
		return tr("select.now")
	for unit in [[31536000, "select.years"], [2592000, "select.months"], [86400, "select.days"], [3600, "select.hours"], [60, "select.minutes"]]:
		if elapsed >= unit[0]:
			return tr(unit[1]) % floori(elapsed / float(unit[0]))
	return ""

func _number(value: int) -> String:
	var s := str(value)
	var cut := s.length() - 3
	while cut > 0:
		s = s.insert(cut, ",")
		cut -= 3
	return s

func _draw() -> void:
	var strong := get_theme_font("strong", "Song")
	var body := get_theme_font("body", "Song")
	var title := tr("select.scores")
	UI.icon(self, "trophy", Vector2(21, 21), 27, UI.PINK)
	draw_string(strong, Vector2(46, 29), title, HORIZONTAL_ALIGNMENT_LEFT, -1, 22)
	var w := strong.get_string_size(title, HORIZONTAL_ALIGNMENT_LEFT, -1, 22).x
	draw_string(body, Vector2(59 + w, 28), str(_total), HORIZONTAL_ALIGNMENT_LEFT, -1, 18, UI.MUTED)
	if _total == 0:
		draw_line(Vector2(1, 49), Vector2(433, 49), Color("cecfff32"), 1.0)
		draw_string(body, Vector2(6, 83), tr("select.unplayed"), HORIZONTAL_ALIGNMENT_LEFT, 500, 20, UI.MUTED)
	for i in _rows.size():
		var row: Dictionary = _rows[i]
		var y := float(START + i * STEP)
		if _reflow < 1.0:
			var progress := clampf((_reflow - i * 0.041) / 0.74, 0.0, 1.0)
			var remaining := (1.0 - progress) ** 3
			draw_set_transform(Vector2(-24.0 * remaining, _origins[i] * remaining))
		var rect := Rect2(0, y, 548, 60)
		draw_style_box(_best if row.best else _normal, rect)
		if _hover == i:
			draw_style_box(_over, rect)
		if row.best:
			draw_texture_rect(LAUREL, Rect2(7, y + 6, 63, 50), false)
		UI.rank(self, row.grade, Vector2(38, y + 29), 31 if row.best else 33)
		draw_string(strong, Vector2(81, y + 38), _number(row.score), HORIZONTAL_ALIGNMENT_LEFT, 144, 24)
		draw_string(body, Vector2(209, y + 37), "%.2f%%" % row.accuracy, HORIZONTAL_ALIGNMENT_CENTER, 108, 21, UI.LIGHT)
		draw_string(body, Vector2(325, y + 37), "%dx" % row.combo, HORIZONTAL_ALIGNMENT_CENTER, 101, 21, UI.LIGHT)
		var trace: bool = not str(row.get("replay", "")).is_empty()
		draw_string(body, Vector2(416, y + 36), _elapsed(row.played), HORIZONTAL_ALIGNMENT_RIGHT, 94 if trace else 116, 16, UI.MUTED)
		if trace:
			draw_colored_polygon(PackedVector2Array([Vector2(522, y + 23), Vector2(534, y + 30), Vector2(522, y + 37)]), UI.PINK)
	draw_set_transform(Vector2.ZERO)
	if _total > PAGE:
		var height := float(PAGE * STEP - 7)
		draw_rect(Rect2(553, START, 3, height), Color("ffffff18"))
		draw_rect(Rect2(553, START + height * _first / _total, 3, height * PAGE / _total), Color(UI.PINK, 0.78 if _hover >= 0 else 0.33))
