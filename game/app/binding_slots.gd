extends RefCounted
## The numbered lane rows keep their fixed widths. Extra bindings are stored
## under individual lane IDs so that appending a key never creates a new lane.
const POINTER := 0x7f0000
const MOUSE_NAMES := ["", "M1", "M2", "M3", "MW↑", "MW↓", "MW←", "MW→", "M4", "M5"]
const MAX_KEYS := 64

static func is_mouse(code: int) -> bool:
	return code > POINTER and code < POINTER + MOUSE_NAMES.size()

static func extra_id(id: String, index: int) -> String:
	return "%s:%d" % [id, index]

static func is_extra(id: String, defaults: Dictionary, banks: Array) -> bool:
	var bank := id.get_slice(":", 0)
	if bank not in banks:
		return false
	var i := id.get_slice(":", 1).to_int()
	return i >= 0 and i < defaults[bank].size() and id == extra_id(bank, i)

static func all_keys(rows: Dictionary, bank: String) -> Array:
	var codes: Array = rows[bank].duplicate()
	for i in rows[bank].size():
		codes.append_array(rows.get(extra_id(bank, i), []))
	return codes

static func append_key(rows: Dictionary, id: String, index: int, lane: bool, code: int) -> void:
	if rows[id][index] == code:
		return
	var key := extra_id(id, index) if lane else id
	var list: Array = rows.get(key, [])
	if list.size() >= MAX_KEYS or code in list:
		return
	if list == [KEY_NONE]:
		list.clear()
	list.append(code)
	rows[key] = list

static func remove_last(rows: Dictionary, id: String, index: int, lane: bool) -> void:
	var key := extra_id(id, index) if lane else id
	if not rows.has(key):
		return
	var list: Array = rows[key]
	if lane or list.size() > 1:
		list.pop_back()
	if list.is_empty():
		rows.erase(key)
