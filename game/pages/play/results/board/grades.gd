extends "res://pages/play/results/board/tile.gd"

const Ruler := preload("res://pages/play/judgement/ruler.gd")

func paint() -> void:
	put(tr("board.grades"), PAD, 39, 152, 24)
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
		put(row.grade, PAD, y + 7, 126, 19, tone)
		draw_rect(Rect2(155, y - 3, 97, 6), LINE)
		draw_rect(Rect2(155, y - 3, 97 * clampf(row.count / total, 0, 1), 6), tone)
		put(str(row.count), 256, y + 7, size.x - 256 - PAD, 22, Color.WHITE, HORIZONTAL_ALIGNMENT_RIGHT, true)
