extends HSlider
## One slanted segment per selectable half-second. The native slider handles drag,
## touch and keyboard input across the full height of the control.

signal selected(milliseconds: int)

const UI := preload("res://pages/song_select/palette.gd")
const Tuning := preload("res://app/play_tuning.gd")
const LIMITS: Array = Tuning.LIMITS.resume_ms

@onready var _minus: Button = $Row/Less
@onready var _plus: Button = $Row/More
@onready var _readout: Label = $Row/Time/Value
@onready var _reset: Button = $Row/Trailing/Reset
var _lit := UI.panel(UI.PINK, 3)
var _empty := UI.panel(Color("3a3d5b"), 3)
var _dragging := false

func _ready() -> void:
	$Row.minimum_size_changed.connect(_fit_controls)
	_fit_controls()
	max_value = LIMITS[1]
	min_value = LIMITS[0]
	step = Tuning.PREP_STEP_MS
	_lit.skew = Vector2(0.25, 0)
	_empty.skew = _lit.skew
	_minus.pressed.connect(func() -> void: value -= step)
	_plus.pressed.connect(func() -> void: value += step)
	_reset.pressed.connect(func() -> void: value = LIMITS[2])
	drag_started.connect(func() -> void: _dragging = true)
	drag_ended.connect(func(changed: bool) -> void:
		_dragging = false
		if changed:
			selected.emit(roundi(value))
	)
	value_changed.connect(func(ms: float) -> void:
		display(roundi(ms))
		if not _dragging:
			selected.emit(roundi(ms))
	)
	for event in [mouse_entered, mouse_exited, focus_entered, focus_exited]:
		event.connect(queue_redraw)
	display(LIMITS[2])

func _fit_controls() -> void:
	custom_minimum_size.x = $Row.get_combined_minimum_size().x

func display(ms: int) -> void:
	set_value_no_signal(ms)
	_readout.text = "%.1f" % (value / 1000.0)
	_minus.disabled = value <= min_value
	_plus.disabled = value >= max_value
	_reset.disabled = value == LIMITS[2]
	queue_redraw()

func _draw() -> void:
	var count := roundi((max_value - min_value) / step) + 1
	var width := size.x / count
	var lit := roundi((value - min_value) / step) + 1
	var highlight := has_focus(true) or Rect2(Vector2.ZERO, size).has_point(get_local_mouse_position())
	_lit.bg_color = UI.PINK.lightened(0.18) if highlight else UI.PINK
	for i in count:
		var bar := Rect2(width * i + 3, size.y * 0.5 - 6, width - 6, 12)
		draw_style_box(_lit if i < lit else _empty, bar)
