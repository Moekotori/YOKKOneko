extends RefCounted
## Display data for one saved root. Client discovery and index counts arrive independently.
var path: String
var active: bool
var summary := {}
var title: String:
	get:
		if path == "@all":
			return tr("library.overview")
		if summary.get("downloads", false):
			return tr("download.library")
		if summary.has("client"):
			return summary.client
		var formats: PackedStringArray = summary.get("formats", PackedStringArray())
		if formats.size() == 1:
			return "Etterna / StepMania" if formats[0] == "Etterna" else formats[0]
		if not path:
			return "YOKKO"
		var folder := path.replace("\\", "/").trim_suffix("/").get_file()
		return folder if folder else path
var format_list: String:
	get:
		var formats: PackedStringArray = summary.get("formats", PackedStringArray())
		if formats.size() == 1 and formats[0] == title:
			return ""
		return "   /   ".join(formats)
var status: String:
	get:
		if path == "@all":
			return "library.source_totals" if summary.get("source_totals", false) else ""
		if summary.get("offline", false):
			return "library.offline"
		if not summary.has("charts"):
			return "select.loading"
		if summary.charts < 0:
			return "library.unindexed"
		if summary.get("watching", false):
			return "library.osu.live"
		return "library.osu.readonly"

func _init(root: String, current: bool) -> void:
	path = root
	active = current

func number(field: String) -> String:
	return _format(summary.get(field, -1))

func _format(value: int) -> String:
	if value < 0:
		return "—"
	var result := str(value)
	for pos in range(result.length() - 3, 0, -3):
		result = result.insert(pos, ",")
	return result

func key_counts(compact := false) -> PackedStringArray:
	var entries := PackedStringArray()
	var widths: PackedInt32Array = summary.get("widths", PackedInt32Array())
	var ordered: Array[int] = []
	for width in widths.size():
		if widths[width] > 0:
			ordered.append(width)
	ordered.sort_custom(func(a: int, b: int) -> bool: return widths[a] > widths[b])
	var rest: int = summary.get("other", 0)
	for width in ordered:
		if compact and entries.size() >= 2 and (ordered.size() > 3 or summary.get("dp", 0)):
			rest += widths[width]
		else:
			entries.append("%dK  ×  %s" % [width, _format(widths[width])])
	if summary.get("dp", 0):
		if rest:
			rest += summary.dp
		else:
			entries.append("DP  ×  " + _format(summary.dp))
	if rest:
		entries.append(tr("library.other") + "  ×  " + _format(rest))
	return entries
