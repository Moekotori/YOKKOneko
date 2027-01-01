extends RefCounted
## Only the live rail handles input. Keep at most one fading drawing of the old chart.

const Rail := preload("res://pages/song_select/chart_rail.gd")
var _live: Rail
var _old: Rail
var _stamp: Control
var _guide: Control
var _incoming: Tween
var _outgoing: Tween
var _clock: Tween
var _waiting := false

func _init(live: Rail, old: Rail, stamp: Control, guide: Control) -> void:
	_live = live
	_old = old
	_stamp = stamp
	_guide = guide

func begin() -> void:
	# During rapid navigation let the previous fade finish instead of flashing it again.
	if _incoming:
		_incoming.kill()
	if _live.visible and (not _live.data.is_empty() or not _live.peaks.is_empty()) \
			and (not _old.visible or _live.self_modulate.a >= _old.modulate.a):
		_old.configure(_live.data, _live.duration)
		_old.peaks = _live.peaks
		_old.set_playback(_live.progress)
		_old.modulate.a = _live.self_modulate.a
		_old.playhead.modulate.a = 1.0
		_old.show()
		_fade_old(0.38)
	_waiting = true
	_live.self_modulate.a = 0.0
	# Keep a seek target even when a string of skipped songs produces no density data.
	_incoming = _live.create_tween()
	_incoming.tween_property(_guide, "modulate:a", 1.0, 0.18)
	_fade_stamp(0.0, 0.065)

func _fade_old(seconds: float) -> void:
	if _outgoing:
		_outgoing.kill()
	_outgoing = _old.create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_outgoing.tween_property(_old.playhead, "modulate:a", 0.0, 0.07)
	_outgoing.parallel().tween_property(_old, "modulate:a", 0.0, seconds)
	_outgoing.tween_callback(_clear_old)

func show_wave() -> void:
	if not _waiting:
		return
	_waiting = false
	_incoming.kill()
	_incoming = _live.create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_incoming.tween_property(_live, "self_modulate:a", 1.0, 0.15)
	_incoming.parallel().tween_property(_guide, "modulate:a", 0.0, 0.12)
	if _old.visible:
		_fade_old(0.12)

func show_time() -> void:
	if (_clock and _clock.is_running()) or _stamp.modulate.a < 1.0:
		_fade_stamp(1.0, 0.12)

func _fade_stamp(alpha: float, seconds: float) -> void:
	if _clock:
		_clock.kill()
	_clock = _stamp.create_tween()
	_clock.tween_property(_stamp, "modulate:a", alpha, seconds)

func _clear_old() -> void:
	_old.hide()
	_old.configure({}, 0.0)
	_old.peaks = PackedByteArray()

func reset() -> void:
	_waiting = false
	if _incoming:
		_incoming.kill()
	if _outgoing:
		_outgoing.kill()
	if _clock:
		_clock.kill()
	_clear_old()
	_live.self_modulate.a = 1.0
	_guide.modulate.a = 0.0
	_stamp.modulate.a = 1.0
