extends Control
## A menu-only preview player. Gameplay timing never reads this node.
signal playback_changed(active: bool)
signal progress_changed(fraction: float)
const DEFAULT_GAIN := 0.55
const TRACKS := [
	{"title": "Blue Signal", "bpm": 128, "stream": preload("res://assets/audio/blue_signal.ogg"),
	"cover": preload("res://assets/home/blue-signal.png")},
	{"title": "Waterfall", "bpm": 108, "stream": preload("res://assets/audio/waterfall.ogg"),
	"cover": preload("res://assets/home/waterfall-cute.png")}
]
const PLAY := preload("res://assets/icons/play.svg")
const PAUSE := preload("res://assets/icons/pause.svg")
const ENVELOPES := preload("res://pages/home/envelopes.gd")
var index := 0
var muted := false
var gain := DEFAULT_GAIN
@onready var audio: Node = $Audio

func stop_preview() -> void:
	$Timer.stop()
	$Audio.stop()
	$Audio.stream = null

func _exit_tree() -> void:
	stop_preview()

func bind_output(output: Node) -> void:
	audio.finished.disconnect(change.bind(1))
	audio = output
	audio.finished.connect(change.bind(1))
	audio.state_changed.connect(_sync)
	audio.stream = TRACKS[index].stream
	set_level(gain, muted)

func _ready() -> void:
	$Previous.pressed.connect(change.bind(-1))
	$Next.pressed.connect(change.bind(1))
	$Toggle.pressed.connect(toggle)
	audio.finished.connect(change.bind(1))
	$Seek.seek_requested.connect(seek)
	$Timer.timeout.connect(_progress)
	select(0, false)

func change(direction: int) -> void:
	select(posmod(index + direction, TRACKS.size()), true)

func select(i: int, start := true) -> void:
	index = i
	audio.stream = TRACKS[index].stream
	$Pick.tooltip_text = "%s  ·  %d BPM" % [TRACKS[index].title, TRACKS[index].bpm]
	$Art/Cover.texture = TRACKS[index].cover
	$Seek.peaks = ENVELOPES.SAMPLES[index]
	$Seek.progress = 0
	$Seek.tooltip_text = "0:00 / " + _timestamp(audio.stream.get_length())
	if start:
		audio.play()
	_sync()

func toggle() -> void:
	if audio.stream_paused:
		audio.stream_paused = false
	elif audio.playing:
		audio.stream_paused = true
	else:
		audio.play()
	_sync()

func _sync() -> void:
	var active: bool = audio.playing and not audio.stream_paused
	playback_changed.emit(active)
	$Toggle/Icon.texture = PAUSE if active else PLAY
	if active:
		$Timer.start()
	else:
		$Timer.stop()

func seek(fraction: float) -> void:
	audio.play(minf(fraction, 0.999) * audio.stream.get_length())
	_sync()
	_progress()

func _timestamp(seconds: float) -> String:
	return "%d:%02d" % [floori(seconds / 60), int(seconds) % 60]

func _progress() -> void:
	var seconds: float = audio.get_playback_position()
	var length: float = audio.stream.get_length()
	if int(seconds) != int($Seek.progress * length):
		$Seek.tooltip_text = _timestamp(seconds) + " / " + _timestamp(length)
	$Seek.progress = seconds / length
	progress_changed.emit($Seek.progress)

func preview_progress() -> float:
	return $Seek.progress

func visual_beat() -> float:
	return audio.get_playback_position() * TRACKS[index].bpm / 60.0

func set_level(value: float, silent: bool) -> void:
	gain = value
	muted = silent
	audio.volume_db = -80.0 if muted or gain == 0 else linear_to_db(gain)
