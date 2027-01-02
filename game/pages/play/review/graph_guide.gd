extends Control
## A transient pointer readout. Only this layer redraws while inspecting a plot.
var _bounds: Rect2
var _at: Vector2
var _caption := ""
var _crosshair := false
var _background := StyleBoxFlat.new()

func _ready() -> void:
	mouse_filter = MOUSE_FILTER_IGNORE
	_background.bg_color = Color("101318f5")
	_background.set_corner_radius_all(6)
	var graph := get_parent() as Control
	graph.mouse_exited.connect(clear)
	graph.hidden.connect(clear)
	graph.resized.connect(clear)
	graph.focus_exited.connect(clear)

func show_at(bounds: Rect2, at: Vector2, caption: String, crosshair := false) -> void:
	_bounds = bounds
	_at = at
	_caption = caption
	_crosshair = crosshair
	queue_redraw()

func clear() -> void:
	if not _caption.is_empty():
		_caption = ""
		queue_redraw()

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
	var x := _at.x + 16 if _at.x + width + 16 <= size.x else _at.x - width - 16
	var y := _at.y - 51 if _at.y > _bounds.position.y + 50 else _at.y + 16
	var box := Rect2(clampf(x, 0, size.x - width), minf(y, _bounds.end.y - 36), width, 36)
	draw_style_box(_background, box)
	draw_string(font, box.position + Vector2(0, 24), _caption, HORIZONTAL_ALIGNMENT_CENTER, width, 17, ink)
