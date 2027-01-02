extends TextureRect
## Use the existing Dusk sample for the light behind the mascot and the transport.
signal accent_changed(accent: Color)

const Motion := preload("res://components/motion/preference.gd")
const IDLE := Color("899aff")
var _shift: Tween
var _target := IDLE
var _motion: Motion.Setting

func bind(on_accent: Callable) -> void:
	accent_changed.connect(on_accent)
	_motion = Motion.of(self)
	_motion.stopped.connect(_settle)
	hidden.connect(_settle)
	_paint(IDLE)

func illuminate(tone: Color) -> void:
	var tint := Color.from_hsv(tone.h, 0.64, 1.0)
	_target = IDLE.lerp(tint, 0.84 * smoothstep(0.06, 0.42, tone.s))
	if not _motion.enabled or not is_visible_in_tree():
		_settle()
		return
	if _shift:
		_shift.kill()
	_shift = create_tween().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	_shift.tween_method(_paint, self_modulate, _target, 0.36)

func _settle() -> void:
	if _shift:
		_shift.kill()
		_shift = null
	_paint(_target)

func _paint(accent: Color) -> void:
	self_modulate = accent
	accent_changed.emit(accent)
