extends RefCounted

signal offsets_changed
signal frame_preferences_changed

const FILE := "user://play-tuning.cfg"
const Pacing := preload("res://app/frame_pacing.gd")
const HudProfiles := preload("res://app/hud_profiles.gd")
const PREP_STEP_MS := 500
const SUNNY := 0
const MANIA := 2
const ETTERNA := 3
const REPLAY_FORMATS := ["", "ynr", "osr", "qr", "mr", "ettr"]
const LIMITS := {
	"replay_format": [0, 5, 0], # REPLAY_FORMATS indices. LIMITS must stay a constant.
	"stars": [SUNNY, ETTERNA, MANIA],
	"resume_ms": [PREP_STEP_MS, 5000, 1500],
	"pause_on_focus_loss": [0, 1, 0],
	"preplay_prompt": [0, 1, 0],
	"global": [-500, 500, 0], "visual": [-500, 500, 0], "line": [-120, 60, 0],
	"width": [60, 145, 100], "music": [0, 100, 100], "hits": [0, 100, 100],
	"eq_bass": [-12, 12, 0], "eq_mid": [-12, 12, 0], "eq_treble": [-12, 12, 0],
	"raw": [0, 1, 1], "stable": [0, 1, 0], "song": [-1000, 1000, 0],
	"frame_mode": [0, Pacing.Mode.UNLIMITED, Pacing.Mode.AUTO],
	"custom_fps": [60, Pacing.MAX_CUSTOM_FPS, 480], "fps_counter": [0, 1, 0],
	"timing": [0, 1, 0], "race": [0, 1, 1]
}
var _config := ConfigFile.new()
var _persist: bool
var _pending_frames := false
var hud: HudProfiles
var _estimate := preload("res://bridge/OffsetPreview.cs").new()

var pause_on_focus_loss: bool:
	get: return OS.has_feature("mobile") or value("pause_on_focus_loss") == 1

func _init(persist := true) -> void:
	_persist = persist
	hud = HudProfiles.new(persist)
	if _persist:
		_config.load(FILE)

func value(name: String, identity := "") -> int:
	var limits: Array = LIMITS[name]
	var section := "songs" if name == "song" else "play"
	var key := identity if name == "song" else name
	if key.is_empty():
		return 0
	var saved: Variant = _config.get_value(section, key, limits[2])
	if name == "stars":
		# Keep the stored IDs stable. Old Neko selections (1) use the default.
		if saved is int and (saved == SUNNY or (saved == ETTERNA and OS.has_feature("windows"))):
			return saved
		return MANIA
	if name == "frame_mode" and (not saved is int or not Pacing.OPTIONS.has(saved)):
		return limits[2]
	if name == "resume_ms" and saved is int:
		saved = snappedi(clampi(saved, limits[0], limits[1]), PREP_STEP_MS)
	return clampi(saved, limits[0], limits[1]) if saved is int else limits[2]

func replay_format() -> String:
	return REPLAY_FORMATS[value("replay_format")]

func unmuted_level(channel: String) -> int:
	var limits: Array = LIMITS[channel]
	var previous: Variant = _config.get_value("before_mute", channel, limits[2])
	return previous if previous is int and previous > 0 and previous <= limits[1] else limits[2]

func write(changes: Dictionary, identity: String) -> Error:
	var next := ConfigFile.new()
	next.parse(_config.encode_to_text())
	for name: String in changes:
		if name == "song":
			if identity:
				next.set_value("songs", identity, int(changes[name]))
		elif LIMITS.has(name):
			if name in ["music", "hits"] and changes[name] == 0 and value(name) > 0:
				next.set_value("before_mute", name, value(name))
			next.set_value("play", name, int(changes[name]))
	var error := next.save(FILE + ".tmp") if _persist else OK
	if _persist and error == OK:
		error = DirAccess.rename_absolute(FILE + ".tmp", FILE)
	if error == OK:
		_config = next
		_pending_frames = false
		if changes.has("frame_mode") or changes.has("custom_fps") or changes.has("fps_counter"):
			frame_preferences_changed.emit()
		if changes.has("global") or changes.has("song") or changes.has("visual") or changes.has("stable"):
			offsets_changed.emit()
	return error

# Shortcuts apply immediately. Defer file replacement until play stops.
func frame_shortcut(key: String, setting: int, in_round: bool) -> Error:
	if key not in ["frame_mode", "fps_counter"]:
		return ERR_INVALID_PARAMETER
	if not in_round:
		return write({key: setting}, "")
	_config.set_value("play", key, setting)
	_pending_frames = true
	frame_preferences_changed.emit()
	return OK

func flush_frames() -> Error:
	return write({}, "") if _pending_frames else OK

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
	bridge.ShowRace = value("race") == 1
	var timing := offsets(chart)
	bridge.Configure(timing.global, timing.song, stable_ms(chart, timing), timing.visual,
		value("music"), value("hits"), chart.get("from", 0), chart.get("to", 0), chart.get("loop", false))
