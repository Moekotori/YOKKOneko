extends RefCounted
## Keyboard shortcuts and optional controller bindings share the same lane order.
const Devices := preload("res://app/device_bindings.gd")
const FILE := "user://shortcuts.cfg"
const DEFAULTS := {
	"4K": [KEY_D, KEY_F, KEY_J, KEY_K],
	"7K": [KEY_S, KEY_D, KEY_F, KEY_SPACE, KEY_J, KEY_K, KEY_L],
	"center_alt": [KEY_NONE],
	"9K": [KEY_A, KEY_S, KEY_D, KEY_F, KEY_SPACE, KEY_J, KEY_K, KEY_L, KEY_SEMICOLON],
	"scratch": [KEY_Z],
	"dp_left": [KEY_A, KEY_Z, KEY_S, KEY_X, KEY_D, KEY_C, KEY_F, KEY_V],
	"dp_right": [KEY_M, KEY_K, KEY_COMMA, KEY_L, KEY_PERIOD, KEY_SEMICOLON, KEY_SLASH, KEY_APOSTROPHE],
	"pause": [KEY_ESCAPE], "retry": [KEY_QUOTELEFT], "slower": [KEY_F3], "faster": [KEY_F4],
	"mods": [KEY_F1], "random": [KEY_F2], "like": [KEY_F], "art": [KEY_V], "sources": [KEY_O],
	"judgement": [KEY_F6], "offset": [KEY_F7],
	"playback": [KEY_S], "mute": [KEY_M],
	"select": [KEY_P], "editor": [KEY_E], "download": [KEY_D], "library": [KEY_B], "options": [KEY_O],
}
const HOME := ["select", "editor", "download", "library", "options", "playback", "mute"]
const HOME_MUSIC := {KEY_F1: "previous", KEY_F3: "playback", KEY_F5: "next"}
const MEDIA := {KEY_MEDIAPREVIOUS: "previous", KEY_MEDIAPLAY: "playback", KEY_MEDIANEXT: "next"}
const SELECT := ["mods", "random", "like", "art", "sources", "playback", "mute", "judgement", "offset"]
const ROUND := ["pause", "retry", "slower", "faster", "offset"]
const BANKS := ["4K", "7K", "9K", "scratch", "dp_left", "dp_right"]
const LAYOUTS := [["4K", "scratch"], ["7K", "scratch"], ["9K"], ["dp_left", "dp_right"]]
const MENUS := [KEY_SPACE, KEY_ENTER, KEY_KP_ENTER, KEY_UP, KEY_DOWN, KEY_LEFT, KEY_RIGHT, KEY_F11, KEY_TAB]
var values := DEFAULTS.duplicate(true)
var devices := Devices.blank(DEFAULTS, BANKS + ROUND)
var source := ""
var auto_scratch := false
var scratch_axis := -1
var persist := true
const WIDTHS := [4, 5, 6, 7, 8, 9, 10, 12, 14, 16]

static func physical(event: InputEventKey) -> int:
	return event.physical_keycode if event.physical_keycode else event.keycode

static func settings_shortcut(event: InputEventKey) -> bool:
	return event.is_command_or_control_pressed() and not event.alt_pressed and not event.shift_pressed \
		and (event.keycode == KEY_O or (event.keycode == KEY_NONE and physical(event) == KEY_O))

static func caption(code: int) -> String:
	if code == KEY_ESCAPE:
		return "ESC"
	if code >= 33 and code <= 126:
		return String.chr(code)
	return OS.get_keycode_string(code).to_upper().replace("KP ", "KP")

func label(id: String) -> String:
	var code: int = values[id][0]
	return ("Alt+" if id in SELECT and code >= 33 and code <= 126 else "") + caption(code)

static func menu_shortcut(event: InputEventKey) -> String:
	if event.is_command_or_control_pressed() and not event.alt_pressed and not event.shift_pressed:
		match physical(event):
			KEY_B: return "download"
			KEY_P: return "profile"
			KEY_F4: return "mute"
	return ""

func home_action(event: InputEventKey) -> String:
	var bound := action(event, HOME)
	if bound or event.get_modifiers_mask() != 0:
		return bound
	var code := physical(event)
	return HOME_MUSIC.get(code, MEDIA.get(code, ""))

func selection_action(event: InputEventKey) -> String:
	if event.is_command_or_control_pressed():
		return menu_shortcut(event)
	var code := physical(event)
	if code >= 33 and code <= 126 and not event.alt_pressed:
		return ""
	var bound := action(event, SELECT)
	if bound or event.get_modifiers_mask() != 0:
		return bound
	return MEDIA.get(code, "")

func action(event: InputEventKey, context: Array) -> String:
	var key := physical(event)
	for id: String in context:
		if key == values[id][0]:
			return id
	return ""

func lanes(count: int) -> PackedInt32Array:
	return PackedInt32Array(lane_row(count, values))

func center_alt(count: int) -> int:
	return values.center_alt[0] if count == 7 else KEY_NONE

func bound_keys(count: int) -> PackedInt32Array:
	var keys := lanes(count)
	if center_alt(count):
		keys.append(center_alt(count))
	return keys

func lane_caption(count: int, index: int, code: int) -> String:
	var alt := center_alt(count)
	return caption(code) + "/" + caption(alt) if alt and index == 3 else caption(code)

static func lane_row(count: int, rows: Dictionary) -> Array:
	match count:
		5: return rows.scratch + rows["4K"]
		6: return rows.scratch + rows["7K"].slice(1, 6)
		8: return rows.scratch + rows["7K"]
		10, 12, 14, 16:
			var left: Array = rows.dp_left
			var right: Array = rows.dp_right
			var inner: Array = left.slice(2, 7) + right.slice(1, 6) if count <= 12 else left.slice(1) + right.slice(0, 7)
			if count in [12, 16]:
				inner = [left.front()] + inner + [right.back()]
			return inner
		_: return rows["%dK" % count]

func device_row(kind: String, count: int, actions: Array) -> PackedStringArray:
	var row := PackedStringArray(lane_row(count, devices[kind])) if count else PackedStringArray()
	for id: String in actions:
		row.append(devices[kind][id][0])
	return row

func modified() -> bool:
	return values != DEFAULTS or auto_scratch or scratch_axis != -1 or Devices.any(devices)

# Old profiles and osu! imports can already use Z or a DP key for another action.
static func fit_bms(draft: Dictionary, ids: Array) -> void:
	var controls := []
	for action_id: String in ROUND:
		controls.append_array(draft[action_id])
	for id: String in ids:
		var taken := controls.duplicate()
		if id == "scratch":
			taken += draft["4K"] + draft["7K"]
		elif id == "9K":
			taken += draft["9K"]
		else:
			taken += draft.dp_left + draft.dp_right
		for i in draft[id].size():
			var key: Variant = draft[id][i]
			if key not in controls and (id != "scratch" or key not in taken):
				continue
			for code in [KEY_Z, KEY_A, KEY_X, KEY_C] + range(KEY_A, KEY_Z + 1):
				if code not in taken:
					draft[id][i] = code
					taken.append(code)
					break

static func conflict(draft: Dictionary) -> String:
	for id: String in DEFAULTS:
		var row: Array = draft[id]
		if row.size() != DEFAULTS[id].size():
			return id
		for code: Variant in row:
			if id == "center_alt" and code is int and code == KEY_NONE:
				continue
			if not code is int or code <= 0 or code >= KEY_UNKNOWN or code in [
					KEY_SHIFT, KEY_CTRL, KEY_ALT, KEY_META, KEY_CAPSLOCK, KEY_NUMLOCK, KEY_SCROLLLOCK]:
				return id
			if code == KEY_ESCAPE and id != "pause":
				return id
			if OS.get_keycode_string(code).is_empty() or row.count(code) > 1:
				return id
			if (id in HOME or id in SELECT) and code in MENUS:
				return id
			if id in HOME and code in [KEY_F, KEY_J]:
				return id
			if id in SELECT and code in [KEY_PAGEUP, KEY_PAGEDOWN, KEY_SLASH]:
				return id
			if id in ROUND and code in [KEY_ENTER, KEY_KP_ENTER, KEY_SPACE, KEY_TAB]:
				return id
	var contexts := [HOME, SELECT, ROUND + ["7K", "center_alt"]]
	for layout: Array in LAYOUTS:
		contexts.append(ROUND + layout)
	return duplicate_binding(draft, contexts)

static func duplicate_binding(draft: Dictionary, contexts: Array) -> String:
	for context: Array in contexts:
		var seen := {}
		for id: String in context:
			for code: Variant in draft[id]:
				if not code:
					continue
				if seen.has(code):
					return id
				seen[code] = true
	return ""

static func device_problem(rows: Dictionary, axis: int) -> String:
	for layout: Array in LAYOUTS:
		var id := duplicate_binding(rows, [ROUND + layout])
		if id:
			return id
	return Devices.axis_conflict(rows, axis, ROUND)

func restore(path := FILE) -> void:
	if not persist:
		return
	var prefs := ConfigFile.new()
	if prefs.load(path) != OK:
		return
	var draft := DEFAULTS.duplicate(true)
	for id: String in DEFAULTS:
		var row: Variant = prefs.get_value("bindings", id, draft[id])
		if row is Array:
			draft[id] = row
	# Preserve custom assignments, including a lane already bound to the grave key.
	var legacy := not prefs.has_section_key("bindings", "version")
	if legacy and draft.retry == [KEY_R] and not BANKS.any(func(id): return KEY_QUOTELEFT in draft[id]) and not ROUND.any(func(id): return KEY_QUOTELEFT in draft[id]):
		draft.retry = [KEY_QUOTELEFT]
	if legacy and draft.select == [KEY_S] and draft.playback == [KEY_P] and not SELECT.any(func(id): return KEY_S in draft[id]):
		draft.select = [KEY_P]
		draft.playback = [KEY_S]
	var missing := []
	for id in ["scratch", "dp_left", "dp_right", "9K"]:
		if not prefs.has_section_key("bindings", id):
			missing.append(id)
	fit_bms(draft, missing)
	# Existing home bindings take priority over the new download shortcut.
	if not prefs.has_section_key("bindings", "download"):
		for code in range(KEY_D, KEY_Z + 1):
			if code not in [KEY_F, KEY_J] and not HOME.any(func(id): return id != "download" and code in draft[id]):
				draft.download = [code]
				break
	# Resolve missing bindings independently, even if both F6 and F7 were taken.
	for id in ["judgement", "offset"]:
		if prefs.has_section_key("bindings", id):
			continue
		var context := SELECT.duplicate()
		if id == "offset":
			context += ROUND + BANKS
		elif not prefs.has_section_key("bindings", "offset"):
			# Preserve the earlier judgement fallback before allocating the new shortcut.
			context.erase("offset")
		for code in range(DEFAULTS[id][0], KEY_F24 + 1) + range(KEY_A, KEY_Z + 1):
			if code not in MENUS and not context.any(func(other): return other != id and code in draft[other]):
				draft[id] = [code]
				break
	if conflict(draft).is_empty():
		values = draft
		auto_scratch = prefs.get_value("bms", "auto", false) == true
		var axis: Variant = prefs.get_value("bms", "axis", -1)
		scratch_axis = axis if axis is int and axis >= -1 and axis <= 3 else -1
	var last: Variant = prefs.get_value("osu", "source", "")
	if last is String:
		source = last
	devices = Devices.blank(DEFAULTS, BANKS + ROUND)
	Devices.restore(devices, prefs, scratch_axis, device_problem)

func apply(draft: Dictionary, path: String, file := FILE, automatic := auto_scratch, axis := scratch_axis, external := devices) -> bool:
	if not conflict(draft).is_empty():
		return false
	var prefs := ConfigFile.new()
	if not Devices.write(external, prefs, axis, device_problem, DEFAULTS, BANKS + ROUND):
		return false
	for id: String in DEFAULTS:
		prefs.set_value("bindings", id, draft[id])
	prefs.set_value("bindings", "version", 2)
	prefs.set_value("osu", "source", path)
	prefs.set_value("bms", "auto", automatic)
	prefs.set_value("bms", "axis", axis)
	if persist and prefs.save(file) != OK:
		return false
	values = draft.duplicate(true)
	devices = external.duplicate(true)
	auto_scratch = automatic
	scratch_axis = axis
	source = path
	return true
