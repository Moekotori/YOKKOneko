extends "res://pages/play/results/board/tile.gd"

func present(snapshot: Dictionary) -> void:
	super(snapshot)
	tooltip_text = tr("board.hold_hint")

func paint() -> void:
	put(tr("board.holds"), PAD, 40, 300, 26)
	var info := tr("board.in_hold") % [stats.get("inside_errors", 0), stats.get("inside", 0)]
	if result.get("rescues", -1) >= 0:
		info = tr("results.rescues") % result.rescues + "      ·      " + info
	put(info, 278, 39, size.x - 278 - PAD, 19, UI.MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	rule(57)
	if not stats.has("press") or result.get("holds", 0) == 0 and not stats.press.samples and not stats.missed_heads:
		put(tr("board.no_holds"), PAD, 178, size.x - PAD * 2, 21, UI.MUTED, HORIZONTAL_ALIGNMENT_CENTER)
		return
	edge(tr("board.press"), stats.press, 105)
	edge(tr("board.release"), stats.release, 152)
	rule(180)
	var names := ["board.head_miss", "board.tail_miss", "board.drops", "board.grip"]
	var values := [stats.missed_heads, stats.missed_tails, stats.early_drops, stats.regrips]
	var width := (size.x - PAD * 2) / 4.0
	for i in 4:
		var x := PAD + i * width
		put(tr(names[i]), x, 217, width - 12, 18, UI.MUTED)
		put(str(values[i]), x, 267, width - 12, 35, UI.PINK if values[i] > 0 and i != 3 else Color.WHITE,
			HORIZONTAL_ALIGNMENT_LEFT, true)

func edge(label: String, timing: Dictionary, y: float) -> void:
	put(label, PAD, y, 125, 21, LILAC)
	put(offset_text(timing), 153, y, 153, 24, MINT if timing.mean < 0 else (UI.PINK if timing.mean > 0 else Color.WHITE))
	put("UR   " + ur_text(timing), 332, y, 147, 21)
	put(tr("studio.early") % timing.early, 482, y, 122, 18, UI.MUTED)
	put(tr("studio.late") % timing.late, 617, y, 119, 18, UI.MUTED)
	put("n = %d" % timing.samples, 735, y, 124, 19, UI.LIGHT, HORIZONTAL_ALIGNMENT_RIGHT)
