extends VBoxContainer

signal changed(percent: int)

@onready var _slider: HSlider = $Slider

func _ready() -> void:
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
	$Row/Trailing/Preview/Shade.color.a = percent / 100.0
	$Row/Value.text = "%d%%" % percent
	$Row/Less.disabled = percent <= _slider.min_value
	$Row/More.disabled = percent >= _slider.max_value
