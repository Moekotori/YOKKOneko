extends Control
## The small range uses the same centre and scale as the interactive ruler.
const UI := preload("res://pages/song_select/palette.gd")
const Ruler := preload("res://pages/play/judgement/ruler.gd")
const CENTER := 402.0
const HALF := 96.0
var _bar := UI.panel(Color.WHITE, 3)
var _background := UI.panel(Color.TRANSPARENT, 10)
var _color: Color
var _start: float
var _end: float
var _highlight := false

func display(window: Dictionary, limit: float, color: Color) -> void:
	_color = color
	_bar.bg_color = color
	_start = CENTER - HALF * window.active_early / limit
	_end = CENTER + HALF * window.active_late / limit
	$Name.self_modulate = color
	$Name.text = window.grade
	$Early.text = Ruler.ms(window.early)
	$Late.text = Ruler.ms(window.late) if window.late > 0 else "—"
	if window.active_late == 0:
		$Effective.text = "−" + Ruler.ms(window.active_early)
	elif is_equal_approx(window.active_early, window.active_late):
		$Effective.text = "±" + Ruler.ms(window.active_early)
	else:
		$Effective.text = "−%s / +%s" % [Ruler.ms(window.active_early), Ruler.ms(window.active_late)]
	$Effective.add_theme_font_size_override("font_size", 17 if $Effective.text.length() > 18 else 20)
	$Effective.tooltip_text = tr("judge.breaks") if window.breaks else tr("judge.combo")
	queue_redraw()

func highlight(active: bool) -> void:
	if _highlight != active:
		_highlight = active
		queue_redraw()

func _draw() -> void:
	var y := size.y * 0.5
	_background.bg_color = Color(_color, 0.11) if _highlight else Color("ffffff06")
	draw_style_box(_background, Rect2(Vector2.ZERO, size))
	draw_circle(Vector2(20, y), 4, _color, true, -1, true)
	if _highlight:
		draw_circle(Vector2(20, y), 8, Color(_color, 0.22), true, -1, true)
	draw_line(Vector2(CENTER - HALF, y), Vector2(CENTER + HALF, y), Color("ffffff16"), 3, true)
	draw_style_box(_bar, Rect2(_start, y - 3, _end - _start, 6))
	draw_line(Vector2(CENTER, y - 7), Vector2(CENTER, y + 7), Color("ffffffaa"), 1.5, true)
