extends GridContainer
## Shared by the radar, the compact preview and the result heading.

@export var compact := false
var _available := 0.0

func _ready() -> void:
	if compact:
		$CourseLabel.uppercase = true
		$LongNoteLabel.uppercase = true
		for label: Label in [$CourseLabel, $LongNoteLabel]:
			label.add_theme_font_size_override("font_size", 17)
		for label: Label in [$Course, $LongNote]:
			label.add_theme_font_size_override("font_size", 20)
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
	var ln: String = profile.get("ln_dan", "")
	var show_ln := not pending and (not compact or not ln.is_empty())
	$Separator.visible = show_ln
	$LongNoteLabel.visible = show_ln
	$LongNote.visible = show_ln
	$LongNote.text = _estimate(ln)
	_fit()

func _estimate(level: String) -> String:
	if level.is_empty():
		return "—"
	if level == "<0":
		return "pattern.below_zero"
	return level if level.begins_with("<") or level.begins_with(">") else "≈ " + level
