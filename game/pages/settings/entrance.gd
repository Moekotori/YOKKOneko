extends Panel
## Absolute travel for the two layers, with the sidebar always in front.
signal shade_changed(amount: float)
signal dismissed
@onready var animation: AnimationPlayer = $Entrance
@onready var _rail: Control = $Sidebar
@onready var _wake: ColorRect = $Wake

var inset := 0.0:
	set(value):
		inset = value
		_place()
var body := 1.0:
	set(value):
		body = value
		_place()
var sidebar := 1.0:
	set(value):
		sidebar = value
		_place()
var reach := 0.0:
	set(value):
		reach = value
		_wake.visible = value > 0.01
		_wake.material.set_shader_parameter("reach", clampf(value, 0.0, 1.0))
var shade := 1.0:
	set(value):
		shade = clampf(value, 0.0, 1.0)
		shade_changed.emit(shade)

func _ready() -> void:
	animation.animation_finished.connect(_finished)

func _place() -> void:
	position.x = inset - (size.x + _wake.size.x) * (1.0 - clampf(body, 0, 1))
	_rail.position.x = inset - position.x - _rail.size.x * (1.0 - clampf(sidebar, 0, 1))

func reveal(enabled: bool) -> void:
	animation.play(&"reveal")
	animation.seek(0.0 if enabled else animation.current_animation_length, true)
	if not enabled:
		animation.pause()

func dismiss(enabled: bool) -> void:
	if not enabled or body <= 0.01:
		animation.pause()
		shade = 0.0
		dismissed.emit()
	elif animation.is_playing() and body < 0.99:
		# Keep the current pose on an early Escape.
		animation.play(&"reveal", -1.0, -1.7, true)
	else:
		animation.play(&"dismiss")

func finish_reveal() -> void:
	if animation.is_playing():
		animation.seek(animation.current_animation_length, true)
		animation.pause()

func _finished(name: StringName) -> void:
	if name == &"dismiss" or animation.current_animation_position < 0.01:
		dismissed.emit()
