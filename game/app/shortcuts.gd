extends RefCounted
## One physical key per action. Shift modifies speed/random, Esc remains an escape route.
const FILE := "user://shortcuts.cfg"
const DEFAULTS := {
	"4K": [KEY_D, KEY_F, KEY_J, KEY_K],
	"7K": [KEY_S, KEY_D, KEY_F, KEY_SPACE, KEY_J, KEY_K, KEY_L],
	"pause": [KEY_ESCAPE], "retry": [KEY_R], "slower": [KEY_F3], "faster": [KEY_F4],
	"mods": [KEY_F1], "random": [KEY_F2], "like": [KEY_F], "art": [KEY_V], "sources": [KEY_O],
	"judgement": [KEY_F6],
	"playback": [KEY_P], "mute": [KEY_M],
	"select": [KEY_S], "editor": [KEY_E], "online": [KEY_L], "library": [KEY_B], "options": [KEY_O],
}
const HOME := ["select", "editor", "online", "library", "options", "playback", "mute"]
const SELECT := ["mods", "random", "like", "art", "sources", "playback", "mute", "slower", "faster", "judgement"]
const ROUND := ["pause", "retry", "slower", "faster"]
const MENUS := [KEY_SPACE, KEY_ENTER, KEY_KP_ENTER, KEY_UP, KEY_DOWN, KEY_LEFT, KEY_RIGHT, KEY_F11, KEY_TAB]
var values := DEFAULTS.duplicate(true)
var source := ""

static func physical(event: InputEventKey) -> int:
	return event.physical_keycode if event.physical_keycode else event.keycode

static func caption(code: int) -> String:
	if code == KEY_ESCAPE:
		return "ESC"
	if code >= 33 and code <= 126:
		return String.chr(code)
	return OS.get_keycode_string(code).to_upper().replace("KP ", "KP")

func label(id: String) -> String:
	return caption(values[id][0])

func action(event: InputEventKey, context: Array) -> String:
	var key := physical(event)
	for id: String in context:
		if key == values[id][0]:
			return id
	return ""

func lanes(count: int) -> PackedInt32Array:
	return PackedInt32Array(values["%dK" % count])

static func conflict(draft: Dictionary) -> String:
	for id: String in DEFAULTS:
		var row: Array = draft[id]
		if row.size() != DEFAULTS[id].size():
			return id
		for code: Variant in row:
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
	for context: Array in [HOME, SELECT, ROUND + ["4K"], ROUND + ["7K"]]:
		var seen := {}
		for id: String in context:
			for code: int in draft[id]:
				if seen.has(code):
					return id
				seen[code] = true
	return ""

func restore(path := FILE) -> void:
	var prefs := ConfigFile.new()
	if prefs.load(path) != OK:
		return
	var draft := DEFAULTS.duplicate(true)
	for id: String in DEFAULTS:
		var row: Variant = prefs.get_value("bindings", id, draft[id])
		if row is Array:
			draft[id] = row
	# Keep older bindings intact if F6 was already assigned to a selection action.
	if not prefs.has_section_key("bindings", "judgement"):
		for code in range(KEY_F6, KEY_F24 + 1):
			draft.judgement = [code]
			if conflict(draft).is_empty():
				break
	if conflict(draft).is_empty():
		values = draft
	var last: Variant = prefs.get_value("osu", "source", "")
	if last is String:
		source = last

func apply(draft: Dictionary, path: String, file := FILE) -> bool:
	if not conflict(draft).is_empty():
		return false
	var prefs := ConfigFile.new()
	for id: String in DEFAULTS:
		prefs.set_value("bindings", id, draft[id])
	prefs.set_value("osu", "source", path)
	if prefs.save(file) != OK:
		return false
	values = draft.duplicate(true)
	source = path
	return true
