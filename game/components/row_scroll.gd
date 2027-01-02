extends RefCounted
## Continuous position in rows. The owner supplies the number of reachable stops.

const RESPONSE := 43.0

var pitch := 0.0
var cursor := 0.0
var target := -1.0
var _velocity := 0.0

func reset() -> void:
	target = -1.0
	_velocity = 0.0

func wheel(step: float, count: int) -> void:
	# Drop queued travel when it would carry the list against the new input.
	var next := target + step
	if (target - cursor) * step < 0.0:
		_velocity = 0.0
		if (next - cursor) * step < 0.0:
			next = ceilf(cursor) if step > 0 else floorf(cursor)
			if absf(step) < 1.0:
				next = cursor + step
	target = clampf(next, 0.0, count - 1)

func drag(pixels: float, count: int) -> void:
	cursor = clampf(cursor - pixels / pitch, 0.0, count - 1)
	target = cursor
	_velocity = 0.0

func seek(row: float) -> void:
	target = row
	snap()

func move_to(row: int) -> void:
	if (row - cursor) * _velocity <= 0.0:
		_velocity = 0.0
	target = row

func stop() -> void:
	target = cursor
	_velocity = 0.0

func release(flick: int) -> void:
	var nearest := roundf(cursor)
	if (cursor - nearest) * flick * pitch > 18.0:
		nearest += flick
	target = nearest

func snap() -> void:
	cursor = target
	_velocity = 0.0

func moving() -> bool:
	return cursor != target

func advance(delta: float) -> void:
	_advance_spring(delta, RESPONSE)

func _advance_spring(delta: float, response: float) -> void:
	# Exact critically damped step, independent of display refresh rate.
	var error := cursor - target
	var drift := (_velocity + response * error) * delta
	var decay := exp(-response * delta)
	_velocity = (_velocity - response * drift) * decay
	var offset := (error + drift) * decay
	if absf(offset) < 0.001 or offset * error <= 0.0:
		cursor = target
		_velocity = 0.0
	else:
		cursor = target + offset
