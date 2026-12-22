extends AnimatedSprite2D
## Pose components are tilt (radians), lift (art pixels) and vertical stretch.
## Gestures and choreographed movements share one continuous pose and velocity.
const REST := Vector2(250, 465)
const NEUTRAL := Vector3(0, 0, 1)
const RESPONSE := 54.0
var _pose := NEUTRAL
var _velocity := Vector3.ZERO
var _target := NEUTRAL
var _track: Tween
var _breath: Tween

func _ready() -> void:
	set_process(false)

func reset(active: bool) -> void:
	_interrupt()
	set_process(false)
	_pose = NEUTRAL
	_target = NEUTRAL
	_velocity = Vector3.ZERO
	_apply()
	if active:
		play()
		_idle()
	else:
		pause()

func _idle() -> void:
	# Only the native tween runs at rest. The box stays anchored to the desk.
	_breath = create_tween().set_loops().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	_breath.tween_property(self, "scale", _stretch(1.008), 1.55)
	_breath.tween_property(self, "scale", Vector2.ONE, 1.85)

func _interrupt() -> void:
	if _track:
		_track.kill()
		_track = null
	if _breath:
		_breath.kill()
		_breath = null
		_pose.z = scale.y

func follow(tilt: float, lift: float, stretch: float) -> void:
	_interrupt()
	_target = Vector3(tilt, lift, stretch)
	set_process(true)

func nod(side: int) -> void:
	follow(side * 0.062, 8, 0.989)
	_track = create_tween()
	_track.tween_interval(0.075)
	_to(0, 0, 1, 0.18)

func react(tilt: float, lift: float, stretch: float, dance: bool, high: bool) -> void:
	_interrupt()
	set_process(true)
	_target = _pose
	_track = create_tween()
	if dance:
		_to(tilt, 0, 1, 0.10)
		_to(-tilt * 0.65, 5, 1, 0.20)
		_to(tilt * 0.35, 0, 1, 0.18)
	elif lift >= 28:
		# Ballistic arc first. Compress on contact, then let the box spring back.
		_to(tilt, lift, stretch, 0.225 if high else 0.125, Tween.TRANS_QUAD, Tween.EASE_OUT)
		_to(0, 0, 1, 0.235 if high else 0.15, Tween.TRANS_QUAD, Tween.EASE_IN)
		_to(0, 0, 0.915 if high else 0.957, 0.055)
		if high:
			_to(0, 15, 1.02, 0.105, Tween.TRANS_QUAD, Tween.EASE_OUT)
			_to(0, 0, 0.986, 0.12, Tween.TRANS_QUAD, Tween.EASE_IN)
	else:
		_target = Vector3(tilt, lift, stretch)
		_track.tween_interval(0.095)
	_to(0, 0, 1, 0.21)

func _to(tilt: float, lift: float, stretch: float, duration: float,
		transition := Tween.TRANS_SINE, ease := Tween.EASE_IN_OUT) -> void:
	_track.tween_property(self, "_target", Vector3(tilt, lift, stretch), duration).set_trans(transition).set_ease(ease)

func _process(delta: float) -> void:
	# Closed form of a critically damped spring. Preserve momentum on a new target.
	var error := _pose - _target
	# A tap can interrupt a jump at its peak. Ease back instead of diving to the desk.
	var rate := lerpf(RESPONSE, 24.0, smoothstep(45, 120, absf(error.y)))
	var slope := _velocity + rate * error
	var decay := exp(-rate * delta)
	_pose = _target + (error + slope * delta) * decay
	_velocity = (_velocity - rate * slope * delta) * decay
	if not (_track and _track.is_running()) and _pose.is_equal_approx(_target) and _velocity.length_squared() < 0.0001:
		_pose = _target
		_velocity = Vector3.ZERO
		set_process(false)
		if _target == NEUTRAL:
			_idle()
	_apply()

func _apply() -> void:
	rotation = _pose.x
	position.y = REST.y - _pose.y
	scale = _stretch(_pose.z)

func _stretch(height: float) -> Vector2:
	return Vector2(1.0 - 0.6 * (height - 1.0), height)
