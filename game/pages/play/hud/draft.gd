extends RefCounted
## The editor owns a disposable copy. One drag or slider stroke is one undo step.
const Profiles := preload("res://app/hud_profiles.gd")
const HISTORY_LIMIT := 64

var mode: int
var selected := Profiles.AREA
var skin := ""
var clearing := false
var _profiles: Profiles
var _drafts := {}
var _defaults: Dictionary
var _undo: Array[Dictionary] = []
var _redo: Array[Dictionary] = []
var _start := {}

var layouts: Dictionary:
	get:
		if not _drafts.has(skin):
			var groups := {}
			for key: int in Profiles.MODES:
				groups[key] = source_layout(skin, key)
			_drafts[skin] = groups
		return _drafts[skin]
var current: Dictionary:
	get: return layouts[mode]
var can_undo: bool:
	get: return not _undo.is_empty()
var can_redo: bool:
	get: return not _redo.is_empty()

func _init(profiles: Profiles, keys: int, defaults: Dictionary) -> void:
	mode = Profiles.group(keys)
	_defaults = defaults
	_profiles = profiles

func select_skin(id: String) -> void:
	finish()
	skin = id

func source_layout(id: String, group: int) -> Dictionary:
	if _drafts.has(id):
		return _drafts[id][group].duplicate(true)
	return {} if clearing else _profiles.layout(group, id)

func has_layout(id: String, group: int) -> bool:
	if _drafts.has(id):
		return not _drafts[id][group].is_empty()
	return not clearing and _profiles.has_layout(group, id)

func commit() -> Error:
	finish()
	return _profiles.save_changes(_drafts, clearing)

func ids() -> Array:
	var all := Profiles.ITEMS.keys()
	for id: String in current:
		if id.contains("_"):
			all.append(id)
	return all

func ensure_selection() -> void:
	if selected.contains("_") and not current.has(selected):
		selected = Profiles.kind(selected)

func can_duplicate() -> bool:
	if selected == Profiles.AREA:
		return false
	var copies := 0
	var images := 1
	for id: String in current:
		if id.contains("_"):
			copies += 1
			images += int(Profiles.kind(id) == "Image")
	return copies < Profiles.COPY_LIMIT and (Profiles.kind(selected) != "Image" or images < Profiles.IMAGE_LIMIT)

func duplicate_item(center: Vector2) -> void:
	if not can_duplicate():
		return
	finish()
	begin()
	var base := Profiles.kind(selected)
	for index in range(2, Profiles.COPY_LIMIT + 2):
		var id := "%s_%d" % [base, index]
		if current.has(id):
			continue
		var item: Dictionary = current.get(selected, {}).duplicate(true)
		item.erase("visible")
		item.center = center.clamp(Vector2.ZERO, Vector2.ONE)
		current[id] = item
		selected = id
		break
	finish()

func remove_item() -> void:
	if not selected.contains("_"):
		return
	finish()
	begin()
	current.erase(selected)
	ensure_selection()
	finish()

func shown(id: String) -> bool:
	return id == Profiles.AREA or current.get(id, {}).get("visible", _defaults.get(id, true))

func value(property: String) -> int:
	return current.get(selected, {}).get(property, 100)

func _snapshot() -> Dictionary:
	return {"skin": skin, "mode": mode, "selected": selected, "entries": current.duplicate(true)}

func begin() -> void:
	if _start.is_empty():
		_start = _snapshot()

func finish() -> void:
	if not _start:
		return
	if _start.entries != current:
		_record(_start)
	_start = {}

func _record(entry: Dictionary) -> void:
	_undo.push_back(entry)
	if _undo.size() > HISTORY_LIMIT:
		_undo.pop_front()
	_redo.clear()

func step(redo: bool) -> void:
	finish()
	var from := _redo if redo else _undo
	if from.is_empty():
		return
	var entry: Dictionary = from.pop_back()
	var to := _undo if redo else _redo
	if entry.has("all"):
		to.push_back({"all": _drafts, "clearing": clearing})
		_drafts = entry.all
		clearing = entry.clearing
		return
	skin = entry.skin
	mode = entry.mode
	to.push_back(_snapshot())
	selected = entry.selected
	layouts[mode] = entry.entries

func change(property: String, amount: Variant) -> void:
	var item: Dictionary = current.get(selected, {})
	var fallback: Variant = null
	match property:
		"scale", "width", "height":
			amount = clampi(amount, Profiles.min_scale(selected), Profiles.max_scale(selected))
			fallback = 100
		"opacity":
			amount = clampi(amount, Profiles.MIN_OPACITY, 100)
			fallback = 100
		"visible":
			fallback = _defaults.get(selected, true)
		"style":
			fallback = ""
		"template":
			fallback = Profiles.DEFAULT_TEXT
		"builtin", "show_ms":
			fallback = false
		"metric":
			fallback = 0
	if amount == fallback:
		item.erase(property)
	else:
		item[property] = amount
	if item.is_empty() and not selected.contains("_"):
		current.erase(selected)
	else:
		current[selected] = item

func toggle(id: String, initial := {}) -> void:
	if id == Profiles.AREA:
		return
	selected = id
	begin()
	if initial and not current.has(id):
		current[id] = initial
	change("visible", not shown(id))
	finish()

func restore_item() -> void:
	begin()
	if selected.contains("_"):
		current[selected] = {"center": current[selected].get("center", Vector2(0.5, 0.5))}
	else:
		current.erase(selected)
	finish()

func restore_all() -> void:
	finish()
	_record({"all": _drafts, "clearing": clearing})
	_drafts = {}
	clearing = true

func copy_from(id: String, group: int) -> void:
	begin()
	layouts[mode] = source_layout(id, group)
	finish()

func import_pack(pack: Dictionary) -> bool:
	finish()
	if pack.kind == "layout":
		begin()
		layouts[mode] = pack.items
		selected = Profiles.AREA
		finish()
		return true
	var base: String = pack.items.keys()[0]
	var item: Dictionary = pack.items[base]
	var previous := selected
	selected = base
	if shown(base) or current.has(base):
		if not can_duplicate():
			selected = previous
			return false
		for n in range(2, Profiles.COPY_LIMIT + 2):
			var id := "%s_%d" % [base, n]
			if not current.has(id):
				selected = id
				break
	var target := selected
	selected = previous
	begin()
	selected = target
	current[selected] = item
	finish()
	return true

func replace(source: int, preset := {}) -> void:
	begin()
	var area: Dictionary = current.get(Profiles.AREA, {})
	match source:
		-1:
			layouts[mode] = {}
		-2:
			layouts[mode] = {"Score": {"visible": false}, "Accuracy": {"visible": false},
				"Combo": {"visible": false}, "Difference": {"visible": false},
				"Health": {"visible": false}, "HitError": {"visible": false}}
		-3:
			layouts[mode] = {"Track": {"visible": true}, "Clock": {"visible": true}, "Grades": {"visible": true},
				"Bpm": {"visible": true}, "Rate": {"visible": true}, "MaxCombo": {"visible": true},
				"Keys": {"visible": true}, "Percent": {"visible": true}}
		-4:
			layouts[mode] = preset
		_:
			layouts[mode] = layouts[source].duplicate(true)
	if source in [-2, -3, -4] and area:
		current[Profiles.AREA] = area
	finish()
