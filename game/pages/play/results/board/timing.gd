extends "res://pages/play/results/board/tile.gd"

func paint() -> void:
	heading("board.timing", 136)
	rule(55)
	if result.hits == 0:
		put(tr("studio.empty"), PAD, 150, size.x - 2 * PAD, 20, UI.MUTED, HORIZONTAL_ALIGNMENT_CENTER)
		return
	put(tr("studio.median") % result.median, 158, 38, size.x - 158 - PAD, 19, UI.MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	rule(113)
	rule(151)
	draw_dashed_line(Vector2(size.x / 2, 68), Vector2(size.x / 2, 189), UI.MUTED, 1, 4)
	var bars: PackedInt32Array = result.histogram
	var peak := 1
	for amount in bars:
		peak = maxi(peak, amount)
	var w := size.x - PAD * 2
	var step := w / maxi(1, bars.size())
	for i in bars.size():
		var height := 113.0 * bars[i] / peak
		var color := MINT if i < 20 else (UI.PINK if i > 20 else Color.WHITE)
		if height > 0:
			draw_rect(Rect2(PAD + step * i, 188 - height, step - 1.3, height), color)
	rule(189)
	put("−100 ms", PAD, 212, 95, 16, UI.MUTED)
	put("0", PAD, 212, w, 16, UI.MUTED, HORIZONTAL_ALIGNMENT_CENTER)
	put("+100 ms", PAD, 212, w, 16, UI.MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	put(tr("studio.early") % result.early, PAD, 248, w * 0.5, 19, MINT)
	put(tr("studio.late") % result.late, PAD + w * 0.5, 248, w * 0.5, 19, UI.PINK, HORIZONTAL_ALIGNMENT_RIGHT)
