extends Control
## Keep the rank on the score baseline, including double-letter grades.

func present(grade: String) -> void:
	accessibility_name = grade
	queue_redraw()

func _draw() -> void:
	var grade := accessibility_name
	if grade.is_empty():
		return
	var font := get_theme_font("digits", "Song")
	var px := 100 if grade == "SS" else 110
	var color := Color("eda398") if grade == "F" else Color("87c7d1")
	draw_string(font, Vector2(0, 106), grade, HORIZONTAL_ALIGNMENT_RIGHT, size.x, px, color)
