extends RefCounted
## 4K, 7K and 9K already have editable rows. Keep the other widths independent
## of both the turntable and double-play banks, even when lane counts coincide.
const WIDTHS := [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20]
const EXTRA := ["1K", "2K", "3K", "5K", "6K", "8K", "10K", "11K", "12K", "13K", "14K",
	"15K", "16K", "17K", "18K", "19K", "20K"]
const LEFT := [KEY_Q, KEY_W, KEY_E, KEY_R, KEY_T, KEY_A, KEY_S, KEY_D, KEY_F, KEY_G]
const RIGHT := [KEY_H, KEY_J, KEY_K, KEY_L, KEY_SEMICOLON, KEY_Y, KEY_U, KEY_I, KEY_O, KEY_P]

static func defaults(base: Dictionary) -> Dictionary:
	var rows := base.duplicate()
	for id: String in EXTRA:
		var width := id.to_int()
		var half := width >> 1
		var end := 9 if half < 5 else 10
		var start := 1 if half < 5 else 0
		var row := LEFT.slice(end - half, end)
		if width % 2:
			row.append(KEY_SPACE)
		row.append_array(RIGHT.slice(start, start + half))
		rows[id] = row
	return rows

# A new default must not invalidate an older profile with custom round controls.
static func fill_missing(draft: Dictionary, prefs: ConfigFile, actions: Array) -> void:
	var reserved := []
	for action: String in actions:
		reserved.append_array(draft[action])
	for id: String in EXTRA:
		if prefs.has_section_key("bindings", id):
			continue
		var row: Array = draft[id]
		for i in row.size():
			if row[i] in reserved:
				for code in range(KEY_A, KEY_Z + 1) + range(KEY_0, KEY_9 + 1):
					if code not in reserved and code not in row:
						row[i] = code
						break
