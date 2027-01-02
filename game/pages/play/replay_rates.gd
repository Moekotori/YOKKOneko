extends HBoxContainer
## The transport owns the selected rate, including changes from shortcuts.
signal selected(speed: float)
const PRESETS := [0.5, 0.75, 1.0, 1.25, 1.5, 2.0]
const Response := preload("res://components/motion/response.gd")
var _choices: Dictionary[float, Button] = {}
@onready var _left := Response.new(self)
@onready var _opacity := Response.new(self, _fade_mark)

func _ready() -> void:
	_fade_mark()
	for speed: float in PRESETS:
		if speed == 1.0:
			continue
		var choice := Button.new()
		choice.text = "%s×" % str(speed).trim_suffix(".0")
		choice.name = "Rate%d" % roundi(speed * 100)
		choice.auto_translate_mode = AUTO_TRANSLATE_MODE_DISABLED
		choice.focus_mode = FOCUS_NONE
		choice.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		choice.size_flags_horizontal = SIZE_EXPAND_FILL
		choice.theme_type_variation = &"RateChoice"
		choice.toggle_mode = true
		choice.pressed.connect(selected.emit.bind(speed))
		_choices[speed] = choice
		add_child(choice)
	sort_children.connect(_align_mark)

func reflect(speed: float, animate: bool) -> void:
	for preset in _choices:
		_choices[preset].set_pressed_no_signal(is_equal_approx(speed, preset))
	_align_mark(animate)

func _align_mark(animate := false) -> void:
	for choice in _choices.values():
		if choice.button_pressed:
			_left.move(choice.position.x, 0.17, animate and _opacity.amount > 0)
			_opacity.move(1.0, 0.13, animate)
			return
	_opacity.move(0.0, 0.11, animate)

func _fade_mark() -> void:
	self_modulate.a = _opacity.amount

func _draw() -> void:
	var rect := Rect2(_left.amount, 0, size.x / _choices.size(), size.y)
	draw_style_box(get_theme_stylebox("pressed", "Button"), rect)
