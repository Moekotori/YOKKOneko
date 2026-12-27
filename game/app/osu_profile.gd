extends RefCounted
## Turn a validated source snapshot into independently selectable preferences.
const Keys := preload("res://app/shortcuts.gd")
const LANES := ["4K", "7K", "9K", "center_alt"]
const GROUPS := ["lanes", "actions", "catalog", "skin", "speed", "visuals", "mix", "offset"]

static func groups(data: Dictionary) -> Dictionary:
	var result := {"lanes": {}, "actions": {}, "visuals": {}, "mix": {}, "offset": {},
		"skin": data.skin, "speed": data.speed, "catalog": {"entries": data.catalog}}
	for id: String in data.bindings:
		if id in Keys.DEFAULTS or Keys.Slots.is_extra(id, Keys.DEFAULTS, LANES):
			var group: Dictionary = result.lanes if id.get_slice(":", 0) in LANES else result.actions
			group[id] = Array(data.bindings[id])
	for id: String in data.settings:
		match id:
			"global": result.offset[id] = data.settings[id]
			"music", "hits": result.mix[id] = data.settings[id]
			_: result.visuals[id] = data.settings[id]
	return result

# Try a complete swap first. If a single row is invalid or collides with a
# local shortcut, keep that row and still import all independent assignments.
static func merge(current: Dictionary, rows: Dictionary) -> Dictionary:
	var draft := current.duplicate(true)
	var skipped := PackedStringArray()
	var candidates := {}
	for id: String in rows:
		var bank := id.get_slice(":", 0)
		if id not in Keys.DEFAULTS and not Keys.Slots.is_extra(id, Keys.DEFAULTS, LANES):
			skipped.append(id)
			continue
		var row := Array(rows[id])
		if id not in LANES:
			var filtered := []
			for code: int in row:
				if code in [KEY_NONE, KEY_UNKNOWN]:
					if bank not in skipped:
						skipped.append(bank)
				elif not filtered.has(code):
					filtered.append(code)
			row = filtered
		if row.is_empty() or (id in LANES and row.size() != Keys.DEFAULTS[id].size()) or row.has(KEY_NONE) or row.has(KEY_UNKNOWN):
			if bank not in skipped:
				skipped.append(bank)
		else:
			candidates[id] = row
	_assign(draft, candidates)
	var count_applied := candidates.size()
	if Keys.conflict(draft) and not Keys.conflict(current):
		draft = current.duplicate(true)
		var pending := candidates.duplicate()
		while pending:
			var count := pending.size()
			for id: String in pending.keys():
				var next := draft.duplicate(true)
				_assign(next, {id: pending[id]})
				if not Keys.conflict(next):
					draft = next
					pending.erase(id)
			if count == pending.size():
				break
		count_applied -= pending.size()
		for id: String in pending:
			var bank := id.get_slice(":", 0)
			if bank not in skipped:
				skipped.append(bank)
			if id in LANES or pending[id].size() < 2:
				continue
			var kept := []
			for code in pending[id]:
				var next := draft.duplicate(true)
				_assign(next, {id: kept + [code]})
				if not Keys.conflict(next):
					kept.append(code)
					draft = next
			if kept:
				count_applied += 1
	return {"draft": draft, "skipped": skipped, "count": count_applied}

static func _assign(draft: Dictionary, rows: Dictionary) -> void:
	for bank in ["4K", "7K", "9K"]:
		if rows.has(bank):
			for i in Keys.DEFAULTS[bank].size():
				draft.erase(Keys.Slots.extra_id(bank, i))
	draft.merge(rows.duplicate(true), true)
	if rows.has("retry") and draft.retry_alt[0] in rows.retry:
		draft.retry_alt = [KEY_NONE]
	# Keep imported lanes intact, including Z. Only move a colliding scratch.
	if rows.has("4K") or rows.has("7K"):
		Keys.fit_bms(draft, ["scratch"])
