extends TextureRect
## Menu-only beat response. Derive phase from playback, including after a seek.
signal listening_changed

var listening := false
var motion := true:
	set(value):
		motion = value
		_update_animation()
var _player: Control
var _active := false

func _ready() -> void:
	_update_animation()

func configure(player: Control) -> void:
	_player = player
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
		scale = Vector2.ONE

func _process(_delta: float) -> void:
	var beat: float = _player.visual_beat()
	var strength := 0.035 if int(beat) % 4 == 0 else 0.019
	var phase := fposmod(beat, 1.0)
	var release := 1.0 - smoothstep(0.09, 0.79, phase)
	var pulse := smoothstep(0.0, 0.09, phase) * release * release
	scale = Vector2.ONE * (1.0 + strength * pulse * (1.4 if listening else 1.0))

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
	listening_changed.emit()
