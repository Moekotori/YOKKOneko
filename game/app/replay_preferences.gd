extends RefCounted
## Discovery is per device. Explicit imports and the local score store remain available when off.
const PATH := "user://replay-library.cfg"
const LIMIT := 32
var automatic := true
var folders := PackedStringArray()

func load_device() -> void:
	folders.clear()
	var config := ConfigFile.new()
	if config.load(PATH) == OK:
		automatic = config.get_value("import", "automatic", true) == true
		var entries: Variant = config.get_value("import", "folders", PackedStringArray())
		if entries is PackedStringArray and entries.size() <= LIMIT:
			for path: String in entries:
				if path.is_absolute_path():
					folders.append(path)

func change(value: bool) -> bool:
	return _save(value, folders)

func add(path: String) -> bool:
	if not path.is_absolute_path() or folders.size() >= LIMIT:
		return false
	var entry := path.replace("\\", "/").simplify_path()
	for previous in folders:
		if previous == entry or (OS.get_name() == "Windows" and previous.nocasecmp_to(entry) == 0):
			return true
	var next := folders.duplicate()
	next.append(entry)
	return _save(automatic, next)

func remove(index: int) -> bool:
	if index < 0 or index >= folders.size():
		return false
	var next := folders.duplicate()
	next.remove_at(index)
	return _save(automatic, next)

func _save(value: bool, paths: PackedStringArray) -> bool:
	var config := ConfigFile.new()
	config.set_value("import", "automatic", value)
	config.set_value("import", "folders", paths)
	if config.save(PATH + ".tmp") != OK or DirAccess.rename_absolute(PATH + ".tmp", PATH) != OK:
		return false
	automatic = value
	folders = paths
	return true
