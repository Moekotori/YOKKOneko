extends RefCounted
## Use the actual button focus, so mouse, keyboard and accessibility share one selection.

static func handle(event: InputEventKey, buttons: Array, fallback: BaseButton = null,
		horizontal := false) -> bool:
	if not event.pressed or event.get_modifiers_mask() != 0:
		return false
	var focus: Control = buttons[0].get_viewport().gui_get_focus_owner()
	var index := buttons.find(focus)
	if focus and index < 0 and focus != fallback:
		return false
	var key := event.keycode
	if key in [KEY_ENTER, KEY_KP_ENTER, KEY_SPACE]:
		var target: BaseButton = buttons[index] if index >= 0 else fallback
		if not target:
			return false
		if not event.echo and not target.disabled:
			target.pressed.emit()
		return true
	var previous := KEY_LEFT if horizontal else KEY_UP
	var next := KEY_RIGHT if horizontal else KEY_DOWN
	if key != previous and key != next:
		return false
	if index < 0 and horizontal:
		index = buttons.find(fallback)
	if index < 0:
		index = 0 if key == next else buttons.size() - 1
	else:
		index = wrapi(index + (1 if key == next else -1), 0, buttons.size())
	buttons[index].grab_focus(true)
	return true
