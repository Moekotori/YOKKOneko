extends Control

signal open_requested(source: int)
signal sort_changed(order: int)
signal menu_dim_changed(value: float)
signal volume_changed(gain: float, muted: bool)
signal motion_changed(enabled: bool)
signal view_requested
signal rate_requested(value: float)
signal od_requested(value: float, automatic: bool)
const UI := preload("res://pages/song_select/palette.gd")
const Visuals := preload("res://app/play_visuals.gd")
var _visuals := Visuals.new()
var _order_labels: Array[String] = []
var _order_icons: Array[String] = []
var motion := true
var storyboard: bool:
	get: return _visuals.storyboard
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
	$Scroll/Playback.changed.connect(rate_requested.emit)
	$Scroll/Playback.reset_requested.connect(rate_requested.emit.bind(1.0))
	$Scroll/Od.changed.connect(od_requested.emit.bind(false))
	$Scroll/Od.reset_requested.connect(od_requested.emit.bind(0.0, true))
	$Display/Motion.pressed.connect(_motion)
	$Display/Storyboard.pressed.connect(_storyboard)
	$Display/Artwork.pressed.connect(view_requested.emit)
	$Display/Slider.value_changed.connect(_dim)
	$Display/MenuSlider.max_value = Visuals.MENU_MAX
	$Display/MenuSlider.value_changed.connect(_menu_dim)
	$Sound/Toggle.pressed.connect(mute)
	$Sound/Gain.value_changed.connect(_volume)
	$Sort/Title.active = true
	_show_visuals()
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

func show_rate(data: Dictionary) -> void:
	$Scroll/Playback.limits(data.rate_min, data.rate_max, data.rate_step)
	$Scroll/Playback.display(data.rate, is_equal_approx(data.rate, 1.0),
		_dynamic_hint if data.dynamic else "select.rate_hint", not data.dynamic)

func show_od(data: Dictionary) -> void:
	$Scroll/Od.display(data.od, data.automatic, tr("select.od_hint") % data.label)

func settings(preferences: Dictionary) -> void:
	motion = preferences.motion
	_gain = preferences.gain
	_muted = preferences.muted
	_configure()

func _configure() -> void:
	$Scroll.motion = motion
	$Display/Motion.active = motion
	$Display/Motion.set_icon("check" if motion else "x")
	$Sound/Toggle.set_icon("mute" if _muted or _gain == 0.0 else "volume")
	$Sound/Gain.set_value_no_signal(_gain * 100)
	$Sound/Value.text = "%d%%" % roundi(_gain * 100)

func toggle(which: String) -> void:
	var panel := get_node(which) as Control
	if panel == _current:
		close()
		return
	close()
	if which == "Display":
		_show_visuals()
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

func bind_visuals(preferences: Visuals) -> void:
	_visuals = preferences
	_show_visuals()
	menu_dim_changed.emit(_visuals.menu_dim / 100.0)

func _show_visuals() -> void:
	$Display/Storyboard.active = storyboard
	$Display/Storyboard.set_icon("check" if storyboard else "x")
	$Display/Slider.set_value_no_signal(_visuals.dim)
	$Display/Value.text = "%d%%" % _visuals.dim
	$Display/MenuSlider.set_value_no_signal(_visuals.menu_dim)
	$Display/MenuValue.text = "%d%%" % _visuals.menu_dim

func _dim(value: float) -> void:
	_visuals.set_gameplay(storyboard, roundi(value))
	$Display/Value.text = "%d%%" % _visuals.dim

func _menu_dim(value: float) -> void:
	_visuals.set_menu_dim(roundi(value))
	$Display/MenuValue.text = "%d%%" % _visuals.menu_dim
	menu_dim_changed.emit(_visuals.menu_dim / 100.0)

func _storyboard() -> void:
	_visuals.set_gameplay(not storyboard, _visuals.dim)
	_show_visuals()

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
