extends RefCounted
## One temporary range on the selection player's existing audio stream.
## The transport calls advance only when the previous audio command is complete.
signal wake
signal changed
signal sampled(seconds: float)

var first := 0.0
var last := 0.0
var loop := false
var playing := false
var position := 0.0
var duration := 0.0
var closing := false
var _original := -1.0
var _was_playing := false
var _seek := -1.0

func inherit_position(previous: RefCounted) -> void:
	_original = previous._original
	_was_playing = previous._was_playing

func available() -> bool:
	return not closing and first < minf(last, duration)

func select(start: float, stop: float, keep_playing := false) -> void:
	first = start
	last = stop
	# Marking A while listening keeps the stream running until B.
	if keep_playing and playing and available():
		sampled.emit(position)
		return
	playing = false
	_seek = -1.0
	position = first
	changed.emit()
	sampled.emit(position)
	wake.emit()

func toggle() -> void:
	if not available():
		return
	if position < first or position >= minf(last, duration):
		position = first
		sampled.emit(position)
	playing = not playing
	_seek = position if playing else -1.0
	changed.emit()
	wake.emit()

func cue(seconds: float) -> void:
	# A paused cursor may sit outside the excerpt to extend either edge.
	if seconds < first or seconds >= last or (duration > 0 and seconds >= duration):
		playing = false
		_seek = -1.0
		changed.emit()
	position = seconds
	if playing:
		_seek = seconds
	sampled.emit(position)
	wake.emit()

func finish() -> void:
	closing = true
	playing = _was_playing
	_seek = _original
	wake.emit()

func cancel() -> void:
	closing = true
	playing = false
	changed.emit()

func advance(audio: Node, length: float) -> bool:
	if _original < 0:
		if closing:
			return false
		_original = audio.Position()
		_was_playing = not audio.Paused()
	if duration != length:
		duration = length
		changed.emit()
	if not closing and playing and _seek < 0 and not audio.Paused():
		position = audio.Position()
		if position >= minf(last, length):
			position = first
			playing = loop
			_seek = first if loop else -1.0
			changed.emit()
		sampled.emit(position)
	if not playing and not audio.Paused():
		audio.Toggle()
		return true
	if _seek >= 0:
		var target := _seek
		_seek = -1.0
		audio.Seek(clampf(target / length, 0.0, 1.0))
		return true
	if playing and audio.Paused():
		audio.Toggle()
		return true
	return false
