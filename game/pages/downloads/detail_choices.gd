extends VBoxContainer
## Give short lists more artwork. Packs use the full width of the track area.
func refresh(tracks: bool) -> void:
	var count := %Options.get_child_count()
	var split := 0.46
	if tracks:
		split = 0.40
	elif count < 4:
		split = 0.54
	elif count > 5:
		split = 0.41
	%Banner.anchor_bottom = split
	anchor_top = split
	%Overview.anchor_top = split
	%Count.visible = not %Count.text.is_empty() and (tracks or count > 1)
	align_summary()

func align_summary() -> void:
	%Overview.visible = %Stats.visible or %Balance.visible
	anchor_right = 0.538 if %Overview.visible else 0.932

func reserve_footer(height: float) -> void:
	offset_bottom = -height - 13.0 if height > 0 else -offset_top
	%Overview.offset_bottom = offset_bottom
