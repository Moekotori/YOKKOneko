extends Control
## A menu-only preview player. Gameplay timing never reads this node.
signal playback_changed(active: bool)
const DEFAULT_GAIN := 0.55
const TRACKS := [
	{"title": "Blue Signal", "bpm": 128, "stream": preload("res://assets/audio/blue_signal.ogg"),
	"spectrum": preload("res://pages/home/spectrum/blue_signal.tres"),
	"cover": preload("res://assets/home/blue-signal.png")},
	{"title": "Waterfall", "bpm": 108, "stream": preload("res://assets/audio/waterfall.ogg"),
	"spectrum": preload("res://pages/home/spectrum/waterfall.tres"),
	"cover": preload("res://assets/home/waterfall-cute.png")}
]
const PLAY := preload("res://assets/icons/play.svg")
const PAUSE := preload("res://assets/icons/pause.svg")
const ENVELOPES := preload("res://pages/home/envelopes.gd")
var index := 0
var muted := false
var gain := DEFAULT_GAIN
@onready var audio: Node = $Audio
@onready var _previous: Texture2D = $Previous/Icon.texture
@onready var _next: Texture2D = $Next/Icon.texture
@onready var _ink: Color = $Previous/Icon.modulate
@onready var _title_ink: Color = $Pick/Title.get_theme_color("font_color")
@onready var _tempo_ink: Color = $Pick/Tempo.get_theme_color("font_color")
var _play_icon: Texture2D = PLAY
var _pause_icon: Texture2D = PAUSE

func apply_skin(art: Dictionary) -> void:
	_play_icon = art.get("player_play", PLAY)
	_pause_icon = art.get("player_pause", PAUSE)
	$Previous/Icon.texture = art.get("player_previous", _previous)
	$Next/Icon.texture = art.get("player_next", _next)
	$Previous/Icon.modulate = art.get("player_ink", Color.WHITE if art.has("player_previous") else _ink)
	$Next/Icon.modulate = art.get("player_ink", Color.WHITE if art.has("player_next") else _ink)
	$Toggle/Icon.texture = _pause_icon if audio.playing and not audio.stream_paused else _play_icon
	$Toggle/Icon.self_modulate = art.get("player_ink", Color.WHITE)
	$Pick/Title.add_theme_color_override("font_color", art.get("player_title", _title_ink))
	$Pick/Tempo.add_theme_color_override("font_color", art.get("player_artist", _tempo_ink))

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
	$Pick/Title.text = TRACKS[index].title
	$Pick/Tempo.text = "%d BPM" % TRACKS[index].bpm
	$Pick/Art/Cover.texture = TRACKS[index].cover
	$Seek.peaks = ENVELOPES.SAMPLES[index]
	$Seek.progress = 0
	$Seek.tooltip_text = $Seek.time_text(0, audio.stream.get_length())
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
	$Toggle/Icon.texture = _pause_icon if active else _play_icon
	if active:
		$Timer.start()
	else:
		$Timer.stop()

func seek(fraction: float) -> void:
	audio.play(minf(fraction, 0.999) * audio.stream.get_length())
	_sync()
	_progress()

func _progress() -> void:
	var seconds: float = audio.get_playback_position()
	var length: float = audio.stream.get_length()
	if int(seconds) != int($Seek.progress * length):
		$Seek.tooltip_text = $Seek.time_text(seconds, length)
	$Seek.progress = seconds / length

func visual_beat() -> float:
	return visual_seconds() * TRACKS[index].bpm / 60.0

func visual_seconds() -> float:
	return audio.get_playback_position()

func set_level(value: float, silent: bool) -> void:
	gain = value
	muted = silent
	audio.volume_db = -80.0 if muted or gain == 0 else linear_to_db(gain)
