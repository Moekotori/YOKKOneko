extends Panel
## Keep the drawer attached to the left edge at every screen width.
signal shade_changed(amount: float)
signal dismissed
signal close_requested
@onready var animation: AnimationPlayer = $Entrance
@onready var _grip: Panel = $Grip
@onready var _motion: CheckButton = %Motion
var _settling: Tween
var _grip_origin := 1.0
const EDGE_CLEARANCE := 48.0

var inset := 0.0:
	set(value):
		inset = value
		_place()
var body := 1.0:
	set(value):
		body = value
		_place()
var shade := 1.0:
	set(value):
		shade = clampf(value, 0.0, 1.0)
		shade_changed.emit(shade)

func _ready() -> void:
	animation.animation_finished.connect(_finished)
	_grip.grabbed.connect(_grab)
	_grip.dragged.connect(_pull)
	_grip.released.connect(_release)

func _place() -> void:
	position.x = lerpf(-size.x - EDGE_CLEARANCE, inset, clampf(body, 0, 1))

func _grab() -> void:
	# Re-grabbing during spring-back should start at the current lip position.
	if _settling:
		_settling.kill()
	_grip_origin = 1.0 if animation.is_playing() else body

func _pull(distance: float) -> void:
	if animation.is_playing():
		return
	body = clampf(_grip_origin - distance / (size.x + inset + EDGE_CLEARANCE), 0.0, 1.0)
	shade = body

func _release(close: bool) -> void:
	if close:
		close_requested.emit()
	elif not animation.is_playing() and body < 1.0:
		_settle(1.0, 0.17 if _motion.button_pressed else 0.0)

func _settle(target: float, seconds: float) -> void:
	if _settling:
		_settling.kill()
	if seconds <= 0.0:
		body = target
		shade = target
		return
	_settling = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC)
	_settling.set_ease(Tween.EASE_OUT if target > 0.0 else Tween.EASE_IN_OUT)
	_settling.tween_property(self, "body", target, seconds)
	_settling.tween_property(self, "shade", target, seconds)
	if target == 0.0:
		_settling.finished.connect(dismissed.emit)

func reveal(enabled: bool) -> void:
	if _settling:
		_settling.kill()
	_grip.mouse_filter = MOUSE_FILTER_STOP
	animation.play(&"reveal")
	animation.seek(0.0 if enabled else animation.current_animation_length, true)
	if not enabled:
		animation.pause()

func dismiss(enabled: bool) -> void:
	_grip.cancel()
	_grip.mouse_filter = MOUSE_FILTER_IGNORE
	if _settling:
		_settling.kill()
	if not enabled or body <= 0.01:
		animation.pause()
		shade = 0.0
		dismissed.emit()
	elif animation.is_playing():
		# Reverse all layers from the current pose, even after the panel stops.
		var speed := maxf(1.7, animation.current_animation_position / 0.20)
		animation.play(&"reveal", -1.0, -speed, true)
	elif body < 1.0:
		_settle(0.0, clampf(0.20 * body, 0.07, 0.19))
	else:
		animation.play(&"dismiss")

func finish_reveal() -> void:
	if _settling and _settling.is_running():
		_settle(1.0, 0.0)
	if animation.is_playing():
		animation.seek(animation.current_animation_length, true)
		animation.pause()

func _finished(name: StringName) -> void:
	if name == &"dismiss" or animation.current_animation_position < 0.01:
		dismissed.emit()
