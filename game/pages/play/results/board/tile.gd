extends Control
## Common typography for the movable result panels. Draw only on a new
## snapshot, a language change or an interaction with this panel.
const UI := preload("res://pages/song_select/palette.gd")
const DIGITS := preload("res://themes/fonts/display.tres")
const MINT := Color("72ecd3")
const LILAC := Color("b7baff")
const LINE := Color("d5d9ff28")
const PAD := 24.0
var result: Dictionary
var stats: Dictionary
var _plate := UI.panel(Color("0e1124b5"), 13, Color("c4c8ff15"))

func present(snapshot: Dictionary) -> void:
	result = snapshot
	stats = result.get("performance", {})
	queue_redraw()

func _draw() -> void:
	draw_style_box(_plate, Rect2(Vector2.ZERO, size))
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

func rule(y: float) -> void:
	draw_line(Vector2(PAD, y), Vector2(size.x - PAD, y), LINE, 1.0)

func offset_text(timing: Dictionary) -> String:
	return "%+.1f ms" % timing.mean if timing.samples > 0 else "—"

func ur_text(timing: Dictionary) -> String:
	return "%.1f" % timing.ur if timing.samples >= 2 else "—"

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		queue_redraw()
