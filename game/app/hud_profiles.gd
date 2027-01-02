extends RefCounted
## Only store overrides. Removing one returns that item to the current skin.
const FILE := "user://hud-layout.cfg"
const MODES := [4, 7, 0]
const AREA := "PlayArea"
const ITEMS := {
	"Score": "hud.score", "Accuracy": "hud.accuracy", "Combo": "hud.combo",
	"Rating": "hud.rating", "HitError": "hud.hit_error", "Difference": "hud.difference",
	"Ceiling": "hud.ceiling", "Grades": "hud.grades", "MaxCombo": "hud.max_combo", "Misses": "hud.misses",
	"Progress": "hud.progress", "Health": "hud.health", "Clock": "hud.clock", "Track": "hud.track",
	"Bpm": "hud.bpm", "Rate": "hud.rate", "Remaining": "hud.remaining", "Percent": "hud.percent", "Keys": "hud.keys",
	"PP": "hud.pp", "UR": "hud.ur", "CPS": "hud.cps", "Flow": "hud.flow", "Text": "hud.text", "Image": "hud.image",
	"DanMeter": "hud.dan_meter", "Target": "hud.target", "Curve": "hud.curve", "Load": "hud.load", "Bias": "hud.bias", "Run": "hud.run"
}
const INFO := ["Progress", "Health", "Clock", "Track", "Bpm", "Rate", "Remaining", "Percent", "Keys"]
const TRAINING := ["DanMeter", "Target", "Curve", "Load", "Bias", "Run"]
const EXTRAS := ["PP", "UR", "CPS", "Flow", "Text", "Image"]
const CURVES := ["hud.pressure", "hud.hands", "hud.density", "hud.repeats", "hud.holds"]
const STYLES := ["", "glass", "neon", "stripe"]
const COPY_LIMIT := 48
const IMAGE_LIMIT := 8
const TEMPLATE_LIMIT := 180
const DEFAULT_TEXT := "{Title}  ·  {Accuracy}  /  {Combo}×"
const AREA_MAX := 180
const MIN_SCALE := 50
const MAX_SCALE := 200
const MIN_OPACITY := 10
const COLORABLE := ["Score", "Accuracy", "Combo", "Ceiling", "Track", "Clock", "Progress",
	"Bpm", "Rate", "MaxCombo", "Misses", "Remaining", "Percent", "Keys", "PP", "UR", "CPS", "Flow", "Text", "Image",
	"Target", "Load", "Bias", "Run"]
const SKINNABLE := ["Score", "Accuracy", "Combo", "Rating", "Health", "Progress"]
var pictures := preload("res://app/hud_pictures.gd").new()
var _values := {}
var _persist: bool

func _init(persist := false) -> void:
	_persist = persist
	var config := ConfigFile.new()
	if not persist or config.load(FILE) != OK:
		return
	# Old numeric sections remain the initial layout for every unedited skin.
	var names := RegEx.create_from_string("^(?:skin/(?:default|[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})/)?[047]$")
	for section: String in config.get_sections():
		if not names.search(section):
			continue
		var entries := {}
		for id: String in config.get_section_keys(section):
			if valid_id(id):
				entries[id] = config.get_value(section, id)
		var clean := sanitize(entries)
		var cleared: Variant = config.get_value(section, "_empty", false)
		if clean or (section.begins_with("skin/") and cleared is bool and cleared):
			_values[section] = clean

static func group(keys: int) -> int:
	return keys if keys in MODES else 0

static func kind(id: String) -> String:
	return id.get_slice("_", 0)

static func valid_id(id: String) -> bool:
	if id == AREA or ITEMS.has(id):
		return true
	var base := kind(id)
	if not ITEMS.has(base):
		return false
	var n := id.get_slice("_", 1).to_int()
	return n >= 2 and n <= COPY_LIMIT + 1 and id == "%s_%d" % [base, n]

static func label(id: String) -> String:
	return "hud.area" if id == AREA else ITEMS[kind(id)]

static func caption(id: String) -> String:
	var text := String(TranslationServer.translate(label(id)))
	return text if not id.contains("_") else text + "  ·  " + id.get_slice("_", 1)

static func min_scale(id: String) -> int:
	return 10 if kind(id) == "Image" else MIN_SCALE

static func max_scale(id: String) -> int:
	if id == AREA:
		return AREA_MAX
	if kind(id) == "Image":
		return 500
	return 100 if kind(id) == "Progress" else MAX_SCALE

static func _validate(id: String, raw: Variant) -> Dictionary:
	var item := {}
	if not raw is Dictionary:
		return item
	var base := kind(id)
	if id != AREA and raw.get("style") is String and raw.style in STYLES and raw.style:
		item.style = raw.style
	if base == "Text" and raw.get("template") is String:
		item.template = raw.template.left(TEMPLATE_LIMIT)
	if base == "Image" and raw.get("image") is String:
		var asset: String = raw.image
		if preload("res://app/hud_pictures.gd").valid(asset):
			item.image = asset.to_lower()
	if id != AREA and raw.get("visible") is bool:
		item.visible = raw.visible
	if raw.get("builtin") is bool and raw.builtin and base in SKINNABLE:
		item.builtin = true
	if base == "HitError" and raw.get("show_ms") is bool and raw.show_ms:
		item.show_ms = true
	if base == "Curve" and raw.get("metric") is int and raw.metric > 0 and raw.metric < CURVES.size():
		item.metric = raw.metric
	if raw.get("center") is Vector2 and raw.center.is_finite():
		item.center = raw.center.clamp(Vector2.ZERO, Vector2.ONE)
	if raw.get("color") is Color and base in COLORABLE:
		var color: Color = raw.color
		if is_finite(color.r) and is_finite(color.g) and is_finite(color.b):
			item.color = Color(color.clamp(), 1.0)
	if raw.get("scale") is int:
		var scale := clampi(raw.scale, min_scale(id), max_scale(id))
		if scale != 100:
			item.scale = scale
	if id == AREA:
		for dimension: String in ["width", "height"]:
			if raw.get(dimension) is int:
				var value := clampi(raw[dimension], MIN_SCALE, AREA_MAX)
				if value != 100:
					item[dimension] = value
		return item
	if raw.get("opacity") is int:
		var opacity := clampi(raw.opacity, MIN_OPACITY, 100)
		if opacity != 100:
			item.opacity = opacity
	return item

static func sanitize(entries: Dictionary) -> Dictionary:
	var clean := {}
	var copies := 0
	var images := 0
	for key: Variant in entries:
		# Dot assignment (e.g. draft.HitError) creates a StringName key.
		if not (key is String or key is StringName) or not entries[key] is Dictionary:
			continue
		var id := String(key)
		if not valid_id(id):
			continue
		var extra := id.contains("_")
		if extra:
			if copies >= COPY_LIMIT or (kind(id) == "Image" and images >= IMAGE_LIMIT - 1):
				continue
			copies += 1
			images += int(kind(id) == "Image")
		var item := _validate(id, entries[id])
		if item or extra:
			clean[id] = item
	return clean

static func _section(mode: int, skin: String) -> String:
	return "skin/%s/%d" % [skin if skin else "default", mode]

func _stored(keys: int, skin: String) -> Dictionary:
	var mode := group(keys)
	return _values.get(_section(mode, skin), _values.get(str(mode), {}))

func layout(keys: int, skin := "") -> Dictionary:
	return _stored(keys, skin).duplicate(true)

func has_layout(keys: int, skin: String) -> bool:
	return not _stored(keys, skin).is_empty()

func prepare_pictures(keys: int, skin: String) -> void:
	pictures.prepare(_stored(keys, skin))

func uses_panel(keys: int, skin: String, panel: String) -> bool:
	var entries := _stored(keys, skin)
	for id: String in entries:
		if kind(id) == panel and entries[id].get("visible", id != panel):
			return true
	return false

# Expand presentation-only defaults without writing them into saved overrides.
func display(entries: Dictionary) -> Dictionary:
	var result := pictures.display(entries)
	for id: String in entries:
		if kind(id) == "Text" and not entries[id].has("template"):
			result[id] = entries[id].duplicate()
			result[id].template = DEFAULT_TEXT
	return result

func release_pictures() -> void:
	pictures.finish(_values)

func modified() -> bool:
	return not _values.is_empty()

func save(drafts: Dictionary, skin := "") -> Error:
	return save_changes({skin: drafts}, false)

func save_changes(changes: Dictionary, clear_all: bool) -> Error:
	var next := {} if clear_all else _values.duplicate()
	for skin: String in changes:
		for mode: int in changes[skin]:
			if mode not in MODES:
				continue
			var section := _section(mode, skin)
			var clean := sanitize(changes[skin][mode])
			if clean == next.get(str(mode), {}):
				next.erase(section)
			else:
				next[section] = clean
	if _persist and next != _values:
		var error := _write(next)
		if error != OK:
			return error
	_values = next
	return OK

static func _write(values: Dictionary) -> Error:
	var config := ConfigFile.new()
	for section: String in values:
		var entries: Dictionary = values[section]
		# An explicitly reset skin must stay empty even with a legacy layout.
		if entries.is_empty():
			config.set_value(section, "_empty", true)
		for id: String in entries:
			config.set_value(section, id, entries[id])
	var error := config.save(FILE + ".tmp")
	if error == OK:
		error = DirAccess.rename_absolute(FILE + ".tmp", FILE)
	return error
