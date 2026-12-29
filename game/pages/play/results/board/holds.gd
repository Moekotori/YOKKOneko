extends "res://pages/play/results/board/tile.gd"

func paint() -> void:
	heading("board.holds", 215, "board.hold_hint")
	var sampled: bool = stats.has("press") and (stats.press.samples or stats.release.samples
		or stats.missed_heads or stats.missed_tails or stats.early_drops or stats.regrips or stats.inside)
	var info := tr("board.in_hold") % [stats.inside_errors, stats.inside] if sampled else ""
	if result.get("rescues", -1) >= 0:
		info = tr("results.rescues") % result.rescues + ("      ·      " + info if info else "")
	put(info, 278, 39, size.x - 278 - PAD, 19, UI.MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	rule(55)
	if not sampled:
		var empty := "studio.empty" if result.get("holds", 0) > 0 else "board.no_holds"
		put(tr(empty), PAD, 178, size.x - PAD * 2, 21, UI.MUTED, HORIZONTAL_ALIGNMENT_CENTER)
		return
	edge(tr("board.press"), stats.press, 105)
	edge(tr("board.release"), stats.release, 152)
	rule(180)
	var names := ["board.head_miss", "board.tail_miss", "board.drops", "board.grip"]
	var values := [stats.missed_heads, stats.missed_tails, stats.early_drops, stats.regrips]
	var width := (size.x - PAD * 2) / 4.0
	for i in 4:
		var x := PAD + i * width
		put(tr(names[i]), x, 219, width - 12, 18, UI.MUTED)
		put(str(values[i]), x, 267, width - 12, 35, UI.PINK if values[i] > 0 and i != 3 else Color.WHITE,
			HORIZONTAL_ALIGNMENT_LEFT, true)

func edge(label: String, timing: Dictionary, y: float) -> void:
	put(label, PAD, y, 125, 21, UI.LIGHT)
	put(offset_text(timing), 153, y, 153, 24, MINT if timing.mean < 0 else (UI.PINK if timing.mean > 0 else Color.WHITE))
	put("UR   " + ur_text(timing), 332, y, 147, 21)
	put(tr("studio.early") % timing.early, 482, y, 122, 18, UI.MUTED)
	put(tr("studio.late") % timing.late, 617, y, 119, 18, UI.MUTED)
	put("n = %d" % timing.samples, 735, y, size.x - PAD - 735, 19, UI.LIGHT, HORIZONTAL_ALIGNMENT_RIGHT)
