extends Label
## Keep keyboard speed changes visible without opening the controls.

var _fade: Tween

func present(caption: String, motion: bool) -> void:
	clear()
	text = caption
	modulate.a = 1
	show()
	_fade = create_tween()
	_fade.tween_interval(1.1)
	if motion:
		_fade.tween_property(self, "modulate:a", 0.0, 0.18)
	_fade.tween_callback(hide)

func clear() -> void:
	if _fade:
		_fade.kill()
	hide()
