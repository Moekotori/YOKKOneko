extends Control

signal changed(rate: float)
signal pitch_changed(value: float)

const UI := preload("res://pages/song_select/palette.gd")
const PRESETS := [0.5, 1.0, 1.5, 2.0]
const Switch := preload("res://pages/play/mods/switch.gd")

var source_bpm := 0.0
@onready var _pitch := Switch.new()
@onready var _digits: int = $Entry.get_theme_font_size("font_size")
var _shown := 1.0
@onready var slider: HSlider = $Slider

func _ready() -> void:
	$Pitch.add_child(_pitch)
	_pitch.toggled.connect(func(on: bool) -> void: pitch_changed.emit(float(on)))
	$Entry.accessibility_name = "mods.rate"
	$Entry.virtual_keyboard_type = LineEdit.KEYBOARD_TYPE_NUMBER_DECIMAL
	$Entry.add_theme_font_override("font", get_theme_font("grade", "Song"))
	$Entry.text_submitted.connect(func(_text: String) -> void: $Entry.release_focus())
	$Entry.focus_exited.connect(_commit)
	$Entry.text_changed.connect(_fit_value)
	$Minus.pressed.connect(_step.bind(-1))
	$Plus.pressed.connect(_step.bind(1))
	for value: float in PRESETS:
		var preset := Button.new()
		preset.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		preset.toggle_mode = true
		preset.mouse_default_cursor_shape = CURSOR_POINTING_HAND
		preset.text = String.num(value, 2).trim_suffix(".0") + "×"
		preset.add_theme_font_size_override("font_size", 22)
		preset.add_theme_font_override("font", get_theme_font("strong", "Song"))
		preset.pressed.connect(changed.emit.bind(value))
		$Presets.add_child(preset)
	slider.add_theme_stylebox_override("slider", get_theme_stylebox("slider", "HSlider"))
	$Ticks.draw.connect(_scale_marks)
	slider.value_changed.connect(changed.emit)

func _fit_value(text: String) -> void:
	# Centre the number and unit together, including precise BPM ratios.
	var font: Font = $Entry.get_theme_font("font")
	var width := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, _digits).x
	var room: float = $Entry.size.x - 28
	var px := clampi(floori(_digits * room / maxf(width, 1.0)), 32, _digits)
	$Entry.add_theme_font_size_override("font_size", px)
	$Unit.position.x = $Entry.position.x + ($Entry.size.x + minf(room, width * px / _digits)) * 0.5 + 9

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
	custom_minimum_size.y = $Pitch.offset_bottom if $Pitch.visible else $Presets.offset_bottom
	sync(data.rate)

func sync(value: float) -> void:
	# A restored preset such as HT 0.75 can sit between the new slider ticks.
	_shown = value
	slider.set_value_no_signal(value)
	$Entry.text = format_value(value)
	_fit_value($Entry.text)
	$Tempo.visible = source_bpm > 0.0
	if $Tempo.visible:
		$Tempo/Source.visible = not is_equal_approx(value, 1.0)
		$Tempo/Source.text = String.num(source_bpm, 2).trim_suffix(".0") + "  →"
		$Tempo/Target.text = String.num(source_bpm * value, 2).trim_suffix(".0")
	$Minus.disabled = is_equal_approx(value, slider.min_value)
	$Plus.disabled = is_equal_approx(value, slider.max_value)
	for i in PRESETS.size():
		var button: Button = $Presets.get_child(i)
		button.set_pressed_no_signal(is_equal_approx(value, PRESETS[i]))
	$Ticks.queue_redraw()

func format_value(value: float) -> String:
	return "%.2f" % value if is_equal_approx(value, snappedf(value, 0.01)) else UI.adjustment_value(value)

func _commit() -> void:
	var text: String = $Entry.text.strip_edges().replace(",", ".")
	if text == format_value(_shown) or not text.is_valid_float():
		sync(_shown)
		return
	var value := text.to_float()
	if not is_finite(value) or is_equal_approx(value, _shown):
		sync(_shown)
	else:
		changed.emit(clampf(value, slider.min_value, slider.max_value))

func _step(direction: int) -> void:
	var next := slider.value
	if is_equal_approx(next, _shown) or (next - _shown) * direction < 0.0:
		next += slider.step * direction
	changed.emit(clampf(next, slider.min_value, slider.max_value))

func _draw() -> void:
	UI.icon(self, "speed", Vector2(20, 21), 37, UI.LIGHT)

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
