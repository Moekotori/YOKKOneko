extends VBoxContainer
## Dragging only moves the proposed playhead. A single confirmation rebuilds the round.

signal trace_changed(enabled: bool)
signal offsets_changed(enabled: bool)
signal selected(position_ms: int, speed: float)
const UI := preload("res://pages/song_select/palette.gd")
var _start: int
var _speed: float

func _ready() -> void:
	%Trace.toggled.connect(trace_changed.emit)
	%Offsets.toggled.connect(offsets_changed.emit)
	%Seek.value_changed.connect(_display)
	%Back.pressed.connect(_step.bind(-10000))
	%Forward.pressed.connect(_step.bind(10000))
	%Play.pressed.connect(func() -> void: selected.emit(target() if moved() else -1, _speed))

func present(position: Dictionary) -> void:
	$Study.visible = not position.get("automatic", false)
	%Trace.set_pressed_no_signal(position.get("trace", true))
	%Offsets.visible = position.get("has_offsets", false)
	%Offsets.set_pressed_no_signal(position.get("show_offsets", true))
	_speed = position.speed
	%Seek.max_value = maxi(1, position.end)
	_start = clampi(roundi(position.at), 0, int(%Seek.max_value))
	%Seek.value = _start
	%Seek.show_inputs(position.get("replay_density", PackedByteArray()), _start)
	_display(_start)

func target() -> int:
	return int(%Seek.value)

func moved() -> bool:
	return target() != _start

func _display(value: float) -> void:
	%Time.text = "%s.%03d   /   %s.%03d" % [
		UI.clock(value / 1000.0), int(value) % 1000,
		UI.clock(%Seek.max_value / 1000.0), int(%Seek.max_value) % 1000]
	%Back.disabled = value <= 0
	%Forward.disabled = value >= %Seek.max_value
	%Play.text = "replays.resume_here" if moved() else "play.resume"

func _step(change: int) -> void:
	%Seek.value += change
