extends VBoxContainer
## Center short difficulty lists. Large lists scroll between their heading and the footer.
func _ready() -> void:
	resized.connect(_fit)
	%Options.minimum_size_changed.connect(_fit)
	%Tracks.minimum_size_changed.connect(_fit)
	%Status.visibility_changed.connect(_fit)
	%Status.minimum_size_changed.connect(_fit)
	%Balance.visibility_changed.connect(_fit)
	_fit()

func _fit() -> void:
	var gap := get_theme_constant("separation")
	var space := get_parent_control().size.y * (anchor_bottom - anchor_top)
	space -= $Header.get_combined_minimum_size().y + gap
	if %Status.visible:
		space -= %Status.get_combined_minimum_size().y + gap
	if %Balance.visible:
		space -= %Balance.get_combined_minimum_size().y + gap
	var content := 0.0
	if %Tracks.visible:
		content = %Tracks.custom_minimum_size.y
	elif %Options.visible:
		content = %Options.get_combined_minimum_size().y
	%List.custom_minimum_size.y = minf(content, maxf(0, floorf(space) - 2))

func refresh(tracks: bool) -> void:
	$Header.add_theme_constant_override("margin_left", 8 if tracks else 54)
	_fit()
