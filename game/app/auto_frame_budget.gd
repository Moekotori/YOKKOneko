extends RefCounted
## Desktop auto mode. Keep the extra draw opportunities only if the renderer
## can sustain them. Sample on the existing display timer, never on input.

var _hz: int
var _limit: int
var _start_us: int
var _frames: int

static func base(hz: int) -> int:
	return hz * maxi(2, ceili(240.0 / hz))

static func target(hz: int) -> int:
	# Pick the nearest whole multiple to 480 FPS without reducing high-Hz limits.
	return maxi(base(hz), hz * roundi(480.0 / hz))

func _init(hz: int, limit: int, now_us: int, frames: int) -> void:
	_hz = hz
	_limit = limit
	_start_us = now_us
	_frames = frames

func observe(now_us: int, frames: int) -> int:
	var elapsed := now_us - _start_us
	if elapsed < 500000 or _limit <= base(_hz):
		return _limit
	var fps := (frames - _frames) * 1000000.0 / elapsed
	_frames = frames
	_start_us = now_us
	if fps < _limit * 0.90:
		# Drop to a sustainable multiple for this run. Do not oscillate on
		# heavy storyboards or raise a lower command-line cap.
		_limit = maxi(base(_hz), _hz * floori(fps / _hz))
	return _limit
