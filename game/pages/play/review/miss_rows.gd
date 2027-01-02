extends Control
## A page of three time ranges. Replay and practice always follow the selected row.

signal picked(index: int)
signal chosen(index: int, practice: bool)

const UI := preload("res://pages/song_select/palette.gd")
const Response := preload("res://components/motion/response.gd")
const INSET := 24.0
const ROW_HEIGHT := 58
const VISIBLE_ROWS := 3
var _first := 0
var _selected := -1
var _hover := -1
var _sections := PackedInt32Array()
var _emphasis: Array[Response] = []
@onready var _actions_in := preload("res://components/motion/reveal.gd").new($Options)

func _ready() -> void:
	for row in VISIBLE_ROWS:
		_emphasis.append(Response.new(self))
	visibility_changed.connect(_visibility)
	$Options/Watch.pressed.connect(func() -> void: chosen.emit(_selected, false))
	$Options/Practice.pressed.connect(func() -> void: chosen.emit(_selected, true))
	mouse_exited.connect(highlight.bind(-1))

func present(items: PackedInt32Array, can_watch: bool) -> void:
	_sections = items
	_first = 0
	_selected = -1
	_hover = -1
	$Options/Watch.disabled = not can_watch
	custom_minimum_size.y = mini(VISIBLE_ROWS, items.size() / 3) * ROW_HEIGHT + 18

func select(index: int) -> void:
	var changed := _selected >= 0 and index != _selected
	_selected = index
	var page := _first
	if index < _first or index >= _first + VISIBLE_ROWS:
		_first = mini(index / VISIBLE_ROWS * VISIBLE_ROWS, maxi(0, _sections.size() / 3 - VISIBLE_ROWS))
	$Options.position.y = (index - _first) * ROW_HEIGHT + 4
	if changed:
		_actions_in.play(0.42, 0.13)
	_blend(changed and page == _first)
	queue_redraw()

func _visibility() -> void:
	_hover = -1
	if is_visible_in_tree():
		_blend(false)

func _blend(animate: bool) -> void:
	for row in VISIBLE_ROWS:
		var index := _first + row
		var level := 1.0 if index == _selected else (0.54 if index == _hover else 0.0)
		_emphasis[row].move(level, 0.14, animate)

func highlight(index: int) -> void:
	if _hover != index:
		_hover = index
		_blend(true)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		highlight(_first + floori(event.position.y / ROW_HEIGHT))
	elif (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed) or (event is InputEventScreenTouch and event.pressed):
		var index := _first + floori(event.position.y / ROW_HEIGHT)
		if index < mini(_first + VISIBLE_ROWS, _sections.size() / 3):
			accept_event()
			picked.emit(index)

func _draw() -> void:
	var font := get_theme_font("body", "Song")
	for index in range(_first, mini(_first + VISIBLE_ROWS, _sections.size() / 3)):
		var i := index * 3
		var light := _emphasis[index - _first].amount
		var y := (index - _first) * ROW_HEIGHT
		var text := UI.clock_ms(_sections[i])
		if _sections[i + 1] > _sections[i]:
			text += "  –  " + UI.clock_ms(_sections[i + 1])
		var ink := Color("b4b8c1").lerp(Color("f2f3f6"), light)
		var selected := smoothstep(0.54, 1.0, light)
		var accent := Color("949aa6").lerp(Color("eda398"), selected)
		if light > 0:
			draw_rect(Rect2(INSET, y + 2, size.x - 2 * INSET, ROW_HEIGHT - 4), Color(1, 1, 1, 0.052 * light))
		if selected > 0:
			draw_rect(Rect2(INSET, y + 2, 3, ROW_HEIGHT - 4), Color(Color("eda398"), selected))
		draw_string(font, Vector2(44, y + 36), "%02d" % (index + 1), HORIZONTAL_ALIGNMENT_LEFT, 65, 18, accent)
		draw_string(font, Vector2(118, y + 36), text, HORIZONTAL_ALIGNMENT_LEFT, 352, 20, ink)
		draw_string(font, Vector2(480, y + 36), "× %d" % _sections[i + 2], HORIZONTAL_ALIGNMENT_LEFT, 105, 20, accent)
