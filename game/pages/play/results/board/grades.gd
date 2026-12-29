extends "res://pages/play/results/board/tile.gd"

const Ruler := preload("res://pages/play/judgement/ruler.gd")

func paint() -> void:
	heading("board.grades", 142)
	put(result.judgement, 154, 38, size.x - 154 - PAD, 18, UI.MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	rule(55)
	var rows: Array = []
	for row: Dictionary in result.grades:
		if not row.get("extra", false):
			rows.append(row)
	var step := minf(45, (size.y - 68.0) / maxi(1, rows.size()))
	var total := maxf(1, result.get("judged", result.get("resolved", 1)))
	for i in rows.size():
		var row: Dictionary = rows[i]
		var slot: int = row.get("slot", i)
		var tone: Color = Ruler.MISS if i == rows.size() - 1 else Ruler.COLORS[clampi(slot, 0, Ruler.COLORS.size() - 1)]
		var y := 61 + (i + 0.5) * step
		put(row.grade, PAD, y + 7, 105, 19, tone, HORIZONTAL_ALIGNMENT_LEFT, true)
		var start := Vector2(125, y)
		draw_line(start, start + Vector2(138, 0), LINE, 6, true)
		if row.count:
			draw_line(start, start + Vector2(clampf(138 * row.count / total, 2, 138), 0), tone, 6, true)
		put(str(row.count), 256, y + 7, size.x - 256 - PAD, 22, Color.WHITE, HORIZONTAL_ALIGNMENT_RIGHT, true)
