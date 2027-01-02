extends "res://pages/play/results/board/tile.gd"

const Ruler := preload("res://pages/play/judgement/ruler.gd")

func paint() -> void:
	heading("board.grades", 120)
	put(result.judgement, 152, 38, size.x - 152 - PAD, 16, MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	rule(55)
	var rows: Array = []
	for row: Dictionary in result.grades:
		if not row.get("extra", false):
			rows.append(row)
	var step := minf(45, (size.y - 68.0) / maxi(1, rows.size()))
	var total: int = result.get("judged", result.get("resolved", 0))
	for i in rows.size():
		var row: Dictionary = rows[i]
		var slot: int = row.get("slot", i)
		var tone: Color = Ruler.MISS if i == rows.size() - 1 else Ruler.COLORS[clampi(slot, 0, Ruler.COLORS.size() - 1)]
		var y := 61 + (i + 0.5) * step
		draw_rect(Rect2(PAD, y - 4, 8, 8), tone)
		put(row.grade, PAD + 20, y + 7, 112, 18, LIGHT)
		put(str(row.count), 158, y + 7, 80, 21, Color.WHITE, HORIZONTAL_ALIGNMENT_RIGHT, &"strong")
		var share := "%.1f%%" % (row.count * 100.0 / total) if total > 0 else "—"
		put(share, 243, y + 7, size.x - PAD - 243, 17, MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
