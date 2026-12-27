extends VBoxContainer
## The master follows the shared player. Music and key sounds are percentages
## of that level, committed once when the user releases a slider.
signal mix_changed(music: int, hits: int)

const Volume := preload("res://app/play_volume.gd")
const Tuning := preload("res://app/play_tuning.gd")
var _volume: Volume
var _dragging := false

func _ready() -> void:
	$Master/Slider.value_changed.connect(_set_master)
	$Master/Mute.pressed.connect(_toggle)
	for row: HBoxContainer in [$Music, $Hits]:
		var key := "music" if row == $Music else "hits"
		var slider: HSlider = row.get_node("Slider")
		slider.min_value = Tuning.LIMITS[key][0]
		slider.max_value = Tuning.LIMITS[key][1]
		var baseline: int = Tuning.LIMITS[key][2]
		row.get_node("Reset").pressed.connect(func() -> void: slider.value = baseline)
		slider.drag_started.connect(func() -> void: _dragging = true)
		slider.drag_ended.connect(_release)
		slider.value_changed.connect(_changed.bind(row))
	hidden.connect(func() -> void:
		if _dragging:
			_release(true)
	)

func display(volume: Volume, tuning: Tuning, motion: bool) -> void:
	_volume = volume
	$Master/Mute.motion = motion
	_refresh_master()
	for row: HBoxContainer in [$Music, $Hits]:
		var key := "music" if row == $Music else "hits"
		var percent := tuning.value(key) if tuning else int(Tuning.LIMITS[key][2])
		row.get_node("Slider").set_value_no_signal(percent)
		_readout(row, percent)

func _toggle() -> void:
	_volume.toggle()
	_refresh_master()

func _set_master(percent: float) -> void:
	_volume.set_percent(percent)
	_refresh_master()

func _refresh_master() -> void:
	var silent := _volume.muted or _volume.gain == 0.0
	var level := roundi(_volume.gain * 100.0)
	$Master/Mute.active = silent
	$Master/Mute.set_icon("mute" if silent else "volume")
	$Master/Slider.set_value_no_signal(level)
	$Master/Slider.modulate.a = 0.5 if silent else 1.0
	$Master/Value.text = "%d%%" % level
	$Master/Value.modulate.a = 0.55 if silent else 1.0

func _readout(row: HBoxContainer, percent: int) -> void:
	row.get_node("Value").text = "%d%%" % percent
	var key := "music" if row == $Music else "hits"
	row.get_node("Reset").disabled = percent == Tuning.LIMITS[key][2]

func _changed(percent: float, row: HBoxContainer) -> void:
	_readout(row, roundi(percent))
	if not _dragging:
		_release(true)

func _release(changed: bool) -> void:
	_dragging = false
	if changed:
		mix_changed.emit(roundi($Music/Slider.value), roundi($Hits/Slider.value))
