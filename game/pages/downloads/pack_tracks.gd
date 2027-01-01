extends Control
## Only draw visible songs, retaining the selected row and scroll offset when returning.
signal chosen(position: int)
const Style := preload("res://pages/downloads/style.gd")
const UI := preload("res://pages/song_select/palette.gd")
const HEIGHT := 61
var _tracks: Array = []
var _hover := -1
var _down := -1
var _selected := 0
var _pending := -1
@onready var _viewport := get_parent() as ScrollContainer

func _ready() -> void:
	_viewport.get_v_scroll_bar().value_changed.connect(_scroll)
	_viewport.resized.connect(queue_redraw)
	focus_entered.connect(queue_redraw)
	focus_exited.connect(queue_redraw)
	mouse_exited.connect(func() -> void:
		_hover = -1
		queue_redraw())

func _scroll(_position: float) -> void:
	_down = -1
	_hover = -1
	queue_redraw()

func present(tracks: Array) -> void:
	_tracks = tracks
	_selected = 0
	_hover = -1
	_down = -1
	_pending = -1
	visible = not tracks.is_empty()
	custom_minimum_size.y = tracks.size() * HEIGHT
	queue_redraw()

func loading(position: int) -> void:
	_pending = position
	queue_redraw()

func context(title: String) -> Dictionary:
	return {"title": title, "position": _selected, "total": _tracks.size(),
		"previous": _adjacent(-1), "next": _adjacent(1)}

func _adjacent(delta: int) -> int:
	for i in range(_selected + delta, -1 if delta < 0 else _tracks.size(), delta):
		if _tracks[i].get("available", false):
			return i
	return -1

func move_to(row: int) -> void:
	if row < 0 or row >= _tracks.size() or not _tracks[row].get("available", false):
		return
	_selected = row
	_follow()
	_open(row)

func _follow() -> void:
	_hover = -1
	_viewport.scroll_vertical = clampi(_viewport.scroll_vertical,
		(_selected + 1) * HEIGHT - int(_viewport.size.y), _selected * HEIGHT)
	queue_redraw()

func _open(row: int) -> void:
	if row >= 0 and row < _tracks.size() and _tracks[row].get("available", false) and row != _pending:
		_selected = row
		chosen.emit(row)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion:
		var row := floori(event.position.y / HEIGHT)
		if row != _hover:
			_hover = row
			queue_redraw()
	elif event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		var row := floori(event.position.y / HEIGHT)
		if event.pressed:
			_down = row
		elif row == _down:
			_down = -1
			_open(row)
		accept_event()
	elif event.is_action_pressed("ui_accept"):
		_open(_selected)
		accept_event()
	elif event.is_action_pressed("ui_down", true) or event.is_action_pressed("ui_up", true):
		var next := _selected + (1 if event.is_action_pressed("ui_down", true) else -1)
		if next < 0 or next >= _tracks.size():
			return
		_selected = next
		_follow()
		accept_event()

func tooltip_anchor() -> Rect2:
	return Rect2(0, _hover * HEIGHT, size.x, HEIGHT) if _hover >= 0 and _hover < _tracks.size() else Rect2()

func _get_tooltip(at_position: Vector2) -> String:
	var row := floori(at_position.y / HEIGHT)
	if row < 0 or row >= _tracks.size():
		return ""
	var track: Dictionary = _tracks[row]
	return track.title + "\n" + track.artist

func _draw() -> void:
	var font := get_theme_font("body", "Song")
	var normal := get_theme_default_font()
	var first := maxi(0, _viewport.scroll_vertical / HEIGHT)
	var last := mini(_tracks.size(), first + ceili(_viewport.size.y / HEIGHT) + 1)
	for i in range(first, last):
		var y := i * HEIGHT
		var song: Dictionary = _tracks[i]
		var hot := i == _hover or (has_focus(true) and _selected == i)
		if hot or _pending == i:
			draw_rect(Rect2(0, y, size.x - 12, HEIGHT), Color("ffffff0e"))
			if _pending == i:
				draw_string(font, Vector2(size.x - 52, y + 38), "…", HORIZONTAL_ALIGNMENT_LEFT, 36, 22, Style.ACCENT)
			elif song.get("available", false):
				UI.icon(self, "forward", Vector2(size.x - 39, y + 30), 21, Style.ACCENT)
		var artist_x := size.x * 0.61
		draw_string(font, Vector2(0, y + 38), "%02d" % (i + 1), HORIZONTAL_ALIGNMENT_CENTER, 46,
			19, Style.ACCENT if hot else Style.DIM)
		draw_string(font, Vector2(75, y + 38), song.title, HORIZONTAL_ALIGNMENT_LEFT, artist_x - 100, 22, Style.TEXT)
		draw_string(normal, Vector2(artist_x, y + 38), song.artist, HORIZONTAL_ALIGNMENT_LEFT,
			size.x - artist_x - 80, 20, Style.SECONDARY)
		draw_line(Vector2(0, y + HEIGHT - 1), Vector2(size.x - 20, y + HEIGHT - 1), Color("ffffff10"), 1)
