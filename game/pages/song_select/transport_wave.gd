extends "res://pages/song_select/chart_rail.gd"
## Ease a click from the visible position. A moving pointer takes over immediately.
var motion := true:
	set(value):
		motion = value
		if not motion:
			_stop_glide()

var _glide: Tween
var _from := 0.0
var _target := 0.0

func _ready() -> void:
	super()
	preview_changed.connect(_point)
	resized.connect(func() -> void: _point(_hover))
	$Pointer.draw.connect(_draw_pointer)

func _point(fraction: float) -> void:
	$Pointer.visible = fraction >= 0
	$Pointer.position.x = fraction * size.x

func _draw_pointer() -> void:
	$Pointer.draw_line(Vector2.ZERO, Vector2(0, size.y), Color(UP, 0.95), 2.5, true)
	$Pointer.draw_circle(Vector2.ZERO, 4.0, UP, true, -1, true)
	$Pointer.draw_circle(Vector2.ZERO, 2.0, Color.WHITE, true, -1, true)

func _played_fraction() -> float:
	return progress

func set_playback(fraction: float) -> void:
	_target = fraction
	if not _glide:
		super(fraction)

func _move(x: float, begin: bool, done: bool, selecting: bool, cancelled := false) -> void:
	var at := clampf(x / maxf(size.x, 1.0), 0, 1)
	if begin and not selecting and not cancelled and motion:
		_from = progress
		_stop_glide(false)
		if absf(_from - at) * size.x > 2.0:
			_glide = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
			_glide.tween_method(_slide, 0.0, 1.0, 0.105)
			_glide.finished.connect(func() -> void: _glide = null)
	elif _drag and _glide and not is_equal_approx(at, _hover):
		_stop_glide(false)
	super(x, begin, done, selecting, cancelled)

func _slide(amount: float) -> void:
	progress = lerpf(_from, _target, amount)
	_place_playhead()

func _stop_glide(settle := true) -> void:
	if _glide:
		_glide.kill()
		_glide = null
		if settle:
			set_playback(_target)

func cancel_scrub() -> void:
	_stop_glide()
	super()
