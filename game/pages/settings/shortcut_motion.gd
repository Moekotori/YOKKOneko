extends PanelContainer
## Set both surfaces from one progress value so Esc can reverse a partial entry.
@onready var _shade := get_parent() as ColorRect
var _drawer: Control
var _motion := true
var _travel: Tween
var _swap: Tween
var _amount := 0.0:
	set(value):
		_amount = value
		_shade.modulate.a = value
		scale = Vector2.ONE * lerpf(0.975, 1.0, value)
		if _drawer:
			_drawer.modulate.a = 1.0 - value

func present(drawer: Control, motion: bool) -> void:
	_drawer = drawer
	_motion = motion
	if not motion:
		_settled()
		return
	pivot_offset = size * 0.5
	_amount = 0.0
	_travel = create_tween().set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	_travel.tween_property(self, "_amount", 1.0, 0.22)
	_travel.tween_callback(_settled)

func _settled() -> void:
	if _drawer:
		_drawer.hide()
		_drawer.modulate.a = 1.0

func switch_group(group: Control) -> void:
	if _swap:
		_swap.kill()
	if _motion:
		_swap = create_tween().set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
		_swap.tween_property(group, "modulate:a", 1.0, 0.16).from(0.35)

func dismiss() -> void:
	if not _motion:
		return
	if _travel:
		_travel.kill()
	if _drawer:
		_drawer.modulate.a = 1.0 - _amount
		_drawer.show()
	if _amount > 0.0:
		_travel = create_tween().set_pause_mode(Tween.TWEEN_PAUSE_PROCESS)
		_travel.set_ease(Tween.EASE_IN_OUT).set_trans(Tween.TRANS_SINE)
		_travel.tween_property(self, "_amount", 0.0, 0.14 * _amount)
		await _travel.finished
