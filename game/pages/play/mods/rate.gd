extends Control

signal changed(rate: float)
signal pitch_changed(value: float)

const UI := preload("res://pages/song_select/palette.gd")
const PRESETS := [0.5, 1.0, 1.5, 2.0]
const Switch := preload("res://pages/play/mods/switch.gd")

var _pitch := Switch.new()
var _on := UI.panel(Color("ff82aa36"), 12, UI.PINK, 1)
var _off := UI.panel(Color("ffffff0e"), 12)
var _shown := 1.0
@onready var slider: HSlider = $Slider

func _ready() -> void:
	$Pitch.add_child(_pitch)
	_pitch.toggled.connect(func(on: bool) -> void: pitch_changed.emit(float(on)))
	$Entry.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER_DECIMAL
	$Entry.add_theme_font_override("font", get_theme_font("grade", "Song"))
	$Entry.text_submitted.connect(func(_text: String) -> void: $Entry.release_focus())
	$Entry.focus_exited.connect(_commit)
	$Minus.pressed.connect(_step.bind(-1))
	$Plus.pressed.connect(_step.bind(1))
	for value: float in PRESETS:
		var preset := Button.new()
		preset.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		preset.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		preset.text = String.num(value, 2).trim_suffix(".0") + "×"
		preset.add_theme_font_size_override("font_size", 20)
		preset.pressed.connect(changed.emit.bind(value))
		$Presets.add_child(preset)
	$Ticks.draw.connect(_scale_marks)
	slider.value_changed.connect(changed.emit)

func display(data: Dictionary, options: Array) -> void:
	slider.set_block_signals(true)
	slider.max_value = data.rate_max
	slider.min_value = data.rate_min
	slider.step = data.rate_step
	slider.set_block_signals(false)
	$Pitch.visible = false
	for item in options:
		if item.name == "pitch":
			$Pitch.visible = true
			_pitch.set_pressed_no_signal(item.value > 0)
			_pitch.queue_redraw()
	sync(data.rate)

func sync(value: float) -> void:
	# A restored preset such as HT 0.75 can sit between the new slider ticks.
	_shown = value
	slider.set_value_no_signal(value)
	$Entry.text = UI.adjustment_value(value)
	$Minus.disabled = is_equal_approx(value, slider.min_value)
	$Plus.disabled = is_equal_approx(value, slider.max_value)
	for i in PRESETS.size():
		var button: Button = $Presets.get_child(i)
		var selected := is_equal_approx(value, PRESETS[i])
		button.add_theme_stylebox_override("normal", _on if selected else _off)
		button.add_theme_color_override("font_color", UI.PINK if selected else UI.LIGHT)
	$Ticks.queue_redraw()

func _commit() -> void:
	var text: String = $Entry.text.strip_edges().replace(",", ".")
	if text.is_valid_float() and is_finite(text.to_float()) and not is_equal_approx(text.to_float(), _shown):
		changed.emit(clampf(text.to_float(), slider.min_value, slider.max_value))
	else:
		sync(_shown)

func _step(direction: int) -> void:
	var next := slider.value
	if is_equal_approx(next, _shown) or (next - _shown) * direction < 0.0:
		next += slider.step * direction
	changed.emit(clampf(next, slider.min_value, slider.max_value))

func _draw() -> void:
	UI.icon(self, "speed", Vector2(12, 21), 27, UI.PINK)

func _scale_marks() -> void:
	var ticks := $Ticks
	var marks := maxi(1, roundi((slider.max_value - slider.min_value) / slider.step))
	for i in marks + 1:
		var x: float = ticks.size.x * i / marks
		var value := lerpf(slider.min_value, slider.max_value, float(i) / marks)
		var major := i == 0 or i == marks or is_equal_approx(value, snappedf(value, 0.5))
		var tone := UI.PINK if x <= slider.ratio * ticks.size.x else Color("757991")
		ticks.draw_line(Vector2(x, 0), Vector2(x, 15 if major else 6), tone, 2)
		if major:
			ticks.draw_string(get_theme_font("body", "Song"), Vector2(x - 25, 39), "%.1f" % value,
				HORIZONTAL_ALIGNMENT_CENTER, 50, 17, UI.MUTED)
