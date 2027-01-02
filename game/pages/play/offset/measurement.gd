extends Control
## Follow live pulses while the bridge owns the audio output. Adopting a
## result only replaces the global field in the parent panel's draft.

signal back
signal unavailable(reason: String)
signal adopt(ms: int)

const Profile := preload("res://app/shortcuts.gd")
const Ruler := preload("res://pages/play/offset/ruler.gd")
var _keys := PackedInt32Array([KEY_SPACE])
var _raw := false
var _motion := false
@onready var _result_in := preload("res://components/motion/reveal.gd").new(%Result)
var _before := 0
var _running := false
var _stopping := false
var _accept_space_at := 0
var _answer := 0
var _samples := {}

func _ready() -> void:
	$Probe.Pulse.connect(_pulse)
	$Probe.Tapped.connect(_tap)
	$Probe.Completed.connect(_complete)
	%TapPad.tapped.connect($Probe.Tap)
	%Return.pressed.connect(cancel)
	%Back.pressed.connect(cancel)
	%Again.pressed.connect(_start)
	%Use.pressed.connect(_use)

func configure_audio(audio: Node, output: Dictionary, profile: RefCounted, preview: Node) -> void:
	$Probe.Bind(audio, preview, output.mode, output.id, output.hz, output.frames, output.get("play_exclusive", false))
	_keys = PackedInt32Array([KEY_SPACE])
	for count in [4, 7]:
		for key in profile.bound_keys(count):
			if key not in _keys:
				_keys.append(key)

func count_in() -> int:
	return $Probe.CountIn

func beats() -> int:
	return $Probe.Beats

func begin(previous: int, raw: bool, motion: bool) -> void:
	_before = previous
	_raw = raw
	_motion = motion
	show()
	_start()

func _start() -> void:
	if _running:
		return
	_running = true
	_stopping = false
	_samples.clear()
	%Guide.display("offset.listening", [count_in(), beats()])
	%Tempo.text = "%d BPM" % $Probe.Bpm
	%Heading.text = "offset.measure"
	%Phase.text = "offset.get_ready"
	%Hint.display("offset.tap_hint")
	%CountLabel.text = "offset.recorded"
	%Counter.text = "00 / %02d" % beats()
	%Activity.show()
	%Result.hide()
	%TapPad.reset(count_in(), beats(), _motion)
	%Action.text = "offset.preparing"
	%Action.add_theme_font_size_override("font_size", 30)
	%Help.show()
	%Help.text = "offset.input_hint"
	%Use.hide()
	%Back.hide()
	%Again.hide()
	%Return.text = "offset.stop"
	%Return.disabled = false
	%Return.show()
	$Probe.Begin(_keys, _raw)

func _pulse(index: int) -> void:
	if _stopping:
		return
	var beat := index - count_in()
	%TapPad.beat(beat)
	if beat < 0:
		%Action.add_theme_font_size_override("font_size", 84)
		%Action.text = str(-beat)
		return
	if %Action.text != "offset.tap":
		%Action.add_theme_font_size_override("font_size", 44)
		%Action.text = "offset.tap"
		%Phase.text = "offset.follow"
		%Hint.display("offset.play_hint")

func _tap(index: int, error: int) -> void:
	_samples[index] = error
	%Counter.text = "%02d / %02d" % [_samples.size(), beats()]
	%TapPad.hit(index)

func _complete(data: Dictionary, error: String) -> void:
	_running = false
	%Return.disabled = false
	if _stopping or data.is_empty() and error.is_empty():
		back.emit()
		return
	if error in ["offset.muted", "offset.preview"]:
		unavailable.emit(error)
		return
	%Activity.hide()
	# An extra tap just after the final beat must not press the focused button.
	_accept_space_at = Time.get_ticks_msec() + 350
	%Help.hide()
	%Return.hide()
	%Result.show()
	if _motion:
		_result_in.play(0.14, 0.19)
	%Back.show()
	%Again.show()
	%Counter.text = ""
	%CountLabel.text = ""
	%Use.visible = data.get("stable", false)
	%Heading.text = "offset.result"
	%Plot.visible = not _samples.is_empty() and error.is_empty()
	%Suggested.add_theme_font_size_override("font_size", 84 if %Use.visible else 41)
	%Suggested.add_theme_color_override("font_color", Ruler.NEUTRAL)
	if error:
		%Phase.text = "offset.measure"
		%Hint.display("offset.keep")
		%Guide.display("offset.no_change")
		%Suggested.text = "offset.stopped"
		%Summary.display(error)
		%Again.grab_focus()
		return
	%CountLabel.text = "offset.accepted"
	%Counter.text = "%02d / %02d" % [data.kept, beats()]
	%Plot.display(_samples, data, beats())
	if not data.stable:
		%Phase.text = "offset.again"
		%Hint.display("offset.kept", [$Probe.MinimumHits])
		%Guide.display("offset.no_change")
		%Suggested.text = data.issue
		%Summary.display("offset.drift_hint" if data.issue == "offset.drift" else "offset.retry_hint")
		%Again.grab_focus()
		return
	_answer = data.offset
	%Phase.text = "offset.steady"
	%Hint.display("offset.aligned" if not _answer else ("offset.ahead" if _answer < 0 else "offset.behind"))
	%Guide.display("offset.before", [_before])
	%Suggested.text = "%+d ms" % _answer if _answer else "0 ms"
	%Suggested.add_theme_color_override("font_color", Ruler.tone(_answer))
	if data.kept < data.hits:
		%Summary.display("offset.summary", [data.deviation, data.hits - data.kept])
	else:
		%Summary.display("offset.deviation", [data.deviation])
	%Use.grab_focus()

func _use() -> void:
	if not _running and %Use.visible:
		adopt.emit(_answer)

func cancel() -> void:
	if _running:
		_stopping = true
		%Return.disabled = true
		$Probe.Cancel(false)
	else:
		back.emit()

func handle(event: InputEventKey) -> bool:
	if event.keycode == KEY_ESCAPE and not event.echo:
		cancel()
		return true
	if _running:
		if not event.echo and not _stopping:
			$Probe.KeyPress(Profile.physical(event))
		return true
	if event.keycode == KEY_R and not event.echo:
		_start()
		return true
	if event.keycode == KEY_SPACE and (event.echo or Time.get_ticks_msec() < _accept_space_at):
		return true
	return event.keycode not in [KEY_TAB, KEY_ENTER, KEY_KP_ENTER, KEY_LEFT, KEY_RIGHT, KEY_UP, KEY_DOWN, KEY_SPACE]

func _notification(what: int) -> void:
	if _running and what in [NOTIFICATION_APPLICATION_FOCUS_OUT, NOTIFICATION_APPLICATION_PAUSED]:
		$Probe.Cancel(true)
