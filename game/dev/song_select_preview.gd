extends Node
## Small, local UI fixture. No real chart scan, account, native audio or record writes.
signal Scanned(message: String)
signal Listed(count: int, selected: int)
@warning_ignore("unused_signal")
signal CoverLoaded(index: int, full: bool, texture: Texture2D)
@warning_ignore("unused_signal")
signal DetailsLoaded(index: int)

const SONGS := [
	["Midnight Drive", "Ryo K.", "Mizu", 5, 172, 193, [[4, "Drive", 3.22, 932, 80, ""], [7, "Overtake", 5.81, 1680, 160, "A"]]],
	["桜の記憶", "Haru feat. Yui", "Aoi", 0, 152, 205, [[4, "Spring", 1.82, 624, 42, ""], [4, "Bloom", 3.61, 1096, 86, "S"], [7, "桜吹雪", 5.48, 1754, 141, ""]]],
	["Re:sonance", "Kurokotei", "Luna", 1, 180, 162, [[4, "Hard", 3.69, 1212, 67, ""], [4, "Insane", 4.87, 1440, 103, "A"], [7, "Rebirth", 6.21, 1956, 196, ""], [7, "Another", 7.06, 2582, 217, ""]]],
	["Blue Signal", "YOKKO", "YOKKO", -1, 128, 154, [[4, "Normal", 2.16, 492, 48, "S"], [4, "Insane", 4.32, 1024, 128, "S"], [7, "Another", 5.76, 1512, 164, "A"]]],
	["Waterfall", "YOKKO", "Rin", -1, 108, 178, [[4, "Easy", 1.24, 384, 21, ""], [4, "Hard", 3.14, 753, 94, "A"], [7, "Cascade", 4.68, 1257, 123, ""]]],
	["Crimson Fang", "Vermilion", "Kitsu", 3, 204, 216, [[4, "Fury", 4.96, 1618, 140, ""], [7, "Inferno", 6.52, 2386, 248, "A"], [7, "Oni", 7.72, 2898, 308, ""]]],
	["月明かりの猫", "Tsukimi", "Mika", 4, 138, 189, [[4, "Starlight", 2.31, 614, 85, ""], [4, "Moonrise", 3.78, 926, 99, "S"], [9, "Full Moon", 5.12, 1302, 83, ""]]],
	["Verdant Echoes", "Sylvan", "Mizu", 2, 162, 231, [[7, "Forest", 3.04, 736, 137, ""], [7, "Guardian", 5.04, 1652, 215, "A"]]],
	["Summer Soda", "Nami", "Nana", -1, 156, 141, [[4, "Bubbles", 1.91, 418, 32, ""], [4, "Splash", 3.92, 938, 89, "A"], [7, "Sunset", 5.36, 1358, 115, ""]]]
]
const RECENT := [3, 2, 4, 6, 1, 7, 0]
# Difficulty IDs use the same song × 10 + level scheme as the collections below.
const CHART_FORMATS := {
	0: "DJMAX", 1: "BMS", 10: "Malody", 11: "Malody", 12: "Malody",
	20: "Etterna", 21: "Etterna", 22: "Etterna", 23: "Etterna",
	40: "Quaver", 41: "Quaver", 42: "Quaver", 51: "BMS", 52: "BMS",
	62: "PMS", 70: "BMSON", 71: "BMSON", 82: "O2Jam"
}
const SV_CHARTS := [11, 21, 30, 32, 41, 42, 50, 52, 62, 71]
const FLAGS := {"sv": SV_CHARTS, "storyboard": [30, 31, 50, 81], "video": [31, 32, 42, 50], "dan": [50, 82]}
const SCRATCH_CHARTS := [1, 52, 71]
const PACKS := [
	["Afterglow", 3, [21, 22, 31, 51, 61, 70, 81]],
	["YOKKO Originals", 1, [40, 41, 42, 30, 31, 32]],
	["Midnight Drive", 2, [0, 1, 20, 21, 52]],
	["春の記憶", 4, [10, 11, 12]],
	["Summer Selection", 1, [80, 81, 82, 40, 32, 70, 71]],
	["Scarlet Pulse", 2, [50, 51, 52, 21, 22, 32]],
	["7K Practice", 3, [71, 12, 22, 23, 32, 42, 52, 82, 1]],
	["月明かりの猫", 4, [60, 61]]
]
@export var start_in_mods := false
var _likes := [1, 4, 6]
var _removed_scores := {}
var _art: Array[Texture2D] = []
var _rows := []
var _listed_packs := []
var _first := true
var _skins := preload("res://dev/chart_skins.gd").new()

func _ready() -> void:
	if OS.has_feature("windows"):
		_bind_sample_output()
	var atlas := Image.load_from_file(ProjectSettings.globalize_path("res://../docs/previews/song-select/covers.png"))
	if atlas:
		for i in 6:
			var w := floori(atlas.get_width() * 0.5)
			var h := floori(atlas.get_height() / 3.0)
			_art.append(ImageTexture.create_from_image(atlas.get_region(Rect2i((i % 2) * w + 2, floori(i / 2.0) * h + 2, w - 4, h - 4))))
	$Select.chosen.connect(func(_i: int, _chart: Dictionary) -> void: _notice())
	$Select.back.connect(get_tree().quit)
	$Select.mod_requested.connect(_open_mods)
	_skins.bind($SkinPicker)
	$SkinPicker.scroll = $Scroll
	$Select.skins_requested.connect(_skins.open)
	$SkinPicker.closed.connect(func() -> void: $Select.process_mode = Node.PROCESS_MODE_INHERIT)
	$Select.profile_requested.connect($Profile.open_preview)
	$Profile.avatar_changed.connect($Select.set_avatar)
	$Profile.player_name_changed.connect($Select.set_player_name)
	$Profile.closed.connect(func() -> void: $Select.process_mode = Node.PROCESS_MODE_INHERIT)
	$Select.downloads_requested.connect($Downloads.open)
	$Downloads.closed.connect($Select.downloads_closed)
	$Scroll.bind(preload("res://bridge/ScrollSpeedBridge.cs").new(), [$Select.speed], false)
	preload("res://app/play_options.gd").bind($Select, $Mods, $Judgement, $Scroll)
	$Options.bind($Select, $Mods, $Judgement)
	$Offsets.bind($Options.drawer.tuning, $Select, $OffsetPanel)
	preload("res://dev/library_preview.gd").bind($Select.preview_only(_notice), _notice, _art)
	$Select.bind(self)
	if start_in_mods:
		await get_tree().create_timer(0.4).timeout
		$Mods.applied.connect(func(_data: Dictionary) -> void: get_tree().quit())
		_open_mods()

func _bind_sample_output() -> void:
	var quick: Control = $Select.popups.quick_output
	var output := {"mode": 0, "id": "", "hz": 0, "frames": 0, "play_exclusive": false}
	var devices := []
	for mode in [0, 1]:
		devices.append({"mode": mode, "id": "speakers", "name": "Speakers", "is_default": true})
		devices.append({"mode": mode, "id": "usb", "name": "USB DAC"})
	devices.append({"mode": 2, "id": "asio", "name": "USB DAC"})
	quick.bind(output)
	quick.refresh_requested.connect(func() -> void: quick.show_devices(devices, ""))
	quick.apply_requested.connect(func(choice: Dictionary) -> void:
		output.merge(preload("res://app/output_preferences.gd").resolve(output, choice), true)
		quick.complete()
	)

func _open_mods(motion := true) -> void:
	if not $Mods.visible:
		$Mods.open($Select.suspend_for_mods(), $Select.current_cover(), motion, $Select.current_bpm())

func _unhandled_key_input(event: InputEvent) -> void:
	if $Mods.visible and event.pressed and not event.echo and event.keycode == KEY_F11:
		$Options.drawer.display.toggle_fullscreen()
	if not $Select.can_process() or not event.pressed or event.echo or get_viewport().gui_get_focus_owner() is LineEdit:
		return
	if $Scroll.shortcut($Select.shortcuts.action(event, $Select.shortcuts.ROUND)):
		$Select.flash_speed()
		get_viewport().set_input_as_handled()

func _notice() -> void:
	$Select.show_status("select.demo_only")

func Scan(_path: String, _root_name := "") -> void:
	Scanned.emit("")

func Filter(text: String, keys: int, shelf: int, order: int, selected: int, pack := -1, kind := 0,
		_chart := -1, _prefer_best := false) -> void:
	var wanted := 3 if _first else selected
	_first = false
	if shelf == 3 and pack < 0:
		_rows.clear()
		for id in PACKS.size():
			var p: Array = PACKS[id]
			if kind != 0 and p[1] != kind:
				continue
			var terms := PackedStringArray()
			for word in text.split(" ", false):
				if not p[0].containsn(word):
					terms.append(word)
			var tracks := _songs(" ".join(terms), keys, 0, id)
			if tracks.is_empty():
				continue
			var four := 0
			var seven := 0
			for track in tracks:
				for index in track.ids:
					if SONGS[track.id][6][index % 10][0] == 4:
						four += 1
					else:
						seven += 1
			_rows.append({"id": id, "index": tracks[0].index, "title": p[0], "cover_title": tracks[0].title, "kind": p[1], "count": 0,
				"songs": tracks.size(), "charts": four + seven, "four": four, "seven": seven, "tracks": tracks})
		_listed_packs = _rows.duplicate()
	else:
		_rows = _songs(text, keys, shelf, pack)
		if order > 0:
			_rows.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return a.sort[order] < b.sort[order])
	var chosen := -1
	for i in _rows.size():
		if _rows[i].id == wanted:
			chosen = i
	Listed.emit(_rows.size(), chosen)

func AdjacentPack(id: int, step: int) -> Dictionary:
	if _listed_packs.size() > 1:
		for i in _listed_packs.size():
			if _listed_packs[i].id == id:
				return _listed_packs[posmod(i + step, _listed_packs.size())]
	return {}

func LocateChart(index: int) -> Vector2i:
	for row in _rows.size():
		var level: int = _rows[row].ids.find(index)
		if level >= 0:
			return Vector2i(row, level)
	return Vector2i(-1, -1)

func _songs(text: String, keys: int, shelf: int, pack: int) -> Array:
	var songs := []
	# The details buttons put one full name after any toolbar conditions.
	var credit := RegEx.create_from_string('(?:^| )(artist|mapper)=="(.*)"$').search(text)
	if credit:
		text = text.left(credit.get_start())
	var terms := text.split(" ", false)
	for id in (RECENT if shelf == 2 else range(SONGS.size())):
		if shelf == 1 and not _likes.has(id):
			continue
		var s: Array = SONGS[id]
		if credit and s[1 if credit.get_string(1) == "artist" else 2] != credit.get_string(2).replace('""', '"'):
			continue
		var ids := []
		var values := PackedFloat32Array()
		for j in s[6].size():
			var index: int = id * 10 + j
			if pack >= 0 and not PACKS[pack][2].has(index):
				continue
			var chart: Array = s[6][j]
			var source: String = CHART_FORMATS.get(index, "osu!mania")
			var haystack := "%s %s %s %dK %s %s" % [s[0], s[1], s[2], chart[0], chart[1], source]
			var matches: bool = keys == 0 or chart[0] == keys
			for word in terms:
				if word.begins_with("format="):
					matches = matches and word.substr(7).nocasecmp_to(source) == 0
				elif word.contains("=") and FLAGS.has(word.get_slice("=", 0)):
					matches = matches and ((index in FLAGS[word.get_slice("=", 0)]) == word.ends_with("=yes"))
				elif word in ["scratch=yes", "scratch=no"]:
					matches = matches and source in ["BMS", "BMSON"] and ((index in SCRATCH_CHARTS) == (word == "scratch=yes"))
				elif word.begins_with("sr>=") and word.substr(4).is_valid_float():
					matches = matches and chart[2] >= word.substr(4).to_float()
				elif word.begins_with("sr<=") and word.substr(4).is_valid_float():
					matches = matches and chart[2] <= word.substr(4).to_float()
				elif not haystack.containsn(word):
					matches = false
					break
			if matches:
				ids.append(index)
				values.append(chart[2])
		if ids:
			songs.append({"id": id, "title": s[0], "artist": s[1], "index": ids[0], "count": ids.size(), "ids": ids,
				"levels": values, "liked": id in _likes, "sort": [id, s[1], s[4], s[5], values[-1],
					s[2], "", -id, 0, RECENT.find(id) if id in RECENT else SONGS.size(), 0]})
	if pack >= 0:
		var entries: Array = PACKS[pack][2]
		songs.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return entries.find(a.index) < entries.find(b.index))
	return songs

func PackSongs(position: int, limit: int, start := 0) -> Array:
	var tracks: Array = _rows[position].tracks.slice(start, start + limit)
	for track in tracks:
		var d: Array = SONGS[track.id][6][track.index % 10]
		track.keys = d[0]
		track.version = d[1]
	return tracks

func Row(position: int) -> Dictionary:
	var row: Dictionary = _rows[position]
	if row.count == 1:
		var chart: Array = SONGS[row.id][6][row.index % 10]
		row.standalone = true
		row.has_sv = row.index in SV_CHARTS
		row.layout = "%dK" % chart[0]
		row.version = chart[1]
	return row

func FindLevel(position: int, index: int) -> int:
	if _rows[position].has("tracks"):
		return 0
	return _rows[position].ids.find(31 if index < 0 else index)

func Level(position: int, level: int) -> Dictionary:
	var row: Dictionary = _rows[position].tracks[0] if _rows[position].has("tracks") else _rows[position]
	var index: int = row.ids[level]
	var s: Array = SONGS[row.id]
	var d: Array = s[6][index % 10]
	return {"title": s[0], "artist": s[1], "creator": s[2], "bpm": s[4], "length": s[5],
		"index": index, "identity": "preview-%d" % index, "version": d[1], "keys": d[0], "level": d[2], "unit": "star",
		"format": CHART_FORMATS.get(index, "osu!mania"), "od": [4.0, 9.0, 6.5, 10.0][index % 10], "hp": [3.0, 6.0, 5.5, 8.0][index % 10],
		"taps": d[3] - d[4], "holds": d[4], "grade": d[5], "has_sv": index in SV_CHARTS,
		"focus": [0.39, 0.19, 0.37, 0.52, 0.43, 0.43][s[3]] if s[3] >= 0 else 0.5}

func RequestDetails(_index: int) -> void:
	pass

func KeepCovers(_thumbnails: PackedInt32Array, _active: int) -> void:
	pass

func ThumbnailPending(_index: int) -> bool:
	return false

func Cover(index: int, _full: bool) -> Texture2D:
	var tile: int = SONGS[floori(index / 10.0)][3]
	return _art[tile] if tile >= 0 and tile < _art.size() else preload("res://assets/home/seaside.png")

func ToggleLike(position: int) -> bool:
	var id: int = _rows[position].id
	if id in _likes:
		_likes.erase(id)
	else:
		_likes.append(id)
	return id in _likes

func RemovePreviewScore(index: int, row: Dictionary) -> bool:
	_removed_scores[Vector2i(index, row.score)] = true
	return true

func Scores(index: int, recent: bool, first: int, count: int) -> Dictionary:
	var d: Array = SONGS[floori(index / 10.0)][6][index % 10]
	var rows := []
	if d[5]:
		var base: int = (912000 if d[5] == "A" else 980000) + (d[3] * 31 % 11831)
		for entry in [[2, 21530, 0.854], [5, 10943, 0.891], [24, 0, 0.962], [48, 42795, 0.738], [72, 33704, 0.739],
				[120, 59428, 0.673], [144, 65732, 0.638], [216, 108152, 0.507], [288, 92628, 0.548], [336, 124402, 0.438]]:
			var score: int = base - entry[1]
			if _removed_scores.has(Vector2i(index, score)):
				continue
			rows.append({"score": score, "accuracy": score / 10000.0, "combo": floori(d[3] * entry[2]),
				"played": int(Time.get_unix_time_from_system()) - 3600 * entry[0], "best": false, "mods": "",
				"grade": "S" if score >= 950000 else ("A" if score >= 900000 else "B")})
		if not rows.is_empty():
			var best: Dictionary = rows.reduce(func(a: Dictionary, b: Dictionary) -> Dictionary: return a if a.score > b.score else b)
			best.best = true
		if not recent:
			rows.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return a.score > b.score)
	return {"total": rows.size(), "rows": rows.slice(first, first + count)}
