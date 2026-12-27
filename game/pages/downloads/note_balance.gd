extends Control
## A tap/hold split is meaningful only when the catalog reported both counts.
const Style := preload("res://pages/downloads/style.gd")
const TAPS := Color("a3b6ff")
const HOLDS := Color("ff94b9")
var _taps := 0
var _holds := 0
var _slide: Tween
var _ratio := 0.0:
	set(value):
		_ratio = value
		queue_redraw()

func present(map: Dictionary, motion: bool) -> void:
	if _slide:
		_slide.kill()
	var total := int(map.get("notes", 0))
	_holds = int(map.get("holds", -1))
	var changing := visible
	visible = total > 0 and _holds >= 0 and _holds <= total
	if not visible:
		return
	_taps = total - _holds
	var target := float(_holds) / total
	_describe()
	if changing and motion:
		_slide = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_slide.tween_property(self, "_ratio", target, 0.2)
	else:
		_ratio = target
	queue_redraw()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and visible and _holds + _taps > 0:
		_describe()
		queue_redraw()

func _describe() -> void:
	accessibility_name = "%s %d    %s %d    %.1f%%" % [
		tr("download.taps"), _taps, tr("download.holds"), _holds, 100.0 * _holds / (_taps + _holds)]

func _draw() -> void:
	var total := _taps + _holds
	if total <= 0:
		return
	var center := Vector2(65, 66)
	var start := -PI * 0.5
	var split := start + TAU * _ratio
	# A divider only exists when both kinds of notes are present.
	var gap := minf(0.037, minf(_ratio, 1.0 - _ratio) * PI * 0.35)
	if _ratio > 0.0:
		draw_arc(center, 55, start + gap, split - gap, 112, HOLDS, 9, true)
	if _ratio < 1.0:
		draw_arc(center, 55, split + gap, start + TAU - gap, 112, TAPS, 9, true)
	var strong := get_theme_font("strong", "Song")
	var body := get_theme_font("body", "Song")
	var percent := "%.1f%%" % (100.0 * _holds / total)
	draw_string(strong, Vector2(17, 68), percent, HORIZONTAL_ALIGNMENT_CENTER, 96, 23, Style.TEXT)
	draw_string(body, Vector2(17, 90), "LN", HORIZONTAL_ALIGNMENT_CENTER, 96, 15, Style.DIM)
	_legend(38, TAPS, "download.taps", _taps, "note")
	_legend(94, HOLDS, "download.holds", _holds, "hold")
	draw_line(Vector2(179, 66), Vector2(size.x - 8, 66), Color("ffffff15"), 1)

func _legend(y: int, ink: Color, caption: String, count: int, glyph: String) -> void:
	Style.UI.icon(self, glyph, Vector2(190, y), 22, ink)
	draw_string(get_theme_font("body", "Song"), Vector2(216, y + 7), tr(caption),
		HORIZONTAL_ALIGNMENT_LEFT, size.x - 346, 20, Style.SECONDARY)
	draw_string(get_theme_font("strong", "Song"), Vector2(size.x - 141, y + 8), str(count),
		HORIZONTAL_ALIGNMENT_RIGHT, 132, 24, Style.TEXT)
