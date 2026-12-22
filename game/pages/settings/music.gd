extends Control
## Visuals only. The home player owns playback, duration and seek requests.
const PLAY := preload("res://assets/icons/play.svg")
const PAUSE := preload("res://assets/icons/pause.svg")
@onready var _cover: TextureRect = %Cover
@onready var _outgoing: TextureRect = %Cover/Outgoing
@onready var _hint: Label = %Hint
var _fade: Tween
var _bpm := 0
var _duration := 0.0
var _second := -1

func _ready() -> void:
	%Wave.preview_changed.connect(_preview)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _second < 0:
		_caption()

func show_track(track: Dictionary, active: bool, animate: bool) -> void:
	if _cover.texture != track.cover:
		_change_cover(track.cover, animate)
		%Track.text = track.title
		_bpm = track.bpm
		_duration = track.stream.get_length()
		_second = -1
		_caption()
	%Play.icon = PAUSE if active else PLAY
	%Play.tooltip_text = "settings.pause" if active else "settings.listen"

func _change_cover(next: Texture2D, animate: bool) -> void:
	if _fade:
		_fade.kill()
	# Going back mid-fade keeps the same mix of the two covers.
	var opacity := 1.0 - _outgoing.self_modulate.a if next == _outgoing.texture else 1.0
	_outgoing.texture = _cover.texture if animate else null
	_cover.texture = next
	if not _outgoing.texture:
		return
	_outgoing.self_modulate.a = opacity
	_fade = create_tween().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
	_fade.tween_property(_outgoing, "self_modulate:a", 0.0, 0.32)
	_fade.tween_callback(_outgoing.set_texture.bind(null))

func _caption() -> void:
	if _bpm:
		_hint.text = tr("settings.track") % _bpm
	_hint.remove_theme_color_override("font_color")

func _preview(fraction: float) -> void:
	var second := floori(fraction * _duration) if fraction >= 0 else -1
	if _second == second:
		return
	_second = second
	if second < 0:
		_caption()
	else:
		_hint.text = %Wave.time_text(second, _duration)
		_hint.add_theme_color_override("font_color", %Wave.played_color)
