extends HBoxContainer
## Shared by the radar footer and the compact view when MSD is unavailable.

func present(profile: Dictionary) -> void:
	var regular: String = profile.get("regular", "")
	var course: String = profile.get("reform", "") if regular.is_empty() else regular
	visible = not course.is_empty()
	$CourseLabel.text = "pattern.reform" if regular.is_empty() else "pattern.regular"
	$Course.text = _estimate(course)
	$LongNote.text = _estimate(profile.get("ln_dan", ""))

func _estimate(level: String) -> String:
	if level.is_empty():
		return "—"
	if level == "<0":
		return "pattern.below_zero"
	return level if level.begins_with("<") else "≈ " + level
