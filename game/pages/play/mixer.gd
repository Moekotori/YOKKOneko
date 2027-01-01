extends VBoxContainer
## Master changes reach the shared player live. The other rows edit the round mix.
signal mix_changed(music: int, hits: int)

const Volume := preload("res://app/play_volume.gd")
const Tuning := preload("res://app/play_tuning.gd")
const Channel := preload("res://pages/play/mixer_row.gd")
@export var compact := false
var _volume: Volume
var _tuning: Tuning
var _motion := false

func _ready() -> void:
	if compact:
		add_theme_constant_override("separation", 1)
		for row: Channel in get_children():
			row.use_compact_layout()
	$Master.configure(roundi(Volume.DEFAULT_GAIN * 100), true)
	$Master.mute_requested.connect(func() -> void: _volume.toggle())
	$Master.edited.connect(func(level: int) -> void: _volume.set_percent(level))
	_channel($Music, "music")
	_channel($Hits, "hits")
	_align_titles()

func _channel(row: Channel, key: String) -> void:
	var limits: Array = Tuning.LIMITS[key]
	row.slider.min_value = limits[0]
	row.slider.max_value = limits[1]
	row.configure(limits[2])
	row.mute_requested.connect(func() -> void:
		var restore := _tuning.unmuted_level(key) if _tuning else int(limits[2])
		row.slider.value = 0 if row.slider.value > 0 else restore
	)
	row.edited.connect(_commit.unbind(1))

func display(volume: Volume, tuning: Tuning, motion: bool) -> void:
	if _volume != volume:
		if _volume:
			_volume.changed.disconnect(_master)
		_volume = volume
		_volume.changed.connect(_master)
	_tuning = tuning
	_motion = motion
	_master(volume.gain, volume.muted)
	$Music.display(tuning.value("music") if tuning else Tuning.LIMITS.music[2], false, motion)
	$Hits.display(tuning.value("hits") if tuning else Tuning.LIMITS.hits[2], false, motion)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_align_titles.call_deferred()

func _align_titles() -> void:
	var width := 60.0 if compact else 94.0
	for row: Channel in get_children():
		width = maxf(width, row.title.get_minimum_size().x)
	for row: Channel in get_children():
		row.title.custom_minimum_size.x = width

func set_mute_key(key: String) -> void:
	$Master.set_shortcut(key)

func _master(gain: float, muted: bool) -> void:
	$Master.display(roundi(gain * 100.0), muted, _motion)

func _commit() -> void:
	mix_changed.emit(roundi($Music.slider.value), roundi($Hits.slider.value))
