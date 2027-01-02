extends Control
## The standings share one heading and one background across all visible plays.

const UI := preload("res://pages/song_select/palette.gd")
const TYPE := preload("res://pages/song_select/bar_type.tres")
const HEADER := 38
const STEP := 64
const COMBO_END := 320
const ACCURACY_END := 424
const SCORE_END := 558
const MUTED := Color("a4a5ac")
const MINT := Color("76e5d5")
var _panel := UI.panel(Color("19191df7"), 9)
var _scores := false
var _recordings := false

func present(rows: Array) -> void:
	_scores = false
	_recordings = false
	for row: Dictionary in rows:
		if row.has("file"):
			_recordings = true
		else:
			_scores = true
	visible = not rows.is_empty()
	queue_redraw()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		queue_redraw()

func _draw() -> void:
	draw_style_box(_panel, Rect2(Vector2.ZERO, size))
	draw_line(Vector2(16, HEADER), Vector2(size.x - 16, HEADER), Color("ffffff24"))
	draw_string(TYPE, Vector2(20, 25), tr("stats.title"), HORIZONTAL_ALIGNMENT_LEFT, 205, 16, MUTED)
	_column(tr("select.combo"), COMBO_END, 84)
	var caption := tr("select.accuracy") if _scores else tr("select.by_source")
	if _scores and _recordings:
		caption += " / " + tr("select.by_source")
	_column(caption, ACCURACY_END, 96)
	_column(tr("select.by_score"), SCORE_END, 110)

func _column(text: String, end: int, width: int) -> void:
	var natural := TYPE.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, 15).x
	var scale_x := minf(1.0, width / maxf(1.0, natural))
	draw_set_transform(Vector2(end - natural * scale_x, 25), 0.0, Vector2(scale_x, 1))
	draw_string(TYPE, Vector2.ZERO, text, HORIZONTAL_ALIGNMENT_LEFT, -1, 15, MUTED)
	draw_set_transform(Vector2.ZERO)
