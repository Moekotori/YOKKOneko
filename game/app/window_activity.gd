extends RefCounted
## Focus and OS suspension are independent. Regaining focus cannot undo a suspension.
var focused := true
var suspended := false
var accepts_input: bool:
	get: return focused and not suspended

func update(what: int) -> bool:
	var was_focused := focused
	var was_suspended := suspended
	match what:
		Node.NOTIFICATION_APPLICATION_FOCUS_OUT: focused = false
		Node.NOTIFICATION_APPLICATION_FOCUS_IN: focused = true
		Node.NOTIFICATION_APPLICATION_PAUSED: suspended = true
		Node.NOTIFICATION_APPLICATION_RESUMED: suspended = false
		_: return false
	return focused != was_focused or suspended != was_suspended

func should_pause(on_focus_loss: bool) -> bool:
	return suspended or (not focused and on_focus_loss)
