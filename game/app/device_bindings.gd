extends RefCounted
## Optional device rows in shortcuts.cfg. Empty slots never replace keyboard keys.
const InputSource := preload("res://app/ControllerInput.cs")
const TYPES := ["hid", "midi"]

static func blank(defaults: Dictionary, groups: Array) -> Dictionary:
	var layers := {}
	for kind: String in TYPES:
		var rows := {}
		for id: String in groups:
			var row := []
			row.resize(defaults[id].size())
			row.fill("")
			rows[id] = row
		layers[kind] = rows
	return layers

static func bound(rows: Dictionary) -> PackedStringArray:
	var tokens := PackedStringArray()
	for row: Array in rows.values():
		for token: String in row:
			if token:
				tokens.append(token)
	return tokens

static func any(layers: Dictionary) -> bool:
	return not bound(layers.hid).is_empty() or not bound(layers.midi).is_empty()

static func tooltip(key: String, layers: Dictionary, id: String, index: int) -> String:
	if not layers.hid.has(id):
		return key
	for kind: String in TYPES:
		var token: String = layers[kind][id][index]
		if token:
			key += "\n%s  %s" % [kind.to_upper(), InputSource.Caption(token)]
	return key

static func axis_conflict(rows: Dictionary, axis: int, actions: Array) -> String:
	if axis < 0:
		return ""
	for id: String in rows:
		if id.ends_with("K") and id not in ["4K", "7K"]:
			continue
		for token: String in rows[id]:
			if not token:
				continue
			var number: int = InputSource.AxisNumber(token)
			if number == axis or (number == (axis ^ 1) and (id in actions or id.begins_with("dp_"))):
				return id
	return ""

static func _valid(row: Variant, width: int, midi: bool) -> bool:
	if not row is Array or row.size() != width:
		return false
	for token: Variant in row:
		if not token is String or (token and not InputSource.ValidToken(token, midi)):
			return false
	return true

static func restore(layers: Dictionary, prefs: ConfigFile, axis: int, check: Callable) -> void:
	for kind: String in TYPES:
		var rows: Dictionary = layers[kind]
		for id: String in rows:
			if not prefs.has_section_key(kind, id):
				continue
			var saved: Variant = prefs.get_value(kind, id)
			if not _valid(saved, rows[id].size(), kind == "midi"):
				continue
			var empty: Array = rows[id]
			rows[id] = saved
			if check.call(rows, axis):
				rows[id] = empty

static func write(layers: Dictionary, prefs: ConfigFile, axis: int, check: Callable, defaults: Dictionary, groups: Array) -> bool:
	for kind: String in TYPES:
		var rows: Variant = layers.get(kind)
		if not rows is Dictionary:
			return false
		for id: String in groups:
			if not _valid(rows.get(id), defaults[id].size(), kind == "midi"):
				return false
			if rows[id].count("") != rows[id].size():
				prefs.set_value(kind, id, rows[id])
		if check.call(rows, axis):
			return false
	return true
