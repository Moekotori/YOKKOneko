extends "res://pages/play/results/board/tile.gd"

@export_enum("score", "accuracy", "combo") var metric: int

func paint() -> void:
	var value: String
	var tone := Color.WHITE
	var title: String
	match metric:
		0:
			title = tr("board.score")
			value = "%07d" % result.score
			tone = MINT
			var grade: String = "F" if result.failure != "None" else result.get("grade", "")
			put(grade, size.x - 94, 40, 70, 26, UI.RANKS.get(grade, UI.PINK), HORIZONTAL_ALIGNMENT_RIGHT, true)
		1:
			title = tr("board.accuracy")
			value = "—" if result.get("judged", -1) == 0 else "%.2f%%" % result.accuracy
		_:
			title = tr("board.combo")
			value = "%d×" % result.combo
	put(title, PAD, 40, size.x - 2 * PAD, 21, UI.MUTED)
	put(value, PAD - 1, 106, size.x - 2 * PAD, 54 if metric == 0 else 45, tone, HORIZONTAL_ALIGNMENT_LEFT, true)
