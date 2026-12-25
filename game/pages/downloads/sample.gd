extends RefCounted

# Standalone F6 preview uses the same query grammar as the connected directory.
const Parser := preload("res://bridge/DownloadQuery.cs")

static func rows(bms: bool, keyword: String) -> Array[Dictionary]:
	var parser := Parser.new()
	var query: Dictionary = parser.Read(bms, keyword)
	var result: Array[Dictionary] = []
	var titles := ["Blue Signal", "Waterfall", "Paper Satellites", "Summer Jet", "Aurora", "Night Tide", "Afterlight", "Stardust"]
	for i in titles.size():
		var title: String = titles[i]
		if query.word and not (title + " YOKKO Originals Neko").containsn(query.word):
			continue
		var keys := 7 if i % 2 == 1 else (5 if bms else 4)
		var rating: float = i + 2 if bms else i * 0.7 + 1.35
		if not parser.Matches(bms, keyword, keys, rating):
			continue
		result.append({"title": title, "artist": "YOKKO Originals", "credit": "Neko",
			"keys": "%dK" % keys, "rating": "Lv. %d" % rating if bms else "★ %.2f" % rating,
			"maps": [{"index": 0, "keys": keys, "rating": rating, "name": "Original", "bpm": 124 + 7 * i, "seconds": 174 + i}],
			"summary": "", "file": "local", "page": true, "installed": i == 0})
	return result
