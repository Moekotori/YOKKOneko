extends TextureRect
## The original two-row material shows the measured bands and their recent peaks.
const Player := preload("res://pages/home/player.gd")
var _player: Player
var _active := false
var _live_texture: ImageTexture
var _image: Image
var _next_sample := 0
var _fade: Tween
var _envelope := preload("res://pages/home/spectrum/envelope.gd").new()
var motion := true:
	set(value):
		motion = value
		_refresh()

func configure(player: Player) -> void:
	_player = player
	player.playback_changed.connect(_playback_changed)
	player.level_changed.connect(_refresh)
	visibility_changed.connect(_refresh)
	_refresh()

func _notification(what: int) -> void:
	if what == NOTIFICATION_RESIZED and material:
		material.set_shader_parameter(&"extent", size)

func _playback_changed(active: bool) -> void:
	_active = active
	_envelope.reset()
	_refresh()

func _refresh() -> void:
	var animate := motion and is_visible_in_tree() and not _player.muted \
		and _player.gain > 0 and _player.audio.has_method(&"read_spectrum")
	var live := animate and _active
	if _fade and (not animate or live != is_processing()):
		_fade.kill()
	if not animate:
		self_modulate.a = 0.0
		texture = null
		_envelope.reset()
	elif live != is_processing():
		_fade = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_fade.tween_property(self, "self_modulate:a", float(live), 0.18)
		if not live:
			_fade.tween_callback(func(): texture = null)
	set_process(live)
	if live:
		material.set_shader_parameter(&"gain_db", _player.spectrum_gain_db())
		_next_sample = 0
		_update_frame()

func _process(_delta: float) -> void:
	_update_frame()

func _update_frame() -> void:
	var now := Time.get_ticks_usec()
	if now < _next_sample:
		return
	_next_sample = now + 15000
	var data: PackedByteArray = _player.audio.read_spectrum()
	var bands := data.size()
	if data.count(0) == bands:
		texture = null
		_envelope.reset()
		return
	var rows := _envelope.update(data, now)
	if not _image or _image.get_width() != bands:
		_image = Image.create_from_data(bands, 2, false, Image.FORMAT_R8, rows)
		_live_texture = ImageTexture.create_from_image(_image)
	else:
		_image.set_data(bands, 2, false, Image.FORMAT_R8, rows)
		_live_texture.update(_image)
	if texture != _live_texture:
		texture = _live_texture
