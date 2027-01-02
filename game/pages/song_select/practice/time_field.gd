extends VBoxContainer
## The slider owns this endpoint even when the density graph replaces it.
signal mark_requested
const UI := preload("res://pages/song_select/palette.gd")
var seconds: HSlider
var _other: HSlider
var _first: bool

func setup(slider: HSlider, other: HSlider, first: bool, tone: Color) -> void:
	seconds = slider
	_other = other
	_first = first
	$Header/Caption.text = seconds.accessibility_name
	$Header/Key.text = "A" if first else "B"
	$Header/Key.add_theme_stylebox_override("normal", UI.panel(tone, 5))
	$Header/Key.add_theme_color_override("font_color", UI.INK)
	var mark: Button = $Edit/Mark
	mark.text = "practice.mark_start" if first else "practice.mark_end"
	mark.pressed.connect(mark_requested.emit)
	$Edit/Earlier.pressed.connect(_nudge.bind(-0.1))
	$Edit/Later.pressed.connect(_nudge.bind(0.1))
	display(seconds.value)

func update_marker(ms: int) -> void:
	var limit := roundi(_other.value * 1000)
	$Edit/Mark.disabled = ms >= limit if _first else ms <= limit

func display(value: float) -> void:
	$Header/Stamp.text = UI.clock_ms(roundi(value * 1000))
	$Edit/Earlier.disabled = value <= _low()
	$Edit/Later.disabled = value >= _high()

func _low() -> float:
	return seconds.min_value if _first else _other.value + 0.001

func _high() -> float:
	return _other.value - 0.001 if _first else seconds.max_value

func _nudge(step: float) -> void:
	seconds.value = clampf(seconds.value + step, _low(), _high())
