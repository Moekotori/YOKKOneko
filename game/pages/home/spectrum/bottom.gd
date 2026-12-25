extends TextureRect
## The texture contains 30 rows per second, shared by both preview transports.
const Player := preload("res://pages/home/player.gd")
var _player: Player
var _active := false
var _focused := true
var _fade: Tween
var motion := true:
	set(value):
		motion = value
		_refresh()

func configure(player: Player) -> void:
	_player = player
	set_process(false)
	player.playback_changed.connect(_playback_changed)
	visibility_changed.connect(_refresh)
	get_window().focus_entered.connect(_focus.bind(true))
	get_window().focus_exited.connect(_focus.bind(false))
	_playback_changed(false)

func _notification(what: int) -> void:
	if what == NOTIFICATION_RESIZED and material:
		material.set_shader_parameter(&"extent", size)

func _focus(focused: bool) -> void:
	_focused = focused
	_refresh()

func _playback_changed(active: bool) -> void:
	_active = active
	var next: Texture2D = Player.TRACKS[_player.index].spectrum
	if texture != next:
		texture = next
		material.set_shader_parameter(&"frame", 0.0)
	_refresh()

func _refresh() -> void:
	var animate := motion and _focused and is_visible_in_tree()
	var live := animate and _active
	if _fade and (not animate or live != is_processing()):
		_fade.kill()
	if not animate:
		material.set_shader_parameter(&"activity", 0.0)
	elif live != is_processing():
		_fade = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_fade.tween_property(material, "shader_parameter/activity", float(live), 0.18)
	set_process(live)
	if live:
		_update_frame()

func _process(_delta: float) -> void:
	_update_frame()

func _update_frame() -> void:
	material.set_shader_parameter(&"frame", _player.visual_seconds() * 30.0)
