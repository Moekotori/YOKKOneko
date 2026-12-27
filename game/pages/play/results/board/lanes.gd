extends "res://pages/play/results/board/tile.gd"

const COLUMNS := [24, 110, 231, 373, 483, 621, 744, 860]

func present(snapshot: Dictionary) -> void:
	super(snapshot)
	tooltip_text = tr("board.lane_hint")

func paint() -> void:
	put(tr("board.lanes"), PAD, 40, 284, 26)
	put(tr("board.ur_hint"), 310, 39, size.x - 310 - PAD, 18, UI.MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	var headers := ["board.key", "board.samples", "board.offset", "UR", "board.best", "board.mistakes", "board.error_rate"]
	for i in headers.size():
		cell(i, tr(headers[i]) if i != 3 else "UR", 83, UI.MUTED, 18)
	rule(100)
	var lanes: Array = stats.get("lanes", [])
	var step := minf(68.0, (size.y - 118.0) / maxi(lanes.size(), 1))
	var px := clampi(int(step * 0.66), 14, 22)
	for i in lanes.size():
		var lane: Dictionary = lanes[i]
		var y := 105.0 + step * (i + 0.5)
		var base := y + px * 0.34
		if lane.errors:
			draw_rect(Rect2(PAD, y - step * 0.44, (size.x - PAD * 2) * lane.error_rate / 100.0, step * 0.88), Color(UI.PINK, 0.085))
		var note_color := MINT if lane.mean < 0 else (UI.PINK if lane.mean > 0 else Color.WHITE)
		cell(0, "S" if lane.scratch else str(i + 1), base, LILAC, px)
		cell(1, str(lane.samples), base, Color.WHITE if lane.samples else UI.MUTED, px)
		cell(2, offset_text(lane), base, note_color if lane.samples else UI.MUTED, px)
		cell(3, ur_text(lane), base, Color.WHITE, px)
		cell(4, "%.1f%%" % lane.best if lane.judged else "—", base, MINT if lane.best >= 95 else UI.LIGHT, px)
		cell(5, "%d / %d" % [lane.errors, lane.judged] if lane.judged else "—", base, UI.LIGHT, px)
		cell(6, "%.1f%%" % lane.error_rate if lane.judged else "—", base, UI.PINK if lane.errors else UI.LIGHT, px)
		if i < lanes.size() - 1 and step > 25:
			rule(y + step / 2.0)

func cell(index: int, value: String, y: float, color: Color, px: int) -> void:
	put(value, COLUMNS[index], y, COLUMNS[index + 1] - COLUMNS[index] - 4, px, color,
		HORIZONTAL_ALIGNMENT_LEFT if index == 0 else HORIZONTAL_ALIGNMENT_RIGHT)
