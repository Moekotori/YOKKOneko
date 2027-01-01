extends Control
## Keep the rank on the score baseline, including double-letter grades.

const UI := preload("res://pages/song_select/palette.gd")

func present(grade: String) -> void:
	accessibility_name = grade
	queue_redraw()

func _draw() -> void:
	var grade := accessibility_name
	if grade.is_empty():
		return
	var font := get_theme_font("grade", "Song")
	var px := 116 if grade == "SS" else 130
	var color := Color(UI.RANKS.get(grade, UI.PINK))
	draw_string(font, Vector2(0, 130), grade, HORIZONTAL_ALIGNMENT_RIGHT,
			size.x - px * 0.11, px, color.lightened(0.14))
