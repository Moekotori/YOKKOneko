extends Control
## Common typography for the movable result panels. Draw only on a new
## snapshot, a language change or an interaction with this panel.
const UI := preload("res://pages/song_select/palette.gd")
const DIGITS := preload("res://themes/fonts/semibold.tres")
const ACCENT := Color("87c7d1")
const LIGHT := Color("e1e3e7")
const MUTED := Color("aaadb4")
const ERROR := Color("eda398")
const LINE := Color("ffffff1c")
const PAD := 24.0
var result: Dictionary
var stats: Dictionary
var _hint: Rect2

func present(snapshot: Dictionary) -> void:
	result = snapshot
	stats = result.get("performance", {})
	queue_redraw()

func _draw() -> void:
	if not result.is_empty():
		paint()

func paint() -> void:
	pass

func put(value: String, x: float, baseline: float, w: float, px := 22, tone := Color.WHITE,
		align := HORIZONTAL_ALIGNMENT_LEFT, number := false) -> void:
	var font: Font = DIGITS if number else get_theme_font("body", "Song")
	var width := font.get_string_size(value, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	var actual := clampi(floori(px * w / maxf(1.0, width)), mini(14, px), px)
	draw_string(font, Vector2(x, baseline), value, align, w, actual, tone)

func heading(key: String, width: float, help := "") -> void:
	var title := tr(key)
	var font := get_theme_font("strong", "Song")
	var length := font.get_string_size(title, HORIZONTAL_ALIGNMENT_LEFT, -1, 22).x
	var px := mini(22, floori(22 * width / maxf(1, length)))
	draw_string(font, Vector2(PAD, 39), title, HORIZONTAL_ALIGNMENT_LEFT, width, px, LIGHT)
	if help:
		var center := Vector2(PAD + minf(length, width) + 17, 31)
		draw_arc(center, 8, 0, TAU, 24, MUTED, 1.4, true)
		put("i", center.x - 8, 35, 16, 13, MUTED, HORIZONTAL_ALIGNMENT_CENTER, true)
		_hint = Rect2(center - Vector2(16, 16), Vector2(32, 32))
		accessibility_description = tr(help)

func _get_tooltip(at: Vector2) -> String:
	return accessibility_description if _hint.has_point(at) else ""

func rule(y: float) -> void:
	draw_line(Vector2(PAD, y), Vector2(size.x - PAD, y), LINE, 1.0)

func offset_text(timing: Dictionary) -> String:
	return "%+.1f ms" % timing.mean if timing.samples > 0 else "—"

func ur_text(timing: Dictionary) -> String:
	return "%.1f" % timing.ur if timing.samples >= 2 else "—"

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		queue_redraw()
