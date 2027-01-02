extends Control
## A transient pointer readout. Only this layer redraws while inspecting a plot.
var _bounds: Rect2
var _at: Vector2
var _caption := ""
var _crosshair := false
var _background := StyleBoxFlat.new()
@onready var _fade := preload("res://components/motion/response.gd").new(self, _opacity)

func _opacity() -> void:
	modulate.a = _fade.amount

func _ready() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	_opacity()
	_background.bg_color = Color("101318f5")
	_background.set_corner_radius_all(6)
	var graph := get_parent() as Control
	graph.mouse_exited.connect(dismiss)
	graph.hidden.connect(clear)
	graph.resized.connect(clear)
	graph.focus_exited.connect(clear)

func show_at(bounds: Rect2, at: Vector2, caption: String, crosshair := false) -> void:
	if _caption.is_empty():
		_fade.move(1.0, 0.10)
	_bounds = bounds
	_at = at
	_caption = caption
	_crosshair = crosshair
	queue_redraw()

func dismiss() -> void:
	# Fade the last cached canvas commands without sampling the graph again.
	if not _caption.is_empty():
		_caption = ""
		_fade.move(0.0, 0.11)

func clear() -> void:
	_caption = ""
	_fade.reset()

func _draw() -> void:
	if _caption.is_empty():
		return
	var ink := Color("a5dce5")
	draw_line(Vector2(_at.x, _bounds.position.y), Vector2(_at.x, _bounds.end.y), Color(ink, 0.62), 1.5)
	if _crosshair:
		draw_line(Vector2(_bounds.position.x, _at.y), Vector2(_bounds.end.x, _at.y), Color(ink, 0.35))
		draw_circle(_at, 5, ink, false, 1.5, true)
	var font := get_theme_font("strong", "Song")
	var width := minf(size.x, ceilf(font.get_string_size(_caption, HORIZONTAL_ALIGNMENT_LEFT, -1, 17).x) + 26)
	var x := _at.x - width * 0.5
	var y := _at.y - 51 if _at.y >= 51 else _at.y + 16
	var box := Rect2(clampf(x, 0, size.x - width), minf(y, _bounds.end.y - 36), width, 36)
	draw_style_box(_background, box)
	draw_string(font, box.position + Vector2(0, 24), _caption, HORIZONTAL_ALIGNMENT_CENTER, width, 17, ink)
