extends BaseButton
## The audio clock controls availability. Tweens only move the artwork.

var _remaining: Callable
var _duration := 0.0
var _motion := true
var _slide: Tween
var _hover: Tween
@onready var _face: Panel = $Face
@onready var _arrow: TextureRect = $Face/Tip/Arrow
@onready var _fill: ColorRect = $Face/Track/Fill

func _ready() -> void:
	mouse_entered.connect(_highlight.bind(true))
	mouse_exited.connect(_highlight.bind(false))
	reset()

func reset() -> void:
	if _slide:
		_slide.kill()
	if _hover:
		_hover.kill()
	set_process(false)
	_remaining = Callable()
	disabled = true
	hide()

func present(remaining: Callable, keyboard: bool, motion: bool) -> void:
	reset()
	_duration = remaining.call()
	if _duration <= 0:
		return
	_remaining = remaining
	_motion = motion
	var hint := keyboard and not OS.has_feature("mobile")
	$Face/Key.visible = hint
	offset_left = -330.0 if hint else -248.0
	_arrow.position.x = 13.0
	_face.position.x = 13.0
	_face.modulate.a = 1.0
	_fill.scale.x = 0.0
	disabled = false
	show()
	set_process(true)
	if motion:
		var seconds := minf(0.34, _duration / 3000.0)
		_face.position.x += 74.0
		_face.modulate.a = 0.0
		_slide = create_tween().set_parallel().set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUART)
		_slide.tween_property(_face, "position:x", 13.0, seconds)
		_slide.tween_property(_face, "modulate:a", 1.0, seconds * 0.72)

func _process(_delta: float) -> void:
	var left: float = _remaining.call()
	if left <= 0.0:
		dismiss(false)
	else:
		_fill.scale.x = clampf(1.0 - left / _duration, 0.0, 1.0)

func covers(point: Vector2) -> bool:
	return not disabled and is_visible_in_tree() and Rect2(Vector2.ZERO, size).has_point(
			get_global_transform_with_canvas().affine_inverse() * point)

func _highlight(active: bool) -> void:
	if disabled or not _motion:
		return
	if _hover:
		_hover.kill()
	_hover = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_hover.tween_property(_arrow, "position:x", 21.0 if active else 13.0, 0.14)

func dismiss(skipped: bool) -> void:
	if not _motion or not is_visible_in_tree():
		reset()
		return
	if _slide:
		_slide.kill()
	if _hover:
		_hover.kill()
	set_process(false)
	_remaining = Callable()
	disabled = true
	_slide = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC)
	if skipped:
		_slide.tween_property(_arrow, "position:x", 43.0, 0.17).set_ease(Tween.EASE_IN)
		_slide.tween_property(_fill, "scale:x", 1.0, 0.12).set_ease(Tween.EASE_OUT)
	else:
		_fill.scale.x = 1.0
	_slide.tween_property(_face, "position:x", 144.0 if skipped else 62.0, 0.23).set_ease(Tween.EASE_IN)
	_slide.tween_property(_face, "modulate:a", 0.0, 0.16).set_delay(0.07).set_ease(Tween.EASE_IN_OUT)
	_slide.chain().tween_callback(hide)
