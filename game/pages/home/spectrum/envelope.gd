extends RefCounted
## Apply the original 60 Hz attack, release and peak fall to measured levels only.
var _last_us := 0
var _levels := PackedFloat32Array()
var _peaks := PackedFloat32Array()
var _rows := PackedByteArray()

func reset() -> void:
	_last_us = 0

func update(data: PackedByteArray, now_us: int) -> PackedByteArray:
	var bands := data.size()
	if _levels.size() != bands:
		_levels.resize(bands)
		_peaks.resize(bands)
		_rows.resize(bands * 2)
		reset()
	var frames := (now_us - _last_us) * 0.00006
	var attack := 1.0 - pow(0.28, frames)
	var release := 1.0 - pow(0.85, frames)
	var fall := 0.022 * 255.0 * frames
	for i in bands:
		var target := float(data[i])
		if _last_us == 0:
			_levels[i] = target
			_peaks[i] = target
		else:
			_levels[i] = lerpf(_levels[i], target, attack if target > _levels[i] else release)
			_peaks[i] = maxf(_levels[i], _peaks[i] - fall)
		_rows[i] = roundi(_levels[i])
		_rows[bands + i] = roundi(_peaks[i])
	_last_us = now_us
	return _rows
