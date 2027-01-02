extends Control
## A menu-only preview player. Gameplay timing never reads this node.
signal playback_changed(active: bool)
signal cover_changed(cover: Texture2D)
signal level_changed
signal shuffle_requested(step: int)
const DEFAULT_GAIN := preload("res://app/play_volume.gd").DEFAULT_GAIN
const RESTART_AFTER_SECONDS := 5.0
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
var track: Dictionary = TRACKS[0]
var muted := false
var gain := DEFAULT_GAIN
@onready var audio: Node = $Audio
@onready var _transition := preload("res://pages/home/track_motion.gd").new(
	$Pick/Title, $Pick/Tempo, $Pick/Art/Cover, $Pick/Art/PreviousCover, $Toggle/Icon)

func stop_preview() -> void:
	$Timer.stop()
	$Audio.stop()
	$Audio.stream = null
	if audio == $Audio:
		playback_changed.emit(false)

func _exit_tree() -> void:
	stop_preview()

func bind_output(output: Node) -> void:
	audio.finished.disconnect(change.bind(1))
	audio = output
	audio.finished.connect(change.bind(1))
	audio.state_changed.connect(_sync)
	audio.stream = track.stream
	set_level(gain, muted)

func _ready() -> void:
	$Previous.pressed.connect(previous)
	$Next.pressed.connect(change.bind(1))
	$Toggle.pressed.connect(toggle)
	audio.finished.connect(change.bind(1))
	$Seek.seek_requested.connect(seek)
	$Seek.preview_changed.connect(_scrub)
	$Timer.timeout.connect(_progress)
	select(0, false)
	# The app binds its native transport after children are ready.
	_start_standalone.call_deferred()

func _start_standalone() -> void:
	if get_tree().current_scene and audio == $Audio and not audio.playing and is_visible_in_tree():
		shuffle()

func shuffle() -> void:
	select(randi_range(0, TRACKS.size() - 1))

func previous() -> void:
	if audio.get_playback_position() >= RESTART_AFTER_SECONDS:
		seek(0.0)
	else:
		change(-1)

func change(direction: int) -> void:
	if index < 0:
		shuffle_requested.emit(direction)
	else:
		select(posmod(index + direction, TRACKS.size()))

func select(i: int, start := true) -> void:
	index = i
	track = TRACKS[index]
	$Seek.peaks = ENVELOPES.SAMPLES[index]
	_present(start)

func library_track(song: Dictionary, start := false) -> void:
	if song.is_empty():
		shuffle()
		return
	if song.has("file"):
		for i in TRACKS.size():
			if TRACKS[i].stream.resource_path.get_file() == song.file:
				select(i, start)
				return
		shuffle()
		return
	index = -1
	track = song
	$Seek.peaks = song.peaks if not song.peaks.is_empty() else PackedByteArray([24])
	_present(start)

func set_cover(cover: Texture2D) -> void:
	if index < 0:
		_show_cover(cover)

func set_accent(accent: Color) -> void:
	$Toggle/Disc.self_modulate = Color("2543ad").lerp(accent, 0.55)
	$Seek.played_color = accent.lerp(Color.WHITE, 0.22)
	$Seek.queue_redraw()

func _show_cover(cover: Texture2D) -> void:
	_transition.cover(cover if cover else preload("res://assets/home/avatar.png"))
	cover_changed.emit(cover)

func _present(start: bool) -> void:
	$Seek.cancel_scrub()
	audio.stream = track.get("stream")
	if $Pick/Title.text != track.title:
		_transition.change_title()
	$Pick/Title.text = track.title
	$Pick.tooltip_text = track.title if index < 0 else "home.jukebox"
	$Pick/Tempo.text = "%d BPM" % roundi(track.bpm) if track.bpm > 0 else ""
	_show_cover(track.get("cover"))
	$Seek.progress = 0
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
	if audio == $Audio:
		$Audio.reset_spectrum()
	playback_changed.emit(active)
	_transition.playback(PAUSE if active else PLAY)
	_progress()
	if active:
		$Timer.start()
	else:
		$Timer.stop()

func seek(fraction: float) -> void:
	var seconds := minf(fraction, 0.999) * _length()
	if audio == $Audio:
		var paused: bool = audio.stream_paused
		audio.play(seconds)
		audio.stream_paused = paused
		_sync()
	else:
		audio.seek_track(seconds)

func _length() -> float:
	if audio.stream:
		return audio.stream.get_length()
	return 0.0 if audio == $Audio else audio.duration_seconds()

func _progress() -> void:
	var length := _length()
	if length <= 0:
		return
	$Seek.progress = audio.get_playback_position() / length

func _scrub(fraction: float) -> void:
	var length := _length() if fraction >= 0.0 else 0.0
	if length > 0:
		$Seek/Cue.present(fraction, $Seek.time_text(fraction * length, length))
	else:
		$Seek/Cue.hide()

func visual_beat(seconds := visual_seconds()) -> float:
	return seconds * (track.bpm / 60.0 if track.bpm > 0 else 1.0)

func visual_seconds() -> float:
	return audio.get_playback_position()

func spectrum_gain_db() -> float:
	# The preview bus already sees the player's gain. Native PCM is captured before mixing.
	return 0.0 if audio == $Audio else audio.volume_db

func set_level(value: float, silent: bool) -> void:
	gain = value
	muted = silent
	audio.volume_db = -80.0 if muted or gain == 0 else linear_to_db(gain)
	level_changed.emit()
