extends Control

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
var _tween: Tween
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
	$Keys.enable(motion)
	if _chart != data.index:
		$Keys.reset(data.keys)
		_first = 0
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
	_refresh()

func _sort() -> void:
	_recent = not _recent
	_first = 0
	$Order.set_icon("history" if _recent else "sort")
	$Order.set_caption("select.by_time" if _recent else "select.by_score")
	_refresh()

func scroll(step: int) -> void:
	var target := clampi(_first + step, 0, maxi(0, _total - PAGE))
	if _first != target:
		_first = target
		_refresh()

func _refresh() -> void:
	var data: Dictionary = _catalog.Scores(_chart, _recent, _first, PAGE)
	_total = data.total
	$Keys.visible = _total == 0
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
		if row.mods:
			tooltip_text += "    ·    " + row.mods
	queue_redraw()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_drag = event.pressed
		_down = event.position.y
	elif event is InputEventMouseMotion:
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
		draw_string(body, Vector2(424, y + 36), _elapsed(row.played), HORIZONTAL_ALIGNMENT_RIGHT, 108, 16, UI.MUTED)
	if _total > PAGE:
		var height := float(PAGE * STEP - 7)
		draw_rect(Rect2(553, START, 3, height), Color("ffffff18"))
		draw_rect(Rect2(553, START + height * _first / _total, 3, height * PAGE / _total), Color(UI.PINK, 0.78 if _hover >= 0 else 0.33))
