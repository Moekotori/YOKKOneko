extends TextureRect
## Menu-only beat response. Derive phase from playback, including after a seek.
var listening := false
var motion := true:
	set(value):
		motion = value
		_update_animation()
var _player: Control
var _parts: Array
var _active := false
var _move: Tween
var _base_y := 0.0
@onready var _original := texture
var _skin_scale := 1.0

func _ready() -> void:
	_update_animation()

func apply_skin(art: Dictionary) -> void:
	texture = art.get("logo", _original)
	stretch_mode = STRETCH_KEEP_ASPECT_CENTERED if art.has("logo") else STRETCH_SCALE
	_skin_scale = art.get("logo_scale", 1.0)
	scale = Vector2.ONE * _skin_scale

func configure(player: Control, parts: Array) -> void:
	_player = player
	_parts = parts
	_base_y = position.y
	pivot_offset = size * 0.5
	player.playback_changed.connect(_playback_changed)
	visibility_changed.connect(_update_animation)
	_update_animation()

func _playback_changed(active: bool) -> void:
	_active = active
	_update_animation()

func _update_animation() -> void:
	set_process(_active and motion and is_visible_in_tree())
	if not is_processing():
		scale = Vector2.ONE * _skin_scale

func _process(_delta: float) -> void:
	var beat: float = _player.visual_beat()
	var strength := 0.035 if int(beat) % 4 == 0 else 0.019
	var phase := 1.0 - fposmod(beat, 1.0)
	scale = Vector2.ONE * _skin_scale * (1.0 + strength * phase * phase * phase * (1.4 if listening else 1.0))

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
		_toggle()
		accept_event()

func expand() -> void:
	if listening:
		_toggle()

func _toggle() -> void:
	listening = not listening
	tooltip_text = "home.expand" if listening else "home.collapse"
	if _move:
		_move.kill()
	_move = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
	var duration := 0.28 if motion else 0.0
	_move.tween_property(self, "position:y", _base_y + (165 if listening else 0), duration)
	for part in _parts:
		if not listening:
			part.show()
		_move.tween_property(part, "modulate:a", 0.0 if listening else 1.0, duration)
		if listening:
			_move.tween_callback(part.hide).set_delay(duration)
