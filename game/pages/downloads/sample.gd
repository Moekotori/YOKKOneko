extends RefCounted

# Standalone F6 preview uses the same query grammar as the connected directory.
const Style := preload("res://pages/downloads/style.gd")
const Parser := preload("res://bridge/DownloadQuery.cs")
const MIRRORS := ["Sayobot", "Beatconnect", "Mino", "osu.direct", "Nerinyan"]
const TITLES := [
	"Blue Signal", "Waterfall", "Paper Satellites", "Summer Jet", "Aurora", "Night Tide", "Afterlight", "Stardust",
	"Bloom", "Clear Skies", "Slow Motion", "Jet Stream", "Overcast", "Planetarium", "Sandglass", "Starboard",
	"Cloud Atlas", "流星雨", "First Snow", "White Noise", "Sunrise", "Phosphor", "Rainy Day", "Signal Lost",
	"Departure", "Daybreak", "Still Blue", "Summer Train", "Arc Light", "Bright Side", "Moonrise", "Sea Glass",
	"Headwind", "Outline", "Flashback", "Wavelength",
]
const ARTISTS := ["Kaze", "Luma", "Sol", "Lotus"]
const UNRANKED := {2: "qualified", 3: "pending", 4: "graveyard", 6: "loved"}

static func rows(game: String, keyword: String) -> Array[Dictionary]:
	var bms := game in ["Bms", "Pms"]
	var pack := game in ["Etterna", "StepMania"]
	var parser := Parser.new()
	var query: Dictionary = parser.Read(game, keyword)
	var result: Array[Dictionary] = []
	if game == "OsuPacks":
		return _packs(query, parser, keyword)
	for i in TITLES.size():
		if result.size() == 32:
			break
		var title: String = TITLES[i]
		var artist: String = "YOKKO Originals" if i < 8 else ARTISTS[i % ARTISTS.size()]
		if query.word and not (title + " " + artist + " YOKKO").containsn(query.word):
			continue
		var keys: int = [5, 7, 10, 14][i % 4] if bms else (7 if i % 2 == 1 else 4)
		if game == "OsuMania" and i >= 8 and i < 8 + parser.ManiaKeyLimit():
			keys = i - 7
		var rating: float = i % 11 + 2 if bms else i % 10 * 0.7 + 1.35
		if game in ["Quaver", "Etterna"]:
			rating = 4 + i % 29 * 1.12
		var bpm := 124 + 7 * (i % 11)
		var seconds := 0 if bms else 174 + i
		var notes := 480 + 66 * i
		var category: String = ["bms", "bme", "bml", "bmson"][(i + (i >> 2)) % 4] if bms else UNRANKED.get(i, "ranked")
		if game == "Pms" or (game == "Bms" and i % 5 == 4):
			category = "pms" if i % 3 else "bmson"
			keys = 9
			rating = 15 + i % 36
		if game == "StepMania":
			category = ["keyboard", "itg", "ddr", "pad", "mixed"][i % 5]
		if game == "Quaver" and category != "ranked":
			category = "unranked"
		var art: Texture2D
		if i == 0:
			art = load("res://assets/home/blue-signal.png")
		elif i == 1:
			art = load("res://assets/home/waterfall-cute.png")
		var detail := "MSD %.2f   ·   124 MB" % rating if pack else ""
		var large := game == "StepMania" and i == 2
		if game == "StepMania":
			detail = "#%d   ·   %d MiB" % [7500 - i, 620 if large else 72 + 3 * i]
		var chart := {"index": 0, "keys": keys, "rating": rating, "name": "Original", "bpm": bpm, "seconds": seconds, "notes": notes}
		if game in ["OsuMania", "Quaver"]:
			chart.holds = (i * 43 + 52) % notes
		var maps := [] if pack else [chart]
		var description := Style.rating_text(game, rating)
		if game in ["OsuMania", "Quaver"] and i <= 1:
			chart.name = "Easy"
			for level: String in ["Normal", "Hard", "Insane", "Another"]:
				var extra: Dictionary = chart.duplicate()
				extra.holds = chart.holds + maps.size() * 128
				extra.merge({"name": level, "index": maps.size(), "rating": rating + maps.size() * 1.04,
					"notes": notes + maps.size() * 310}, true)
				maps.append(extra)
		var row := {"title": title, "key": game + str(i), "artist": artist, "credit": detail if pack else "YOKKO", "art": art, "game": game,
			"keys": "" if pack else "%dK" % keys, "rating": description,
			"status": category if game in ["OsuMania", "Quaver"] else "",
			"maps": maps, "songs": i + 6 if pack else 0, "oversized": large,
			"pack_type": category if game == "StepMania" else "", "browser": game == "Quaver",
			"summary": detail, "file": "" if large else "local", "page": true, "installed": i == 0, "mirrored": game == "OsuMania"}
		if pack:
			if parser.Matches(game, keyword, row, chart, category):
				result.append(row)
			continue
		if bms:
			row.credit = "Techno" if i % 2 == 0 else "House"
		else:
			row.tags = "streams" if i % 2 == 0 else "chords"
			row.origin = "Anime" if i < 2 else "Original"
		row.maps = maps.filter(func(d: Dictionary) -> bool:
			return parser.Matches(game, keyword, row, d, category)
		)
		if row.maps.is_empty():
			continue
		row.rating = Style.rating_text(game, row.maps.front().rating)
		if row.maps.size() > 1:
			row.rating += "–%.2f" % row.maps.back().rating
		result.append(row)
	return result

static func song(position: int) -> Dictionary:
	var row := rows("OsuMania", "")[1]
	row.title = TITLES[position]
	row.key = "OsuMania" + str(position)
	row.artist = ARTISTS[position % ARTISTS.size()]
	return row

static func _packs(query: Dictionary, parser: RefCounted, keyword: String) -> Array[Dictionary]:
	var rows: Array[Dictionary] = []
	for i in 32:
		var tag := "SM%d" % (375 - i)
		var title := "osu!mania Beatmap Pack #%d" % (375 - i)
		if query.word and not (title + " " + tag + " YOKKO").containsn(query.word):
			continue
		var tracks: Array[Dictionary] = []
		for song in 20:
			tracks.append({"title": TITLES[song], "artist": ARTISTS[song % ARTISTS.size()], "available": true})
		var row := {"title": title, "key": tag, "artist": "osu!mania", "credit": "YOKKO", "tag": tag, "game": "OsuPacks",
			"keys": "", "rating": "", "maps": [], "songs": tracks.size(), "tracks": tracks,
			"summary": "2026-04-%02d" % (28 - i % 28), "file": "local", "page": true, "installed": false}
		if parser.Matches("OsuPacks", keyword, row, {}, ""):
			rows.append(row)
	return rows
