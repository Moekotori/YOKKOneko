extends AnimatedSprite2D
## Idle blinks only change the eyes. A forehead tap plays the original flipbook.
var _pop: Tween
var _active := false
@onready var paws := $Paws

func _ready() -> void:
	frame_changed.connect(_sync_pose)
	animation_finished.connect(_idle)
	$Expression.timeout.connect(_idle)
	$BlinkDelay.timeout.connect(play.bind(&"blink"))
	_sync_pose()

func _sync_pose() -> void:
	var raised := int(animation == &"happy" or (animation == &"default" and frame in [4, 6, 8]))
	$Ears.frame = raised
	$Tail.frame = raised

func reset(active: bool) -> void:
	_active = active
	$Expression.stop()
	$Tail.reset()
	paws.cancel()
	if _pop:
		_pop.kill()
	$Clip.scale = Vector2.ONE
	_idle()

func _idle() -> void:
	stop()
	animation = &"default"
	_sync_pose()
	if _active:
		$BlinkDelay.start(randf_range(4.5, 7.5))
	else:
		$BlinkDelay.stop()

func tap_forehead() -> void:
	$Expression.stop()
	if _active:
		$BlinkDelay.stop()
		stop()
		play(&"default")
		_sync_pose()
	else:
		_idle()

func respond(message: String) -> void:
	match message:
		"mascot.pet", "mascot.yum", "mascot.highfive", "mascot.hold", "mascot.win":
			_pose(&"happy")
		"mascot.orbit", "mascot.yarn", "mascot.yarn_win", "mascot.clip", "mascot.encore", "mascot.paw":
			_pose(&"stars")
		"mascot.tail", "mascot.cheek", "mascot.miss":
			_pose(&"tease")
	if message == "mascot.tail" and _active:
		$Tail.flick()
	if message == "mascot.yarn_win":
		$Stamp.frame = 1
	if message == "mascot.clip":
		$Clip.frame = ($Clip.frame + 1) % $Clip.hframes
		if _active:
			if _pop:
				_pop.kill()
			_pop = create_tween().set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
			_pop.tween_property($Clip, "scale", Vector2.ONE, 0.28).from(Vector2.ONE * 0.56)

func _pose(expression: StringName) -> void:
	$BlinkDelay.stop()
	pause()
	animation = expression
	_sync_pose()
	$Expression.start()

func tease(displacement: float) -> void:
	if _active:
		$Tail.pull(displacement)
