extends TextureRect
## Keep the last image until the selected cover arrives. A failed image never reuses another song's art.
@export var previous: TextureRect
var _fallback: Texture2D
var _wanted := -1
var _focus := 0.5
var _pending := false
var _fade: Tween
var _frame: Tween
var _framing_amount := 0.0
var motion := true:
	set(value):
		motion = value
		if not value and _fade:
			_fade.kill()
			previous.texture = null
			material.set_shader_parameter("arrival", 0.0)

func _ready() -> void:
	resized.connect(_resize)
	_resize()

func _resize() -> void:
	material.set_shader_parameter("extent", size)
	previous.material.set_shader_parameter("extent", size)

func current() -> Texture2D:
	return _fallback if _pending else texture

func request(index: int, art: Texture2D, fallback: Texture2D, pending: bool, focus: float) -> void:
	_wanted = index
	_fallback = fallback
	_focus = focus
	_pending = pending
	if not pending:
		loaded(index, art)

func loaded(index: int, art: Texture2D) -> void:
	if index != _wanted:
		return
	_pending = false
	if not art:
		art = _fallback
	if art == texture:
		return
	if _fade:
		_fade.kill()
	# When scrolling fast, dissolve from the dominant image, not a single frame of the skipped song.
	if not previous.texture or previous.modulate.a < 0.55:
		previous.texture = texture
		previous.material.set_shader_parameter("anchor", material.get_shader_parameter("anchor"))
		previous.material.set_shader_parameter("arrival", material.get_shader_parameter("arrival"))
	texture = art
	material.set_shader_parameter("anchor", _focus)
	if motion:
		_fade = create_tween().set_parallel().set_ease(Tween.EASE_OUT)
		_fade.tween_property(previous, "modulate:a", 0.0, 0.34).from(1.0).set_trans(Tween.TRANS_SINE)
		_fade.tween_property(material, "shader_parameter/arrival", 0.0, 0.84).from(1.0).set_trans(Tween.TRANS_QUART)
		_fade.tween_callback(previous.set_texture.bind(null)).set_delay(0.35)
	else:
		previous.texture = null

func frame_artwork(expand: bool) -> void:
	if _frame:
		_frame.kill()
	var value := 1.0 if expand else 0.0
	if motion:
		_frame = create_tween().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_frame.tween_method(_framing, _framing_amount, value, 0.35)
	else:
		_framing(value)

func _framing(amount: float) -> void:
	_framing_amount = amount
	material.set_shader_parameter("framing", amount)
	previous.material.set_shader_parameter("framing", amount)
