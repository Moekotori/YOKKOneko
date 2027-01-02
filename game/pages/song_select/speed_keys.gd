extends RefCounted
## Local to the open speed panel, including the copy borrowed by preplay.
const Profile := preload("res://app/shortcuts.gd")

static func resolve(event: InputEventKey, profile: Profile) -> String:
	if event.keycode in [KEY_ESCAPE, KEY_ENTER, KEY_KP_ENTER] or Profile.settings_shortcut(event):
		return ""
	var bound := profile.selection_action(event)
	if bound in ["rate_down", "rate_up"]:
		return bound
	if bound in ["options", "nav_back", "mods", "judgement", "offset"]:
		return ""
	var scroll := profile.action(event, ["slower", "faster"])
	if scroll:
		return scroll
	var mask := event.get_modifiers_mask()
	if mask == KEY_MASK_SHIFT:
		match event.keycode:
			KEY_F3: return "slower"
			KEY_F4, KEY_EQUAL, KEY_PLUS: return "faster"
			KEY_DOWN: return "od_down"
			KEY_UP: return "od_up"
	elif mask == 0:
		match event.keycode:
			KEY_MINUS, KEY_KP_SUBTRACT: return "slower"
			KEY_EQUAL, KEY_PLUS, KEY_KP_ADD: return "faster"
			KEY_DOWN: return "rate_down"
			KEY_UP: return "rate_up"
	elif event.is_command_or_control_pressed() and not event.alt_pressed and not event.shift_pressed:
		match event.keycode:
			KEY_DOWN: return "rate_down"
			KEY_UP: return "rate_up"
			KEY_LEFT: return "bpm_down"
			KEY_RIGHT: return "bpm_up"
	return ""
