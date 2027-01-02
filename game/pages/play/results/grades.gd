extends Control
## Name, count, order and all scoring exceptions come from the completed judgement.

const Row := preload("res://pages/play/results/grade_row.tscn")

func present(result: Dictionary) -> void:
	$Rule.text = result.judgement
	$Message.text = result.get("history_status", "")
	$Message.visible = not $Message.text.is_empty()
	var summary := PackedStringArray()
	if result.get("holds", 0) > 0 and result.get("no_release", false):
		summary.append(tr("results.no_release"))
	if not result.get("mines_enabled", true):
		summary.append(tr("results.no_mines"))
	if result.get("ex_score", -1) >= 0:
		summary.append("EX  %d" % result.ex_score)
	if not result.get("score_details", []).is_empty():
		summary.append(tr("judge.score_details") % Array(result.score_details))
	elif result.get("ticks", 0) > 0:
		summary.append(tr("results.ticks") % result.ticks)
	if result.get("max_jam", -1) >= 0:
		summary.append("MAX JAM  %d" % result.max_jam)
	if result.get("rescues", -1) >= 0:
		summary.append(tr("results.rescues") % result.rescues)
	var used := 0
	for row: Dictionary in result.grades:
		if row.get("extra", false):
			if row.grade == "MISS":
				summary.append(tr("results.empty_press") % row.count)
			elif row.grade != "MINE":
				summary.append("%s  %d" % [row.grade, row.count])
			continue
		if used == $Rows.get_child_count():
			$Rows.add_child(Row.instantiate())
		var view := $Rows.get_child(used)
		view.show()
		view.present(row, result.get("judged", 0), result.get("by_bpm", false))
		used += 1
	for i in range(used, $Rows.get_child_count()):
		$Rows.get_child(i).hide()
	if result.get("mines", 0) + result.get("avoided", 0) > 0:
		summary.append(tr("results.mines") % [result.mines, result.avoided])
	var text := "    ·    ".join(summary)
	var font: Font = $Summary.get_theme_font("font")
	var width := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, 18).x
	$Summary.add_theme_font_size_override("font_size", 16 if width > $Summary.size.x else 18)
	$Summary.text = text
	$Summary.visible = not text.is_empty()
	size.y = $Summary.offset_bottom if $Summary.visible else $Rows.offset_bottom
