extends PanelContainer
## One card per activity. Fast tasks never flash, and progress updates reuse the same view.
enum Kind { INFO, PROGRESS, SUCCESS, WARNING, ERROR }
const TINT := [Color("a6caff"), Color("ff91b9"), Color("73e7c2"), Color("ffcf80"), Color("ff8796")]

@export var passive := false
@onready var _arrival := preload("res://components/motion/reveal.gd").new(self)
@onready var _icon: Control = $Row/Icon
@onready var message := $Row/Message
var _kind := Kind.INFO
var _muted := false
var _fraction := -1.0

func _ready() -> void:
	_icon.draw.connect(_draw_icon)
	$Row/Close.visible = not passive
	if passive:
		mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	$Row/Close.pressed.connect(_dismiss)
	$Timeout.timeout.connect(clear)
	$Delay.timeout.connect(_reveal)
	if not passive:
		mouse_filter = MOUSE_FILTER_STOP
		mouse_entered.connect(func() -> void: $Timeout.paused = true)
		mouse_exited.connect(func() -> void: $Timeout.paused = false)

func post(key: String, fields: Array = [], kind := Kind.INFO, seconds := 3.5, fraction := -1.0) -> void:
	if key.is_empty():
		clear()
		return
	if _muted and kind == Kind.PROGRESS:
		return
	_muted = false
	_kind = kind
	_fraction = fraction
	message.display(key, fields)
	_icon.queue_redraw()
	$Timeout.stop()
	if kind == Kind.PROGRESS:
		if not visible and $Delay.is_stopped():
			$Delay.start()
		return
	$Delay.stop()
	_reveal()
	if seconds > 0:
		$Timeout.start(seconds)

func _reveal() -> void:
	if not visible:
		show()
		_arrival.play(0.28, 0.16)

func _dismiss() -> void:
	var progress := _kind == Kind.PROGRESS
	clear()
	_muted = progress

func clear() -> void:
	$Delay.stop()
	$Timeout.stop()
	$Timeout.paused = false
	_muted = false
	hide()

func _draw_icon() -> void:
	var center := _icon.size * 0.5
	var color: Color = TINT[_kind]
	_icon.draw_circle(center, 16, Color(color, 0.15), true, -1, true)
	_icon.draw_set_transform(center)
	match _kind:
		Kind.SUCCESS:
			_icon.draw_polyline(PackedVector2Array([Vector2(-7, 0), Vector2(-2, 5), Vector2(7, -5)]), color, 2.6, true)
		Kind.PROGRESS:
			var end := TAU * clampf(_fraction, 0.001, 1.0) if _fraction >= 0 else TAU * 0.76
			_icon.draw_arc(Vector2.ZERO, 11, -PI / 2, end - PI / 2, 44, color, 2.6, true)
			if _fraction < 0:
				_icon.draw_colored_polygon(PackedVector2Array([Vector2(-15, 2), Vector2(-7, 2), Vector2(-11, -5)]), color)
		_:
			var direction := 1 if _kind == Kind.INFO else -1
			_icon.draw_circle(Vector2(0, -6 * direction), 1.8, color, true, -1, true)
			_icon.draw_line(Vector2(0, -2 * direction), Vector2(0, 7 * direction), color, 2.8, true)
