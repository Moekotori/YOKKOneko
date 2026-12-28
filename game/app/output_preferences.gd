extends RefCounted
## Switching endpoints keeps the buffer and explicit rate. ASIO cannot follow the Windows mix format.

static func resolve(current: Dictionary, changes: Dictionary = {}) -> Dictionary:
	var output := current.merged(changes, true)
	if output.mode != 0:
		output.play_exclusive = false
	if output.mode == 2 and output.hz == 0:
		output.hz = 48000
	return output
