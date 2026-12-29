extends "res://pages/play/results/board/tile.gd"

const COLUMNS := [10, 71, 160, 385, 473, 593, 764, 878]

func paint() -> void:
	heading("board.lanes", 240, "board.lane_hint")
	put(tr("board.ur_hint"), 310, 39, size.x - 310 - PAD, 18, UI.MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	var headers := ["board.key", "board.samples", "board.offset", "UR", "board.best", "board.mistakes", "board.error_rate"]
	for i in headers.size():
		cell(i, tr(headers[i]) if i != 3 else "UR", 83, UI.MUTED, 18)
	rule(100)
	var lanes: Array = stats.get("lanes", [])
	var step := minf(76.0, (size.y - 110.0) / maxi(lanes.size(), 1))
	var limit := 10.0
	for lane: Dictionary in lanes:
		if lane.samples:
			limit = maxf(limit, absf(lane.mean))
	var zero := Vector2(222, 100)
	draw_line(zero, zero + Vector2(0, step * lanes.size()), LINE)
	var px := clampi(int(step * 0.66), 14, 22)
	for i in lanes.size():
		var lane: Dictionary = lanes[i]
		var y := 100.0 + step * (i + 0.5)
		var base := y + px * 0.34
		var note_color := MINT if lane.mean < 0 else (UI.PINK if lane.mean > 0 else Color.WHITE)
		if lane.samples:
			var tip := Vector2(zero.x + 42 * lane.mean / limit, y)
			draw_line(Vector2(zero.x, y), tip, note_color, minf(5, step * 0.2), true)
			draw_circle(tip, minf(4, step * 0.18), note_color, true, -1, true)
		put("S" if lane.scratch else "%02d" % (i + 1), PAD, base, 57, px, LILAC, HORIZONTAL_ALIGNMENT_LEFT, true)
		cell(1, str(lane.samples), base, Color.WHITE if lane.samples else UI.MUTED, px)
		cell(2, offset_text(lane), base, note_color if lane.samples else UI.MUTED, px)
		cell(3, ur_text(lane), base, Color.WHITE, px)
		cell(4, "%.1f%%" % lane.best if lane.judged else "—", base, MINT if lane.best >= 95 else UI.LIGHT, px)
		cell(5, "%d / %d" % [lane.errors, lane.judged] if lane.judged else "—", base, UI.LIGHT, px)
		cell(6, "%.1f%%" % lane.error_rate if lane.judged else "—", base, UI.PINK if lane.errors else UI.LIGHT, px)
		if i < lanes.size() - 1 and step > 25:
			rule(y + step / 2.0)

func cell(index: int, value: String, y: float, color: Color, px: int) -> void:
	var start: int = 268 if index == 2 and y > 100 else COLUMNS[index]
	put(value, start, y, COLUMNS[index + 1] - start - 4, px, color,
		HORIZONTAL_ALIGNMENT_LEFT if index == 0 else HORIZONTAL_ALIGNMENT_RIGHT)
