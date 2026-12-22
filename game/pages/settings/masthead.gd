extends Control
## The visible reels follow the menu player's actual beat, including seeks.
signal pressed
@onready var tape: TextureButton = $Drop/Tape
@onready var _face: TextureRect = $Drop/Tape/Face
@onready var _left: TextureRect = $Drop/Tape/Face/Left
@onready var _right: TextureRect = $Drop/Tape/Face/Right
@onready var _pulse: ShaderMaterial = $Trace/Line.material
var clock: Callable
var _playing := false
var _motion := true
var _lift: Tween
var _held := false

func _ready() -> void:
	tape.pressed.connect(pressed.emit)
	tape.mouse_entered.connect(_hover)
	tape.mouse_exited.connect(_hover)
	tape.button_down.connect(_press.bind(true))
	tape.button_up.connect(_press.bind(false))
	visibility_changed.connect(_run)
	_run()

func configure(available: bool, motion: bool) -> void:
	tape.disabled = not available
	tape.mouse_filter = MOUSE_FILTER_STOP if available else MOUSE_FILTER_IGNORE
	set_motion(motion)

func set_motion(enabled: bool) -> void:
	_motion = enabled
	_hover()
	_run()

func playing(active: bool) -> void:
	_playing = active
	tape.tooltip_text = "settings.pause" if active else "settings.listen"
	_run()

func _run() -> void:
	set_process(_motion and _playing and is_visible_in_tree() and clock.is_valid())
	if not is_processing():
		_face.scale = Vector2.ONE
		_pulse.set_shader_parameter("cursor", -1.0)
	if not is_visible_in_tree():
		_held = false
		_hover()

func _process(_delta: float) -> void:
	var beat: float = clock.call()
	var phase := 1.0 - fposmod(beat, 1.0)
	_left.rotation = beat * 0.85
	_right.rotation = beat * 0.85 + 0.4
	_face.scale = Vector2.ONE * (1.0 + 0.032 * phase * phase * phase)
	_pulse.set_shader_parameter("cursor", fposmod(beat, 2.0) * 0.42 - 0.04)

func _press(down: bool) -> void:
	_held = down
	_hover()

func _hover() -> void:
	if _lift:
		_lift.kill()
	if not _motion or not is_visible_in_tree():
		_face.position.y = 0.0
		_face.rotation = 0.0
		_face.scale = Vector2.ONE
		return
	var high := tape.is_hovered() and not tape.disabled
	_lift = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
	_lift.tween_property(_face, "position:y", 2.0 if _held else (-3.0 if high else 0.0), 0.13)
	_lift.tween_property(_face, "rotation", 0.05 if _held else (0.10 if high else 0.0), 0.19)
