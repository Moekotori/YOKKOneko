extends Control

signal open_requested(source: int)
signal sort_changed(order: int)
signal dim_changed(value: float)
signal volume_changed(gain: float, muted: bool)
signal motion_changed(enabled: bool)
signal storyboard_changed(enabled: bool)
signal view_requested
signal rate_requested(value: float)
const PRESETS := [0.75, 1.0, 1.25, 1.5]
const UI := preload("res://pages/song_select/palette.gd")
var _order_labels: Array[String] = []
var _order_icons: Array[String] = []
var motion := true
var storyboard := true
var _gain := 0.55
var _muted := false
var _current: Control
var _reveal: Tween

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for i in $Sources.get_child_count():
		$Sources.get_child(i).pressed.connect(_open.bind(i))
	for i in $Sort.get_child_count():
		var option := $Sort.get_child(i)
		_order_labels.append(option.caption)
		_order_icons.append(option.glyph)
		option.pressed.connect(_sort.bind(i))
	for i in PRESETS.size():
		$Scroll/Rates.get_child(i).pressed.connect(rate_requested.emit.bind(PRESETS[i]))
	show_rate(1.0, false)
	$Display/Motion.pressed.connect(_motion)
	$Display/Storyboard.pressed.connect(_storyboard)
	$Display/Artwork.pressed.connect(view_requested.emit)
	$Display/Slider.value_changed.connect(_dim)
	$Sound/Toggle.pressed.connect(mute)
	$Sound/Gain.value_changed.connect(_volume)
	$Sort/Title.active = true
	_configure()

var _dynamic_hint := ""

func choices(packs: bool, selected: int, preserve_order: bool) -> void:
	for i in $Sort.get_child_count():
		var option := $Sort.get_child(i)
		option.active = i == selected
		var label := "select.source_order" if i == 0 and preserve_order else _order_labels[i]
		option.set_caption(UI.PACK_LABELS[i] if packs else label)
		option.set_icon(UI.PACK_ICONS[i] if packs else _order_icons[i])

func bind_keys(profile: RefCounted) -> void:
	_dynamic_hint = tr("select.dynamic") % profile.label("mods")
	$Display/Artwork.tooltip_text = tr("select.art") % profile.label("art")
	$Sound/Toggle.tooltip_text = tr("select.volume") % profile.label("mute")
	$Scroll/SpeedLabel.text = tr("select.scroll") % [profile.label("slower"), profile.label("faster")]

func show_rate(rate: float, dynamic: bool) -> void:
	for i in PRESETS.size():
		var button := $Scroll/Rates.get_child(i)
		button.disabled = dynamic
		button.active = not dynamic and is_equal_approx(PRESETS[i], rate)
		button.tooltip_text = _dynamic_hint if dynamic else "select.rate_hint"

func preview_only() -> void:
	$Scroll/Speed.hide()
	$Scroll/SpeedLabel.hide()
	$Scroll.offset_top = -194.0

func settings(preferences: Dictionary) -> void:
	motion = preferences.motion
	_gain = preferences.gain
	_muted = preferences.muted
	_configure()

func _configure() -> void:
	$Display/Storyboard.active = storyboard
	$Display/Storyboard.set_icon("check" if storyboard else "x")
	$Display/Motion.active = motion
	$Display/Motion.set_icon("check" if motion else "x")
	$Display/Value.text = "%d%%" % int($Display/Slider.value)
	$Sound/Toggle.set_icon("mute" if _muted or _gain == 0.0 else "volume")
	$Sound/Gain.set_value_no_signal(_gain * 100)
	$Sound/Value.text = "%d%%" % roundi(_gain * 100)

func toggle(which: String) -> void:
	var panel := get_node(which) as Control
	if panel == _current:
		close()
		return
	close()
	show()
	_current = panel
	panel.show()
	if motion:
		panel.pivot_offset = Vector2(panel.size.x * 0.5, panel.size.y if which == "Scroll" else 0.0)
		_reveal = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_reveal.tween_property(panel, "scale", Vector2.ONE, 0.2).from(Vector2(0.94, 0.94))
		_reveal.tween_property(panel, "modulate:a", 1.0, 0.17).from(0.0)

func close() -> void:
	if _reveal:
		_reveal.kill()
	if _current:
		_current.scale = Vector2.ONE
		_current.modulate.a = 1.0
		_current.hide()
		_current = null
	hide()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed:
		accept_event()
		close()

func _open(i: int) -> void:
	close()
	open_requested.emit(i)

func _sort(i: int) -> void:
	close()
	for button in $Sort.get_children():
		button.active = button.get_index() == i
	sort_changed.emit(i)

func _dim(value: float) -> void:
	$Display/Value.text = "%d%%" % int(value)
	dim_changed.emit(value / 100)

func background_dim() -> float:
	return $Display/Slider.value / 100.0

func set_visuals(enabled: bool, dim: float) -> void:
	storyboard = enabled
	$Display/Slider.value = dim * 100.0
	_configure()

func _storyboard() -> void:
	storyboard = not storyboard
	_configure()
	storyboard_changed.emit(storyboard)

func _motion() -> void:
	motion = not motion
	_configure()
	motion_changed.emit(motion)

func _volume(value: float) -> void:
	_gain = value / 100
	_muted = false
	_configure()
	volume_changed.emit(_gain, _muted)

func mute() -> void:
	if _gain == 0.0:
		_gain = 0.55
		_muted = false
	else:
		_muted = not _muted
	_configure()
	volume_changed.emit(_gain, _muted)
