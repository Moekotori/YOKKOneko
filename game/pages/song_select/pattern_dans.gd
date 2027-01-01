extends GridContainer
## Shared by the radar footer and the compact view when MSD is unavailable.

var _available := 0.0

func _ready() -> void:
	for label in [$Mixed, $CourseLabel, $Course, $LongNoteLabel, $LongNote]:
		label.minimum_size_changed.connect(_fit)

func fit_width(available: float) -> void:
	_available = available
	_fit()

func _fit() -> void:
	if not $Mixed.visible or not $Course.visible or _available <= 0:
		columns = 6
		return
	# Keep each title with its tier on long dual ratings, including translations.
	var width := 5.0 * get_theme_constant("h_separation")
	for child: Control in get_children():
		width += child.get_combined_minimum_size().x
	columns = 3 if width > _available else 6

func present(profile: Dictionary) -> void:
	var regular: String = profile.get("regular", "")
	var course: String = profile.get("reform", "") if regular.is_empty() else regular
	var pending: bool = profile.get("dan_pending", false)
	var mixed: String = profile.get("mixed_route", "")
	visible = pending or not course.is_empty()
	$Mixed.visible = pending or not mixed.is_empty()
	$Mixed.text = "Mixed …" if pending else "Mixed"
	$CourseLabel.visible = not pending
	$CourseLabel.text = "pattern.reform" if regular.is_empty() else "pattern.regular"
	$Course.visible = not pending
	$Course.text = _estimate(course)
	$Separator.visible = not pending
	$LongNoteLabel.visible = not pending
	$LongNote.visible = not pending
	$LongNote.text = _estimate(profile.get("ln_dan", ""))
	_fit()

func _estimate(level: String) -> String:
	if level.is_empty():
		return "—"
	if level == "<0":
		return "pattern.below_zero"
	return level if level.begins_with("<") or level.begins_with(">") else "≈ " + level
