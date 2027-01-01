extends RefCounted
## Configuration stores only a content ID. Staged imports survive undo and
## cross-skin copying. Never remove pre-existing assets, including on reset.
const Decoder := preload("res://bridge/HudPicture.cs")
const FOLDER := "user://hud-pictures/"
const BYTE_LIMIT := 16 * 1024 * 1024
var _textures := {}
var _added := {}

static func valid(id: String) -> bool:
	return id.length() == 64 and id.is_valid_hex_number(false) and id[0] not in ["+", "-"]

static func _read(path: String) -> Image:
	var file := FileAccess.open(path, FileAccess.READ)
	if not file or file.get_length() < 12 or file.get_length() > BYTE_LIMIT:
		return null
	var data := file.get_buffer(file.get_length())
	return Decoder.new().Decode(data)

func import_file(path: String) -> String:
	var image := _read(path)
	return _stage(image)

func import_png(data: PackedByteArray) -> String:
	if data.size() < 12 or data.size() > BYTE_LIMIT:
		return ""
	return _stage(Decoder.new().Decode(data))

func _stage(image: Image) -> String:
	if image == null:
		return ""
	var data := image.save_png_to_buffer()
	if data.is_empty() or DirAccess.make_dir_recursive_absolute(FOLDER) != OK:
		return ""
	var hash := HashingContext.new()
	hash.start(HashingContext.HASH_SHA256)
	hash.update(data)
	var id := hash.finish().hex_encode()
	var target := FOLDER + id + ".png"
	if not FileAccess.file_exists(target) or FileAccess.get_sha256(target) != id:
		var fresh := not FileAccess.file_exists(target)
		var file := FileAccess.open(target + ".tmp", FileAccess.WRITE)
		if not file or not file.store_buffer(data):
			return ""
		file.close()
		if DirAccess.rename_absolute(target + ".tmp", target) != OK:
			return ""
		if fresh:
			_added[id] = true
	_textures[id] = ImageTexture.create_from_image(image)
	return id

func display(entries: Dictionary) -> Dictionary:
	var result := entries.duplicate()
	prepare(entries, result)
	return result

func prepare(entries: Dictionary, result: Variant = null) -> void:
	var used := {}
	for key: String in entries:
		if key.get_slice("_", 0) != "Image":
			continue
		var item: Dictionary = entries[key]
		var id: String = item.get("image", "")
		if not item.get("visible", key != "Image") or not valid(id):
			continue
		if not _textures.has(id):
			var image := _read(FOLDER + id + ".png")
			_textures[id] = ImageTexture.create_from_image(image) if image else null
		used[id] = _textures[id]
		if result != null and _textures[id]:
			result[key] = item.duplicate()
			result[key].texture = _textures[id]
	_textures = used

func finish(profiles: Dictionary) -> void:
	_textures.clear()
	if _added.is_empty():
		return
	for entries: Dictionary in profiles.values():
		for item: Dictionary in entries.values():
			_added.erase(item.get("image", ""))
	for id: String in _added:
		DirAccess.remove_absolute(FOLDER + id + ".png")
	_added.clear()
