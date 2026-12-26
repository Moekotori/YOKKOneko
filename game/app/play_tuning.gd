extends RefCounted

signal offsets_changed

const FILE := "user://play-tuning.cfg"
const Pacing := preload("res://app/frame_pacing.gd")
const PREP_STEP_MS := 500
const LIMITS := {
	"stars": [0, 1, 0],
	"resume_ms": [PREP_STEP_MS, 5000, 1500],
	"global": [-500, 500, 0], "visual": [-500, 500, 0], "line": [-120, 60, 0],
	"width": [60, 145, 100], "music": [0, 100, 100], "hits": [0, 100, 100],
	"raw": [0, 1, 1], "stable": [0, 1, 0], "song": [-1000, 1000, 0],
	"frame_mode": [0, Pacing.Mode.CUSTOM, Pacing.Mode.AUTO],
	"custom_fps": [60, Pacing.CAP, 480], "timing": [0, 1, 0]
}
var _config := ConfigFile.new()
var _persist: bool
var _estimate := preload("res://bridge/OffsetPreview.cs").new()

func _init(persist := true) -> void:
	_persist = persist
	if _persist:
		_config.load(FILE)

func value(name: String, identity := "") -> int:
	var limits: Array = LIMITS[name]
	var section := "songs" if name == "song" else "play"
	var key := identity if name == "song" else name
	if key.is_empty():
		return 0
	var saved: Variant = _config.get_value(section, key, limits[2])
	if name == "resume_ms" and saved is int:
		saved = snappedi(clampi(saved, limits[0], limits[1]), PREP_STEP_MS)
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
	var error := next.save(FILE + ".tmp") if _persist else OK
	if _persist and error == OK:
		error = DirAccess.rename_absolute(FILE + ".tmp", FILE)
	if error == OK:
		_config = next
		if changes.has("global") or changes.has("song") or changes.has("visual") or changes.has("stable"):
			offsets_changed.emit()
	return error

func offsets(chart: Dictionary) -> Dictionary:
	return {"global": value("global"), "song": value("song", chart.get("identity", "")),
		"stable": value("stable"), "visual": value("visual")}

static func stable_ms(chart: Dictionary, values: Dictionary) -> int:
	return chart.get("stable_ms", 0) if values.stable else 0

func total_offset(chart: Dictionary, values: Dictionary) -> int:
	return _estimate.Total(values.global, values.song, stable_ms(chart, values))

func apply(field: Node, bridge: Node, chart: Dictionary) -> void:
	field.ConfigureLanes(value("width"), value("line"))
	bridge.RawInputEnabled = value("raw") == 1
	bridge.ShowTiming = value("timing") == 1
	var timing := offsets(chart)
	bridge.Configure(timing.global, timing.song, stable_ms(chart, timing), timing.visual,
		value("music"), value("hits"), chart.get("from", 0), chart.get("to", 0), chart.get("loop", false))
