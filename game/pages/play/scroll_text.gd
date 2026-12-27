extends RefCounted
## Text conventions only. All physical conversions belong to ScrollScale.

const NAMES := {
	"mania": "Mania", "cmod": "Etterna", "quaver": "Quaver",
	"interlude": "Interlude", "bms": "BMS", "iidx": "IIDX"
}

static func read(text: String, current: String) -> Dictionary:
	var entry := text.strip_edges().to_upper().trim_prefix("OSU!")
	var source := ""
	for id: String in NAMES:
		var name: String = NAMES[id].to_upper()
		if entry.begins_with(name):
			source = id
			entry = entry.substr(name.length()).strip_edges()
			break
	var unit := ""
	if entry.begins_with("GN"):
		unit = "iidx"
		entry = entry.substr(2)
	elif entry.begins_with("C"):
		unit = "cmod"
		entry = entry.substr(1)
	elif entry.ends_with("MS"):
		unit = "bms"
		entry = entry.trim_suffix("MS")
	elif entry.ends_with("%"):
		unit = "interlude"
		entry = entry.trim_suffix("%")
	if unit and source and source != unit:
		return {}
	entry = entry.strip_edges()
	if not entry.is_valid_float() or not is_finite(entry.to_float()) or entry.to_float() <= 0:
		return {}
	return {"id": unit if unit else (source if source else current), "value": entry.to_float()}

static func label(id: String, value: float, menu := false) -> String:
	var digits := 3 if menu else (2 if id in ["mania", "quaver"] else 1)
	var number := String.num(value, digits).trim_suffix(".0")
	var prefix := "≈" if absf(number.to_float() - value) > 0.00000001 else ""
	match id:
		"cmod": number = "C" + number
		"interlude": number += "%"
		"bms" when menu: number += " ms"
		"iidx" when menu: number = "GN" + number
	return prefix + number
