extends RefCounted
## The standalone preview never discovers, mounts or removes real sources.
const LibraryView := preload("res://pages/library/library.gd")

static func bind(panel: LibraryView, notice: Callable, art: Array[Texture2D]) -> void:
	panel.visibility_changed.connect(func() -> void:
		if panel.is_visible_in_tree() and panel.selected_index() < 0 and not art.is_empty():
			panel.set_cover(-1, art.pick_random()))
	panel.source_selected.connect(func(index: int) -> void:
		if not art.is_empty():
			panel.set_cover(index, art[index % art.size()]))
	var roots := PackedStringArray(["Music/osu!/Songs", "Music/Quaver/Songs", "Music/Malody/Beatmaps", "Music/BMS"])
	var rows: Array[Dictionary] = []
	var totals := {"songs": 0, "charts": 0, "four": 0, "seven": 0}
	for i in roots.size():
		var format: String = ["osu!mania", "Quaver", "Malody", "BMS"][i]
		var four: int = [1542, 210, 154, 0][i]
		var seven: int = [702, 28, 88, 413][i]
		var songs: int = [835, 98, 75, 208][i]
		totals.songs += songs
		totals.charts += four + seven
		totals.four += four
		totals.seven += seven
		rows.append({"formats": PackedStringArray([format]), "songs": songs,
			"charts": four + seven, "widths": PackedInt32Array([0,0,0,0,four,0,0,seven])})
	panel.set_sources(roots, "@all", totals)
	panel.set_available([])
	for i in rows.size():
		panel.update_source(i, rows[i])
	panel.browse.connect(notice.unbind(1))
	panel.remove_requested.connect(notice.unbind(1))
	panel.download_requested.connect(notice)
	panel.add_requested.connect(notice)
