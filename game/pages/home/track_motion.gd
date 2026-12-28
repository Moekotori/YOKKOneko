extends RefCounted
## Cover swaps keep one outgoing thumbnail. Metadata and playback always update immediately.
const Motion := preload("res://components/motion/preference.gd")
var _title: Label
var _tempo: Label
var _cover: TextureRect
var _last: TextureRect
var _icon: TextureRect
var _text_y: Vector2
var _labels: Tween
var _blend: Tween
var _pulse: Tween
var _setting: Motion.Setting

func _init(title: Label, tempo: Label, cover: TextureRect, last: TextureRect, icon: TextureRect) -> void:
	_title = title
	_tempo = tempo
	_cover = cover
	_last = last
	_icon = icon
	_text_y = Vector2(title.position.y, tempo.position.y)
	_icon.pivot_offset = _icon.size * 0.5
	_setting = Motion.of(title)
	_setting.stopped.connect(finish)
	title.hidden.connect(finish)
	title.tree_exiting.connect(finish)

func change_title() -> void:
	if not _setting.enabled or not _title.is_visible_in_tree() or (_labels and _labels.is_running()):
		return
	_labels = _title.create_tween().set_parallel().set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_CUBIC)
	for line in [_title, _tempo]:
		var y := _text_y.x if line == _title else _text_y.y
		var delay := 0.025 if line == _tempo else 0.0
		line.modulate.a = 0.1
		line.position.y = y + 6
		_labels.tween_property(line, "position:y", y, 0.19).set_delay(delay)
		_labels.tween_property(line, "modulate:a", 1.0, 0.15).set_delay(delay)

func cover(texture: Texture2D) -> void:
	if texture == _cover.texture:
		return
	if _blend:
		_blend.kill()
	var previous := _cover.texture
	_cover.texture = texture
	if not _setting.enabled or not _cover.is_visible_in_tree() or not previous or not texture:
		_clear_cover()
		return
	# Reverse the existing mix if the user immediately returns to the previous track.
	if texture == _last.texture:
		_last.modulate.a = 1.0 - _last.modulate.a
		_last.texture = previous
	elif not _last.texture or _last.modulate.a < 0.5:
		_last.texture = previous
		_last.modulate.a = 1.0
	_blend = _cover.create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
	_blend.tween_property(_last, "modulate:a", 0.0, 0.22)
	_blend.tween_callback(_clear_cover)

func playback(texture: Texture2D) -> void:
	if _icon.texture == texture:
		return
	_icon.texture = texture
	if not _setting.enabled or not _icon.is_visible_in_tree():
		return
	if _pulse:
		_pulse.kill()
	_pulse = _icon.create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	_pulse.tween_property(_icon, "scale", Vector2.ONE, 0.17).from(Vector2.ONE * 0.76)
	_pulse.parallel().tween_property(_icon, "modulate:a", 1.0, 0.12).from(0.52)

func _clear_cover() -> void:
	_last.texture = null
	_last.modulate.a = 0.0
	_blend = null

func finish() -> void:
	if _labels:
		_labels.kill()
		_labels = null
		_title.position.y = _text_y.x
		_tempo.position.y = _text_y.y
		_title.modulate.a = 1.0
		_tempo.modulate.a = 1.0
	if _pulse:
		_pulse.kill()
		_pulse = null
		_icon.scale = Vector2.ONE
		_icon.modulate.a = 1.0
	if _blend:
		_blend.kill()
		_clear_cover()
