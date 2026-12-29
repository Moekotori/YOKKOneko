extends "res://pages/play/results/board/tile.gd"

@export_enum("score", "accuracy", "combo") var metric: int

func paint() -> void:
	var value: String
	var grade := ""
	var title: String
	match metric:
		0:
			title = tr("board.score")
			value = "%07d" % result.score
			grade = "F" if result.failure != "None" else result.get("grade", "")
		1:
			title = tr("board.accuracy")
			value = "—" if result.get("judged", -1) == 0 else "%.2f%%" % result.accuracy
		_:
			title = tr("board.combo")
			value = "%d×" % result.combo
	put(title, PAD, 36, size.x - 2 * PAD, 20, UI.LIGHT)
	if metric == 0:
		var space := 68.0 if grade == "SS" else 51.0
		var font := preload("res://themes/fonts/italic.tres")
		var w := size.x - PAD * 2 - space
		var px := mini(66, floori(66 * w / font.get_string_size(value, HORIZONTAL_ALIGNMENT_LEFT, -1, 66).x))
		draw_string(font, Vector2(PAD - 2, 103), value, HORIZONTAL_ALIGNMENT_LEFT, w + 6, px, Color.WHITE)
		draw_string(font, Vector2(PAD + w, 103), grade, HORIZONTAL_ALIGNMENT_RIGHT, space - 4,
				48 if grade == "SS" else 56, UI.RANKS.get(grade, UI.PINK))
	else:
		put(value, PAD, 103, size.x - 2 * PAD, 48, Color.WHITE, HORIZONTAL_ALIGNMENT_LEFT, true)
