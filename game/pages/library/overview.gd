extends RefCounted
## Prefer the merged index. While browsing one root, only independent source counts are available.
const Source := preload("res://pages/library/source.gd")

static func build(sources: Array[Source], merged: Dictionary) -> Source:
	var all := Source.new("@all", not merged.is_empty())
	var formats := PackedStringArray()
	var widths := PackedInt32Array()
	widths.resize(21)
	var songs := 0
	var charts := 0
	var doubles := 0
	var complete := true
	for source in sources:
		var row := source.summary
		for name in row.get("formats", PackedStringArray()):
			if not formats.has(name):
				formats.append(name)
		if merged:
			continue
		if row.get("charts", -1) < 0:
			complete = false
			continue
		songs += row.songs
		charts += row.charts
		doubles += row.get("dp", 0)
		var counts: PackedInt32Array = row.get("widths", PackedInt32Array())
		for i in mini(widths.size(), counts.size()):
			widths[i] += counts[i]
	all.summary.formats = formats
	if merged:
		widths[4] = merged.four
		widths[7] = merged.seven
		all.summary.merge({"songs": merged.songs, "charts": merged.charts, "widths": widths,
			"other": merged.charts - merged.four - merged.seven})
	elif complete:
		all.summary.merge({"songs": songs, "charts": charts, "widths": widths, "dp": doubles})
		all.summary.source_totals = sources.size() > 1
	return all
