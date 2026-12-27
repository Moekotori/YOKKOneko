extends TextureRect
## Keep the last image until the selected cover arrives. A failed image never reuses another song's art.
@export var previous: TextureRect
var _fallback: Texture2D
var _wanted := -1
var _focus := 0.5
var _pending := false
var _fade: Tween
var _next: Texture2D
var motion := true:
	set(value):
		motion = value
		if not value:
			_settle()

func _ready() -> void:
	resized.connect(_resize)
	hidden.connect(_settle)
	_resize()

func _settle() -> void:
	if _fade:
		_fade.kill()
		_fade = null
	if _next:
		texture = _next
		_next = null
		material.set_shader_parameter("anchor", _focus)
	previous.texture = null
	material.set_shader_parameter("arrival", 0.0)

func _resize() -> void:
	material.set_shader_parameter("extent", size)
	previous.material.set_shader_parameter("extent", size)

func current() -> Texture2D:
	if _pending:
		return _fallback
	return _next if _next else texture

## A round may start during a crossfade or directly from a replay or rotation.
func resolved_for(index: int) -> Texture2D:
	if index != _wanted or _pending:
		return null
	var art := current()
	return art if art != _fallback else null

func request(index: int, art: Texture2D, fallback: Texture2D, pending: bool, focus: float) -> void:
	_next = null
	_wanted = index
	_fallback = fallback
	_focus = focus
	_pending = pending
	if not pending:
		loaded(index, art)

func loaded(index: int, art: Texture2D) -> void:
	if index != _wanted:
		return
	_next = null
	_pending = false
	if not art:
		art = _fallback
	if art == texture:
		material.set_shader_parameter("anchor", _focus)
		return
	if not motion or not is_visible_in_tree():
		_settle()
		texture = art
		material.set_shader_parameter("anchor", _focus)
		return
	# Returning to the outgoing cover swaps layers with complementary opacity.
	var reversing := previous.texture == art
	if previous.texture and not reversing and previous.modulate.a < 1.0:
		# Both layers are visible. Finish their blend in at most 72 ms, keeping only the latest request.
		_next = art
		_fade.set_speed_scale(4.0)
		return
	if _fade:
		_fade.kill()
	var arrival := 1.0
	var opacity := 1.0
	if reversing:
		opacity = 1.0 - previous.modulate.a
		arrival = previous.material.get_shader_parameter("arrival")
	if reversing or not previous.texture:
		previous.texture = texture
		previous.material.set_shader_parameter("anchor", material.get_shader_parameter("anchor"))
		previous.material.set_shader_parameter("arrival", material.get_shader_parameter("arrival"))
	texture = art
	material.set_shader_parameter("anchor", _focus)
	material.set_shader_parameter("arrival", arrival)
	previous.modulate.a = opacity
	var duration := 0.285 * sqrt(opacity)
	_fade = create_tween().set_parallel().set_ease(Tween.EASE_OUT)
	_fade.tween_property(previous, "modulate:a", 0.0, duration).set_trans(Tween.TRANS_SINE)
	_fade.tween_callback(_blended).set_delay(duration)
	if arrival > 0.0:
		_fade.tween_property(material, "shader_parameter/arrival", 0.0, 0.69).set_trans(Tween.TRANS_CUBIC)

func _blended() -> void:
	previous.texture = null
	if _next:
		loaded(_wanted, _next)

func frame_artwork(amount: float) -> void:
	material.set_shader_parameter("framing", amount)
	previous.material.set_shader_parameter("framing", amount)
