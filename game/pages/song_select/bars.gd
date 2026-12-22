extends Control

signal shelf_changed(index: int)
signal keys_changed(keys: int)
signal close_pack
const UI := preload("res://pages/song_select/palette.gd")
var _shelf := 0
var _mode := 0
var _slide: Tween
var _switch: Tween
var _focus_x := 123.0:
	set(value):
		_focus_x = value
		$Header.queue_redraw()
var _focus_width := 79.0:
	set(value):
		_focus_width = value
		$Header.queue_redraw()
var _key_x := 405.0:
	set(value):
		_key_x = value
		$Search.queue_redraw()
var _base := UI.panel(Color("101229d9"), 29, Color("d4cfff1c"), 1, Color("05061847"), 8)
var _focus := UI.panel(Color("101229ef"), 29, UI.PINK, 2, Color("ff77aa38"), 9)
var _pill := UI.panel(Color("ff84ab3d"), 25, Color("ff84ab51"))
var _line := UI.panel(UI.PINK, 3, Color.TRANSPARENT, 0, Color("ff6b9f5e"), 9)
var motion := true
@onready var query := $Search/Query
@onready var player := $Footer/Player
@onready var _shelves := [$Header/All, $Header/Favourites, $Header/Recent, $Header/Packs]
@onready var _keys := [$Search/Any, $Search/Four, $Search/Seven]

func _ready() -> void:
	$Header.draw.connect(_header)
	$Footer.draw.connect(_footer)
	$Search.draw.connect(_search)
	$Clock.timeout.connect(_clock)
	query.focus_entered.connect($Search.queue_redraw)
	query.focus_exited.connect($Search.queue_redraw)
	$Header/PackBack.pressed.connect(close_pack.emit)
	for i in _shelves.size():
		_shelves[i].pressed.connect(shelf_changed.emit.bind(i))
	for i in 3:
		_keys[i].pressed.connect(keys_changed.emit.bind([0, 4, 7][i]))
	$Header/All.active = true
	$Search/Any.active = true
	_clock()

func enter() -> void:
	if not motion:
		return
	var reveal := create_tween().set_parallel().set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUART)
	reveal.tween_property($Header, "position:y", 0.0, 0.3).from(-22.0)
	reveal.tween_property($Footer, "position:y", size.y - 90, 0.34).from(size.y - 66)
	reveal.tween_property($Search, "position:y", 99.0, 0.33).from(77.0)
	reveal.tween_property(self, "modulate:a", 1.0, 0.22).from(0.0)

func pack_mode(browsing: bool, name_text: String) -> void:
	$Header/PackBack.visible = not name_text.is_empty()
	$Header/PackBack/Name.text = name_text
	var width: float = get_theme_font("strong", "Song").get_string_size(name_text, HORIZONTAL_ALIGNMENT_LEFT, -1, 21).x
	$Header/PackBack.size.x = minf(width + 110, 590)
	$Search/Sort.set_icon("sliders" if browsing else "sort")
	$Search/Sort.tooltip_text = "select.pack_filter" if browsing else "select.sort"
	query.placeholder_text = "select.find_pack" if browsing else "select.find"
	$Footer/Start.set_caption("OPEN" if browsing else "")
	$Footer/Start.font_size = 39 if browsing else 40
	$Footer/Start.tooltip_text = "select.open_pack" if browsing else "select.start"
	$Footer/Back.tooltip_text = "select.back_packs" if name_text else "select.home"

func filters(shelf: int, keys: int, sort: int) -> void:
	var mode := 1 if keys == 4 else (2 if keys == 7 else 0)
	for i in _shelves.size():
		_shelves[i].active = i == shelf
	for i in 3:
		_keys[i].active = i == mode
	$Search/Sort.active = sort > 0
	if _shelf != shelf:
		_shelf = shelf
		if _slide:
			_slide.kill()
		var to: float = _shelves[shelf].position.x
		var width: float = _shelves[shelf].size.x
		if motion:
			_slide = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
			_slide.tween_property(self, "_focus_x", to, 0.26)
			_slide.tween_property(self, "_focus_width", width, 0.26)
		else:
			_focus_x = to
			_focus_width = width
	if _mode != mode:
		_mode = mode
		if _switch:
			_switch.kill()
		var to := 405.0 + 82.0 * mode
		if motion:
			_switch = create_tween().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
			_switch.tween_property(self, "_key_x", to, 0.22)
		else:
			_key_x = to

func _clock() -> void:
	var t := Time.get_time_dict_from_system()
	$Header/Time.text = "%02d:%02d" % [t.hour, t.minute]
	var full := get_window().mode in [Window.MODE_FULLSCREEN, Window.MODE_EXCLUSIVE_FULLSCREEN]
	$Header/Fullscreen.set_icon("shrink" if full else "expand")

func _header() -> void:
	var node := $Header
	var w: float = node.size.x
	node.draw_rect(Rect2(0, 0, w, 71), Color("101126e5"))
	node.draw_line(Vector2(0, 71), Vector2(w, 71), Color("c6c6fd1c"), 1.0)
	node.draw_colored_polygon(PackedVector2Array([Vector2(_focus_x + 16, 0), Vector2(_focus_x + _focus_width + 18, 0), Vector2(_focus_x + _focus_width, 71), Vector2(_focus_x - 3, 71)]), Color("ff8caf13"))
	node.draw_style_box(_line, Rect2(_focus_x, 67, _focus_width, 4))
	for x in [505, w - 192]:
		node.draw_line(Vector2(x, 21), Vector2(x, 50), Color("d5d2ff38"), 1.5)
	var center := Vector2(w - 135.5, 35.5)
	node.draw_arc(center, 22.8, 0, PI * 1.26, 43, UI.PINK, 2.5, true)
	node.draw_arc(center, 22.8, PI * 1.285, TAU, 27, Color("84e7fc"), 2.5, true)

func _search() -> void:
	var node := $Search
	node.draw_style_box(_focus if query.has_focus() else _base, Rect2(0, 0, 650, 62))
	UI.icon(node, "search", Vector2(32, 31), 26, UI.PINK if query.has_focus() else UI.MUTED)
	node.draw_style_box(_pill, Rect2(_key_x, 5, 78, 52))
	node.draw_style_box(_base, Rect2(675, 0, 62, 62))

func _footer() -> void:
	var node := $Footer
	var w: float = node.size.x
	node.draw_rect(Rect2(0, 0, w, 90), Color("0e1025f5"))
	node.draw_line(Vector2(0, 0), Vector2(w, 0), Color("c8caff34"), 1.0)
	node.draw_line(Vector2(320, 28), Vector2(320, 62), Color("d5d2ff38"), 1.3)
	node.draw_texture_rect(UI.FACETS, Rect2(w - 531, 0, 531, 90), false, Color(1, 1, 1, 0.038))
