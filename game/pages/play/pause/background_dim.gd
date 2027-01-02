extends HBoxContainer

signal changed(percent: int)

@export var pause_brightness := false
const DEFAULT_BRIGHTNESS := preload("res://app/play_visuals.gd").DEFAULT_PAUSE_BRIGHTNESS
@onready var _slider: HSlider = $Slider
@onready var _reset: Button = $Row/Trailing/Reset

func _ready() -> void:
	if pause_brightness:
		$Title.text = "play.pause_brightness"
		_slider.accessibility_name = $Title.text
		$Row/Trailing/Preview.hide()
		_reset.show()
		_reset.pressed.connect(func() -> void: _slider.value = DEFAULT_BRIGHTNESS)
	$Row/Less.pressed.connect(func() -> void: _slider.value -= _slider.step)
	$Row/More.pressed.connect(func() -> void: _slider.value += _slider.step)
	_slider.value_changed.connect(func(value: float) -> void:
		var percent := roundi(value)
		_refresh(percent)
		changed.emit(percent)
	)

func set_cover(art: Texture2D) -> void:
	$Row/Trailing/Preview/Cover.texture = art

func display(percent: int) -> void:
	_slider.set_value_no_signal(percent)
	_refresh(percent)

func _refresh(percent: int) -> void:
	if pause_brightness:
		_reset.disabled = percent == DEFAULT_BRIGHTNESS
	else:
		$Row/Trailing/Preview/Shade.color.a = percent / 100.0
	$Row/Value.text = "%d%%" % percent
	$Row/Less.disabled = percent <= _slider.min_value
	$Row/More.disabled = percent >= _slider.max_value
