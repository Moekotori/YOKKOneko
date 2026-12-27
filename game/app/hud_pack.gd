extends RefCounted
## A portable JSON document with embedded, content-addressed images.
## No scene, script, Godot Variant deserialization or paths from the document.
const Profiles := preload("res://app/hud_profiles.gd")
const Pictures := preload("res://app/hud_pictures.gd")
const LIMIT := 48 * 1024 * 1024
const IMAGE_TOTAL := 32 * 1024 * 1024
const VERSION := 1
const INTEGERS := ["scale", "opacity", "width", "height", "metric"]

static func write(path: String, entries: Dictionary, selected := "") -> bool:
	var kind := "layout" if selected.is_empty() else "widget"
	if selected:
		if selected == Profiles.AREA or not Profiles.valid_id(selected):
			return false
		var item: Dictionary = entries.get(selected, {}).duplicate()
		item.visible = true
		entries = {Profiles.kind(selected): item}
	var data := Profiles.sanitize(entries)
	var assets := {}
	var size := 0
	for row: Dictionary in data.values():
		if row.has("center"):
			row.center = [row.center.x, row.center.y]
		if row.has("color"):
			row.color = row.color.to_html(false)
		if not row.has("image") or assets.has(row.image):
			continue
		var source := Pictures.FOLDER + str(row.image) + ".png"
		var file := FileAccess.open(source, FileAccess.READ)
		if not file or file.get_length() > Pictures.BYTE_LIMIT or FileAccess.get_sha256(source) != row.image:
			return false
		size += file.get_length()
		if size > IMAGE_TOTAL:
			return false
		assets[row.image] = Marshalls.raw_to_base64(file.get_buffer(file.get_length()))
	var pack := {"yokko_hud": VERSION, "kind": kind, "items": data, "pictures": assets}
	var buffer := JSON.stringify(pack, "", true, true).to_utf8_buffer()
	if buffer.size() > LIMIT:
		return false
	var temp := path + ".tmp-" + str(Time.get_ticks_usec())
	var output := FileAccess.open(temp, FileAccess.WRITE)
	if not output:
		return false
	var ok := output.store_buffer(buffer)
	output.close()
	if ok and DirAccess.rename_absolute(temp, path) == OK:
		return true
	DirAccess.remove_absolute(temp)
	return false

static func _number(value: Variant) -> bool:
	return (value is int or value is float) and is_finite(value) and absf(value) <= 10000.0

static func _decode(id: String, row: Dictionary) -> bool:
	if not Profiles.valid_id(id):
		return false
	for key: String in row:
		var value: Variant = row[key]
		if key in INTEGERS:
			if not _number(value) or int(value) != value:
				return false
			row[key] = int(value)
		elif key == "center":
			if not value is Array or value.size() != 2 or not _number(value[0]) or not _number(value[1]):
				return false
			row[key] = Vector2(value[0], value[1])
		elif key == "color":
			if not value is String or value.length() != 6 or not value.is_valid_hex_number(false) or value[0] in ["+","-"]:
				return false
			row[key] = Color.from_string(value, Color.WHITE)
		elif key in ["visible", "builtin", "show_ms"]:
			if not value is bool:
				return false
		elif key == "image":
			if Profiles.kind(id) != "Image" or not value is String or not Pictures.valid(value):
				return false
		elif key == "style":
			if not value is String or value not in Profiles.STYLES:
				return false
		elif key == "template":
			if not value is String or value.length() > Profiles.TEMPLATE_LIMIT:
				return false
		else:
			return false
	return true

static func read(path: String, pictures: Pictures) -> Dictionary:
	var file := FileAccess.open(path, FileAccess.READ)
	if not file or file.get_length() < 16 or file.get_length() > LIMIT:
		return {}
	var pack: Variant = JSON.parse_string(file.get_as_text())
	if not pack is Dictionary or not _number(pack.get("yokko_hud")) or pack.yokko_hud != VERSION \
			or pack.get("kind") not in ["layout", "widget"] or not pack.get("items") is Dictionary \
			or not pack.get("pictures") is Dictionary or pack.pictures.size() > Profiles.IMAGE_LIMIT \
			or pack.items.size() > Profiles.ITEMS.size() + Profiles.COPY_LIMIT + 1:
		return {}
	var items: Dictionary = pack.items
	for id: String in items:
		if not items[id] is Dictionary or not _decode(id, items[id]):
			return {}
	if pack.kind == "widget" and (items.size() != 1 or not Profiles.ITEMS.has(items.keys()[0])):
		return {}
	var clean := Profiles.sanitize(items)
	if clean.size() != items.size():
		return {}
	var imported := {}
	var total := 0
	for row: Dictionary in clean.values():
		if not row.has("image"):
			continue
		var id: String = row.image
		if not imported.has(id):
			var encoded: Variant = pack.pictures.get(id)
			if not encoded is String or encoded.length() > Pictures.BYTE_LIMIT * 1.34:
				return {}
			var bytes := Marshalls.base64_to_raw(encoded)
			total += bytes.size()
			if total > IMAGE_TOTAL or bytes.size() < 12:
				return {}
			var hash := HashingContext.new()
			hash.start(HashingContext.HASH_SHA256)
			hash.update(bytes)
			if hash.finish().hex_encode() != id:
				return {}
			var staged := pictures.import_png(bytes)
			if not staged:
				return {}
			imported[id] = staged
		row.image = imported[id]
	return {"kind": pack.kind, "items": clean}
