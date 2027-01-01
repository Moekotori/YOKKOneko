extends RefCounted
## One local identity for all plays, independent of the score history.

const PATH := "user://player-name.cfg"
const LIMIT := 24
var value := ""

func _init() -> void:
	var config := ConfigFile.new()
	if config.load(PATH) == OK:
		var saved: Variant = config.get_value("player", "name", "")
		if saved is String:
			value = normalize(saved)

static func normalize(text: String) -> String:
	return text.strip_escapes().strip_edges().left(LIMIT).strip_edges()

func save(text: String) -> Error:
	var next := normalize(text)
	if next.is_empty():
		return ERR_INVALID_PARAMETER
	if next == value:
		return OK
	var config := ConfigFile.new()
	config.set_value("player", "name", next)
	var result := config.save(PATH)
	if result == OK:
		value = next
	return result
