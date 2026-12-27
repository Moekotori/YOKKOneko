extends RefCounted
## One continuous row coordinate drives every card, including recycled ones.

const GAP := 11.0
const CARD_HEIGHT := 112.0
const RESPONSE := 43.0
const MAX_SPAN := 4 # Three neighbours and one buffer on each side.

var pitch := 0.0
var span := MAX_SPAN
var cursor := 0.0
var target := -1.0
var _center := 0.0
var _velocity := 0.0
var _split := 0
var _half_extra := 0.0
var _above := 0.0
var _below := 0.0
var _fold_time := 0.0
var _fold := 0.0

func fit(height: float, count: int, level_height: float) -> void:
	span = MAX_SPAN if count >= 7 else 3
	pitch = minf(CARD_HEIGHT + GAP, floorf((height + GAP) / (2 * span - 1)))
	_center = roundf((height - pitch + GAP) * 0.5)
	# The selected header keeps its full height even when neighbouring cards shrink.
	_half_extra = (CARD_HEIGHT + GAP + level_height - pitch) * 0.5 if level_height > 0 else 0.0

func window_row() -> int:
	# While the centre crosses the expanded song, keep its header in the card pool.
	var half_rows := _half_extra / pitch
	return roundi(clampf(_split, cursor - half_rows, cursor + half_rows))

func reset() -> void:
	target = -1.0
	_velocity = 0.0
	_fold = 0.0

func begin(current: int, active: Control, following: Control, expanded: bool) -> void:
	cursor = current
	target = current
	_split = current
	_fold_time = 0.0
	_above = active.position.y - _center if active else 0.0
	if expanded:
		# Short lists start off-centre. Ease both sides together without closing the gap.
		_above += _half_extra
		_below = _above
	else:
		_below = maxf(_above, following.position.y - _center - pitch) if following else _above
	_fold = 0.0 if is_zero_approx(_above) and is_zero_approx(_below) else 1.0

func top(row: int) -> float:
	var offset := -_half_extra + _above * _fold if row <= _split else _half_extra + _below * _fold
	return _center + (row - cursor) * pitch + offset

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

func seek(row: int) -> void:
	target = row
	snap()

func release(flick: int) -> void:
	var nearest := roundf(cursor)
	if (cursor - nearest) * flick * pitch > 18.0:
		nearest += flick
	target = nearest

func snap() -> void:
	cursor = target
	_velocity = 0.0
	_fold = 0.0

func moving() -> bool:
	return cursor != target or _fold > 0.0

func advance(delta: float) -> void:
	# Exact critically damped step, independent of display refresh rate.
	var error := cursor - target
	var drift := (_velocity + RESPONSE * error) * delta
	var decay := exp(-RESPONSE * delta)
	_velocity = (_velocity - RESPONSE * drift) * decay
	var offset := (error + drift) * decay
	if absf(offset) < 0.001 or offset * error <= 0.0:
		cursor = target
		_velocity = 0.0
	else:
		cursor = target + offset
	if _fold > 0.0:
		_fold_time += delta * RESPONSE
		_fold = (1.0 + _fold_time) * exp(-_fold_time) if _fold_time < 10.0 else 0.0
