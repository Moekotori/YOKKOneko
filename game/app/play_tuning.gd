extends RefCounted

const FILE := "user://play-tuning.cfg"
const LIMITS := {
	"global": [-500, 500, 0], "visual": [-500, 500, 0], "line": [-120, 60, 0],
	"width": [60, 145, 100], "music": [0, 100, 100], "hits": [0, 100, 100],
	"raw": [0, 1, 1], "stable": [0, 1, 0], "song": [-1000, 1000, 0]
}
var _config := ConfigFile.new()

func _init() -> void:
	_config.load(FILE)

func value(name: String, identity := "") -> int:
	var limits: Array = LIMITS[name]
	var section := "songs" if name == "song" else "play"
	var key := identity if name == "song" else name
	if key.is_empty():
		return 0
	var saved: Variant = _config.get_value(section, key, limits[2])
	return clampi(saved, limits[0], limits[1]) if saved is int else limits[2]

func write(changes: Dictionary, identity: String) -> Error:
	var next := ConfigFile.new()
	next.parse(_config.encode_to_text())
	for name: String in changes:
		if name == "song":
			if identity:
				next.set_value("songs", identity, int(changes[name]))
		elif LIMITS.has(name):
			next.set_value("play", name, int(changes[name]))
	var error := next.save(FILE + ".tmp")
	if error == OK:
		error = DirAccess.rename_absolute(FILE + ".tmp", FILE)
	if error == OK:
		_config = next
	return error

func apply(field: Node, bridge: Node, chart: Dictionary) -> void:
	field.ConfigureLanes(value("width"), value("line"))
	field.RawInputEnabled = value("raw") == 1
	bridge.Configure(value("global"), value("song", chart.get("identity", "")),
		chart.get("stable_ms", 0) if value("stable") == 1 else 0, value("visual"),
		value("music"), value("hits"), chart.get("from", 0), chart.get("to", 0), chart.get("loop", false))
