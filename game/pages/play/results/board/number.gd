extends "res://pages/play/results/board/tile.gd"

@export_enum("score", "accuracy", "combo") var metric: int

func paint() -> void:
	var value: String
	var grade := ""
	var title: String
	match metric:
		0:
			title = tr("board.score")
			if result.get("o2_score", -1) >= 0:
				title = "O2Jam    ·    YOKKO  %07d" % result.score
				value = "%07d" % result.o2_score
			else:
				value = "%07d" % result.score
			grade = "F" if result.failure != "None" else result.get("grade", "")
		1:
			title = tr("board.accuracy")
			value = "—" if result.get("judged", -1) == 0 else "%.2f%%" % result.accuracy
		_:
			title = tr("board.combo")
			value = "%d×" % result.combo
	put(title, PAD, 40, size.x - 2 * PAD, 19, MUTED)
	if metric == 0:
		var space := 67.0 if grade == "SS" else 50.0
		var w := size.x - PAD - space
		put(value, PAD - 1, 103, w, 59, Color.WHITE, HORIZONTAL_ALIGNMENT_LEFT, &"digits")
		put(grade, PAD + w, 103, space, 53, ERROR if grade == "F" else ACCENT, HORIZONTAL_ALIGNMENT_RIGHT, &"digits")
	else:
		put(value, PAD, 103, size.x - 2 * PAD, 42, LIGHT, HORIZONTAL_ALIGNMENT_LEFT, &"digits")
