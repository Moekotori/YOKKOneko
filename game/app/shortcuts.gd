extends RefCounted
## Keyboard shortcuts and optional controller bindings share the same lane order.
const Devices := preload("res://app/device_bindings.gd")
const Slots := preload("res://app/binding_slots.gd")
const FILE := "user://shortcuts.cfg"
const Mania := preload("res://app/mania_bindings.gd")
const BASE := {
	"4K": [KEY_D, KEY_F, KEY_J, KEY_K],
	"7K": [KEY_S, KEY_D, KEY_F, KEY_SPACE, KEY_J, KEY_K, KEY_L],
	"center_alt": [KEY_NONE],
	"9K": [KEY_A, KEY_S, KEY_D, KEY_F, KEY_SPACE, KEY_J, KEY_K, KEY_L, KEY_SEMICOLON],
	"scratch": [KEY_Z],
	"dp_left": [KEY_A, KEY_Z, KEY_S, KEY_X, KEY_D, KEY_C, KEY_F, KEY_V],
	"dp_right": [KEY_M, KEY_K, KEY_COMMA, KEY_L, KEY_PERIOD, KEY_SEMICOLON, KEY_SLASH, KEY_APOSTROPHE],
	"pause": [KEY_ESCAPE], "retry": [KEY_QUOTELEFT], "slower": [KEY_F3], "faster": [KEY_F4],
	"mods": [KEY_F1], "random": [KEY_F2], "like": [KEY_F], "art": [KEY_V], "sources": [KEY_O],
	"judgement": [KEY_F6], "offset": [KEY_F7], "startpos": [KEY_F8],
	"playback": [KEY_S], "mute": [KEY_M],
	"select": [KEY_P], "editor": [KEY_E], "download": [KEY_D], "library": [KEY_B], "options": [KEY_O],
	"previous": [0], "next": [0], "music_play": [0], "profile": [0],
	"beatmap_options": [0], "undo_random": [0], "clear_mods": [0], "rate_up": [0], "rate_down": [0],
	"skip": [0], "quick_exit": [0], "retry_alt": [0], "toggle_hud": [0], "board": [0],
	"offset_up": [0], "offset_down": [0],
	"volume_up": [0], "volume_down": [0], "prev_set": [0], "next_set": [0], "go_home": [0],
	"replay_pause": [0], "replay_menu": [0], "step_forward": [0], "step_back": [0],
	"seek_forward": [0], "seek_back": [0], "nav_back": [0],
}
static var DEFAULTS := Mania.defaults(BASE)
const HOME_EXTRA := ["previous", "next", "music_play", "profile", "volume_up", "volume_down"]
const SELECT_EXTRA := ["beatmap_options", "undo_random", "clear_mods", "rate_up", "rate_down", "profile",
	"options", "download", "volume_up", "volume_down", "prev_set", "next_set", "go_home", "nav_back"]
const ROUND_EXTRA := ["quick_exit", "retry_alt", "toggle_hud", "board", "offset_up", "offset_down"]
const REPLAY := ["replay_pause", "replay_menu", "step_forward", "step_back", "seek_forward", "seek_back"]
const IMPORTED_SELECT := ["mods", "random", "beatmap_options", "undo_random", "clear_mods", "rate_up", "rate_down",
	"volume_up", "volume_down", "prev_set", "next_set", "go_home", "profile", "nav_back"]
const MODIFIERS := KEY_MASK_CTRL | KEY_MASK_SHIFT | KEY_MASK_ALT
const HOME := ["select", "editor", "download", "library", "options", "playback", "mute"]
const HOME_MUSIC := {KEY_F1: "previous", KEY_F3: "playback", KEY_F5: "next"}
const MEDIA := {KEY_MEDIAPREVIOUS: "previous", KEY_MEDIAPLAY: "playback", KEY_MEDIANEXT: "next"}
const SELECT := ["mods", "random", "like", "art", "sources", "playback", "mute", "judgement", "offset", "startpos"]
const HOME_BINDINGS := HOME + HOME_EXTRA
const SELECT_BINDINGS := SELECT + SELECT_EXTRA
const ROUND := ["pause", "retry", "slower", "faster", "offset"]
const STANDARD := ["4K", "7K", "9K", "scratch", "dp_left", "dp_right"]
const BANKS := STANDARD + Mania.EXTRA
const LAYOUTS := [["4K", "scratch"], ["7K", "scratch"], ["9K"], ["dp_left", "dp_right"]]
const MENUS := [KEY_SPACE, KEY_ENTER, KEY_KP_ENTER, KEY_UP, KEY_DOWN, KEY_LEFT, KEY_RIGHT, KEY_F11, KEY_TAB]
var values := DEFAULTS.duplicate(true)
var devices := Devices.blank(DEFAULTS, BANKS + ROUND)
var source := ""
var auto_scratch := false
var scratch_axis := -1
var persist := true
const WIDTHS := Mania.WIDTHS
const BMS_WIDTHS := [5, 6, 8, 10, 12, 14, 16]

static func physical(event: InputEventKey) -> int:
	return event.physical_keycode if event.physical_keycode else event.keycode

static func input_code(event: InputEvent) -> int:
	if event is InputEventMouseButton:
		return (Slots.POINTER + event.button_index) | event.get_modifiers_mask()
	if not event is InputEventKey:
		return KEY_NONE
	return physical(event) | event.get_modifiers_mask()

static func settings_shortcut(event: InputEventKey) -> bool:
	return event.is_command_or_control_pressed() and not event.alt_pressed and not event.shift_pressed \
		and (event.keycode == KEY_O or (event.keycode == KEY_NONE and physical(event) == KEY_O))

static func caption(code: int) -> String:
	if code & MODIFIERS:
		return ("Ctrl+" if code & KEY_MASK_CTRL else "") + ("Alt+" if code & KEY_MASK_ALT else "") \
			+ ("Shift+" if code & KEY_MASK_SHIFT else "") + caption(code & ~MODIFIERS)
	if code == KEY_ESCAPE:
		return "ESC"
	if Slots.is_mouse(code):
		return Slots.MOUSE_NAMES[code - Slots.POINTER]
	if code >= 33 and code <= 126:
		return String.chr(code)
	return OS.get_keycode_string(code).to_upper().replace("KP ", "KP")

static func caption_list(codes: Array) -> String:
	var names := PackedStringArray()
	for code: int in codes:
		if code:
			names.append(caption(code))
	return " / ".join(names)

func label(id: String) -> String:
	var code: int = values[id][0]
	if id in IMPORTED_SELECT and (source or id in SELECT_EXTRA):
		return caption(code)
	return ("Alt+" if id in SELECT and code >= 33 and code <= 126 else "") + caption(code)

static func menu_shortcut(event: InputEventKey) -> String:
	if event.is_command_or_control_pressed() and not event.alt_pressed and not event.shift_pressed:
		match physical(event):
			KEY_B: return "download"
			KEY_P: return "profile"
			KEY_F4: return "mute"
	return ""

func home_action(event: InputEvent) -> String:
	var bound := action(event, HOME_BINDINGS)
	if bound == "music_play":
		return "playback"
	if bound or not event is InputEventKey or event.get_modifiers_mask() != 0:
		return bound
	var code := physical(event)
	return HOME_MUSIC.get(code, MEDIA.get(code, ""))

func selection_action(event: InputEvent) -> String:
	var bound := action(event, SELECT_BINDINGS)
	if not event is InputEventKey:
		return bound
	var code := physical(event)
	var direct := bound in IMPORTED_SELECT and (not source.is_empty() or bound in SELECT_EXTRA)
	if bound and (code < 33 or code > 126 or event.get_modifiers_mask() != 0 or direct):
		return bound
	if event.shift_pressed and (input_code(event) & ~KEY_MASK_SHIFT) in values.random:
		return "undo_random"
	if event.is_command_or_control_pressed():
		return menu_shortcut(event)
	if code >= 33 and code <= 126:
		if not event.alt_pressed:
			return ""
		for id: String in SELECT:
			if code in values[id]:
				return id
	if bound or event.get_modifiers_mask() != 0:
		return bound
	return MEDIA.get(code, "")

func action(event: InputEvent, context: Array) -> String:
	var key := input_code(event)
	for id: String in context:
		if key != 0 and key in values[id]:
			return id
	return ""

static func mania_layout(source: String) -> bool:
	return source in ["osu!mania", "Etterna"]

func lanes(count: int, mania := false) -> PackedInt32Array:
	return PackedInt32Array(lane_row(count, values, mania))

func center_alt(count: int) -> int:
	return values.center_alt[0] if count == 7 else KEY_NONE

func additional(count: int, mania := false) -> PackedInt32Array:
	var banks := {}
	var id := "%dK" % count
	for bank: String in ([id] if mania or count not in BMS_WIDTHS else STANDARD):
		banks[bank] = []
		for index in values[bank].size():
			banks[bank].append(values.get(Slots.extra_id(bank, index), []))
	var layout := lane_row(count, banks, mania)
	var pairs := PackedInt32Array()
	for i in layout.size():
		for code: int in layout[i]:
			pairs.append(i)
			pairs.append(code)
	return pairs

func bound_keys(count: int, mania := false) -> PackedInt32Array:
	var keys := lanes(count, mania)
	if center_alt(count):
		keys.append(center_alt(count))
	var pairs := additional(count, mania)
	for i in range(1, pairs.size(), 2):
		keys.append(pairs[i])
	return keys

func lane_caption(count: int, index: int, code: int, mania := false) -> String:
	var alt := center_alt(count)
	var names := [code]
	if alt and index == 3:
		names.append(alt)
	var pairs := additional(count, mania)
	for i in range(0, pairs.size(), 2):
		if pairs[i] == index:
			names.append(pairs[i + 1])
	return caption_list(names).replace(" / ", "/")

static func lane_row(count: int, rows: Dictionary, mania := false) -> Array:
	if mania:
		return rows["%dK" % count]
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

func device_row(kind: String, count: int, actions: Array, mania := false) -> PackedStringArray:
	var row := PackedStringArray(lane_row(count, devices[kind], mania)) if count else PackedStringArray()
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
			taken += Slots.all_keys(draft, "4K") + Slots.all_keys(draft, "7K")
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
	var expanded := draft.duplicate()
	for id: String in DEFAULTS:
		var row: Array = draft[id]
		if row.is_empty() or row.size() > Slots.MAX_KEYS or ((id in BANKS or id == "center_alt") and row.size() != DEFAULTS[id].size()):
			return id
		if id in BANKS:
			row = Slots.all_keys(draft, id)
			expanded[id] = row
		for code: Variant in row:
			if row.size() == 1 and DEFAULTS[id][0] == KEY_NONE and code is int and code == KEY_NONE:
				continue
			if not code is int:
				return id
			var base: int = code & ~MODIFIERS
			if base <= 0 or base >= KEY_UNKNOWN or base in [
					KEY_SHIFT, KEY_CTRL, KEY_ALT, KEY_META, KEY_CAPSLOCK, KEY_NUMLOCK, KEY_SCROLLLOCK]:
				return id
			if (id in BANKS or id == "center_alt") and base != code:
				return id
			if base == KEY_ESCAPE and (id != "pause" or code != base):
				return id
			if (not Slots.is_mouse(base) and OS.get_keycode_string(base).is_empty()) or row.count(code) > 1:
				return id
			if (id in HOME or id in SELECT) and code in MENUS:
				return id
			if id in HOME and code in [KEY_F, KEY_J]:
				return id
			if id in SELECT and code in [KEY_PAGEUP, KEY_PAGEDOWN, KEY_SLASH]:
				return id
			if id in ROUND and code in [KEY_ENTER, KEY_KP_ENTER, KEY_SPACE, KEY_TAB]:
				return id
	var contexts := [HOME_BINDINGS, SELECT_BINDINGS.duplicate(), ROUND + ROUND_EXTRA + ["7K", "center_alt"],
		ROUND.filter(func(key): return key != "pause") + ROUND_EXTRA + REPLAY,
		ROUND + ROUND_EXTRA + ["skip", "nav_back"]]
	# O opens settings at home and Alt+O opens sources in selection.
	for id in ["options", "download"]:
		var code: int = draft[id][0]
		if code >= 33 and code <= 126:
			contexts[1].erase(id)
	for layout: Array in LAYOUTS:
		contexts.append(ROUND + ROUND_EXTRA + layout)
	for id: String in Mania.EXTRA:
		contexts.append(ROUND + ROUND_EXTRA + [id])
	return duplicate_binding(expanded, contexts)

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
	for bank: String in Mania.EXTRA:
		if duplicate_binding(rows, [ROUND + [bank]]):
			return bank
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
	if prefs.has_section("additional"):
		for id in prefs.get_section_keys("additional"):
			var extra: Variant = prefs.get_value("additional", id)
			if Slots.is_extra(id, DEFAULTS, BANKS) and extra is Array and extra.size() <= Slots.MAX_KEYS:
				draft[id] = extra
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
	for id in ["judgement", "offset", "startpos"]:
		if prefs.has_section_key("bindings", id):
			continue
		var context := SELECT_BINDINGS.duplicate()
		if id != "startpos" and not prefs.has_section_key("bindings", "startpos"):
			context.erase("startpos")
		if id == "offset":
			context += ROUND + BANKS
		elif id == "judgement" and not prefs.has_section_key("bindings", "offset"):
			# Preserve the earlier judgement fallback before allocating the new shortcut.
			context.erase("offset")
		for code in range(DEFAULTS[id][0], KEY_F24 + 1) + range(KEY_A, KEY_Z + 1):
			if code not in MENUS and not context.any(func(other): return other != id and code in draft[other]):
				draft[id] = [code]
				break
	Mania.fill_missing(draft, prefs, ROUND + ROUND_EXTRA)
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
	for id: String in draft:
		if id not in DEFAULTS and Slots.is_extra(id, DEFAULTS, BANKS):
			prefs.set_value("additional", id, draft[id])
	prefs.set_value("bindings", "version", 4)
	prefs.set_value("osu", "source", path)
	prefs.set_value("bms", "auto", automatic)
	prefs.set_value("bms", "axis", axis)
	if persist:
		if prefs.save(file + ".tmp") != OK or DirAccess.rename_absolute(file + ".tmp", file) != OK:
			return false
	values = draft.duplicate(true)
	devices = external.duplicate(true)
	auto_scratch = automatic
	scratch_axis = axis
	source = path
	return true
