extends "res://components/row_scroll.gd"
## One continuous row coordinate drives every card, including recycled ones.

const GAP := 11.0
const CARD_HEIGHT := 112.0
const MAX_SPAN := 4 # Three neighbours and one buffer on each side.
const GLIDE_RESPONSE := 36.0 # 95% of a wheel step in 132 ms.
const FLICK_RESPONSE := 16.0
const FLICK_SECONDS := 0.135
const MAX_FLICK_ROWS := 4.0

var span := MAX_SPAN
var _center := 0.0
var _split := 0
var _half_extra := 0.0
var _start: Dictionary[int, Vector3] = {}
var _before := 0.0
var _after := 0.0
var _elapsed := 0.0
var _blend := 0.0
var _coasting := false
var _last_row := 0

func fit(height: float, count: int, level_height: float) -> void:
	_last_row = maxi(0, count - 1)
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
	super.reset()
	_coasting = false
	_end_handoff()

func wheel(step: float, count: int) -> void:
	if _coasting:
		stop()
	super.wheel(step, count)

func drag(pixels: float, count: int) -> void:
	_coasting = false
	super.drag(pixels, count)

func stop() -> void:
	super.stop()
	_coasting = false

func coasting() -> bool:
	return _coasting

func fling(pixels_per_second: float) -> void:
	var speed := pixels_per_second / pitch
	var distance := clampf(speed * FLICK_SECONDS, -MAX_FLICK_ROWS, MAX_FLICK_ROWS)
	target = clampf(roundf(cursor + distance), 0.0, _last_row)
	# Match the release speed without carrying momentum through the end stop.
	_velocity = signf(speed) * minf(absf(speed), absf(target - cursor) * FLICK_RESPONSE)
	_coasting = cursor != target

func begin(current: int, cards: Array[BaseButton], expanded: bool) -> void:
	cursor = current
	target = current
	_split = current
	if not expanded:
		_half_extra = 0.0
	# Selection may still be moving. Carry the actual card edges into the new
	# spacing, independently of the wheel distance and pointer displacement.
	_elapsed = 0.0
	var first := current
	var last := current
	for card in cards:
		if card.visible:
			_start[card.row] = Vector3(card.position.y - top(card.row),
					card.size.y - height(card.row), card.modulate.a - 1.0)
			first = mini(first, card.row)
			last = maxi(last, card.row)
	# Keep incoming buffers outside the old edges, including a folding header.
	var upper: Vector3 = _start.get(first, Vector3.ZERO)
	var lower: Vector3 = _start.get(last, Vector3.ZERO)
	_before = upper.x
	_after = lower.x + lower.y
	_blend = 1.0

func _end_handoff() -> void:
	_start.clear()
	_blend = 0.0

func top(row: int) -> float:
	var offset := -_half_extra if row <= _split else _half_extra
	if _blend > 0.0:
		var shift := _before if row < _split else _after
		if _start.has(row):
			shift = _start[row].x
		offset += shift * _blend
	return _center + (row - cursor) * pitch + offset

func height(row: int) -> float:
	var h := CARD_HEIGHT if row == _split and _half_extra > 0.0 else pitch - GAP
	if _blend > 0.0 and _start.has(row):
		h += _start[row].y * _blend
	return h

func opacity(row: int) -> float:
	if _blend == 0.0:
		return 1.0
	return 1.0 + (_start[row].z if _start.has(row) else -1.0) * _blend

func reanchor(selected: int, row: int, previous_top: float, count: int) -> void:
	# Keep the visible song at its screen position, including any change in the
	# expanded difficulty area. Shift the destination by the same amount.
	_end_handoff()
	_split = selected
	var shift := (top(row) - previous_top) / pitch
	cursor = clampf(cursor + shift, 0.0, count - 1)
	target = clampf(target + shift, 0.0, count - 1)

func snap() -> void:
	super.snap()
	_coasting = false
	_end_handoff()

func moving() -> bool:
	return super.moving() or _blend > 0.0

func advance(delta: float) -> void:
	_advance_spring(delta, FLICK_RESPONSE if _coasting else GLIDE_RESPONSE)
	if cursor == target:
		_coasting = false
	if _blend > 0.0:
		# Use the wheel's response for spacing too. A separate easing curve
		# can pull a card backwards as the first wheel step slows down.
		_elapsed += delta * GLIDE_RESPONSE
		_blend = (1.0 + _elapsed) * exp(-_elapsed)
		if _blend < 0.001:
			_end_handoff()
