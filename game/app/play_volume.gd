extends RefCounted
## One master control shared by song select and pause. The home player applies
## and persists changes through the existing level_changed connection.
signal changed(gain: float, muted: bool)

const DEFAULT_GAIN := 0.55
var gain := DEFAULT_GAIN
var muted := false

func sync(level: float, silent: bool) -> void:
	gain = clampf(level, 0.0, 1.0)
	muted = silent

func set_percent(value: float) -> void:
	sync(value / 100.0, false)
	changed.emit(gain, muted)

func toggle() -> void:
	if gain == 0:
		sync(DEFAULT_GAIN, false)
	else:
		muted = not muted
	changed.emit(gain, muted)
