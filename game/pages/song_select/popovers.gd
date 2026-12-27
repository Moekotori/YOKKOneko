extends Control

signal open_requested(source: int)
signal sort_changed(order: int)
signal group_changed(kind: int)
signal keys_changed(keys: int)
signal scratch_changed(value: int)
signal format_changed(value: int)
signal star_system_requested(system: int)
signal menu_dim_changed(value: float)
signal volume_changed(gain: float, muted: bool)
signal motion_changed(enabled: bool)
signal view_requested
signal rate_requested(value: float)
signal bpm_requested(source: float, target: float)
signal od_requested(value: float, automatic: bool)
const Visuals := preload("res://app/play_visuals.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const FilterMenu := preload("res://pages/song_select/filter_menu.gd")
const FilterButton := preload("res://pages/song_select/filter_button.gd")
var _visuals := Visuals.new()
var motion := true
var storyboard: bool:
	get: return _visuals.storyboard
var volume := preload("res://app/play_volume.gd").new()
var _current: Control
var _reveal: Tween
var _search: Control

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	for i in $Sources.get_child_count():
		$Sources.get_child(i).pressed.connect(_open.bind(i))
	for choice in $Stars.get_children():
		choice.pressed.connect(_choose_stars.bind(choice.get_meta("system")))
	if not OS.has_feature("windows"):
		$Stars/Etterna.hide()
		$Stars.offset_bottom -= $Stars/Etterna.offset_top - $Stars/Neko.offset_top
	$Scroll/Bpm.requested.connect(bpm_requested.emit)
	$Scroll/Playback.changed.connect(rate_requested.emit)
	$Scroll/Playback.reset_requested.connect(rate_requested.emit.bind(1.0))
	$Scroll/Od.changed.connect(od_requested.emit.bind(false))
	$Scroll/Od.reset_requested.connect(od_requested.emit.bind(0.0, true))
	$Display/Motion.pressed.connect(_motion)
	$Display/Storyboard.pressed.connect(_storyboard)
	$Display/Video.pressed.connect(_video)
	$Display/Artwork.pressed.connect(view_requested.emit)
	$Display/Slider.value_changed.connect(_dim)
	$Display/MenuSlider.max_value = Visuals.MENU_MAX
	$Display/MenuSlider.value_changed.connect(_menu_dim)
	$Sound/Toggle.pressed.connect(mute)
	$Sound/Gain.value_changed.connect(volume.set_percent)
	volume.changed.connect(_volume)
	_show_visuals()
	_configure()

var _dynamic_hint := ""
var _od_label := ""

func anchor_filters(search: Control) -> void:
	_search = search
	_bind_filter($Sort, search.sort_button, sort_changed)
	_bind_filter($Group, search.group_button, group_changed, 2)
	_bind_filter($Keys, search.key_button, keys_changed)
	_bind_filter($Scratch, search.scratch_button, scratch_changed)
	_bind_filter($Format, search.format_button, format_changed)
	search.query.focus_entered.connect(close)
	search.stars.interacted.connect(close)
	search.options_requested.connect(close)

func _bind_filter(menu: FilterMenu, button: FilterButton, changed: Signal, columns := 1) -> void:
	menu.bind(button, columns)
	menu.chosen.connect(_choose_filter.bind(button, changed))
	_search.item_rect_changed.connect(menu.place)

func show_star_system(system: int) -> void:
	for choice in $Stars.get_children():
		choice.active = choice.get_meta("system") == system

func _choose_stars(system: int) -> void:
	close()
	star_system_requested.emit(system)

func bind_keys(profile: RefCounted) -> void:
	_dynamic_hint = tr("select.dynamic") % profile.label("mods")
	if not $Scroll/Playback.slider.editable:
		$Scroll/Playback.set_hint(_dynamic_hint)
	if _od_label and $Scroll/Od.slider.editable:
		$Scroll/Od.set_hint(tr("select.od_hint") % _od_label)
	$Display/Artwork.tooltip_text = tr("select.art") % profile.label("art")
	$Sound/Toggle.tooltip_text = tr("select.volume") % profile.label("mute")

func select_chart(chart: Dictionary) -> void:
	$Scroll/Bpm.select_chart(chart)

func show_rate(data: Dictionary) -> void:
	$Scroll/Bpm.configure(data)
	$Scroll/Playback.limits(data.rate_min, data.rate_max, data.rate_step)
	$Scroll/Playback.display(data.rate, is_equal_approx(data.rate, 1.0),
		_dynamic_hint if data.dynamic else "select.rate_hint", not data.dynamic)

func show_od(data: Dictionary) -> void:
	_od_label = data.label
	var editable: bool = data.get("uses_od", not data.get("fixed_timing", false))
	var hint := tr("select.od_hint") % _od_label if editable else (
		"judge.fixed_timing" if data.get("fixed_timing", false) else "judge.bpm_timing")
	$Scroll/Od.display(data.od, data.automatic, hint, editable)

func settings(preferences: Dictionary) -> void:
	motion = preferences.motion
	volume.sync(preferences.gain, preferences.muted)
	_configure()

func _configure() -> void:
	if not motion:
		_settle()
	$Scroll.motion = motion
	$Display/Motion.active = motion
	$Display/Motion.set_icon("check" if motion else "x")
	_show_volume()

func _show_volume() -> void:
	$Sound/Toggle.set_icon("mute" if volume.muted or volume.gain == 0.0 else "volume")
	$Sound/Gain.set_value_no_signal(volume.gain * 100)
	$Sound/Value.text = "%d%%" % roundi(volume.gain * 100)

func anchor_sources(button: Control) -> void:
	button.item_rect_changed.connect(_place_sources.bind(button))
	_place_sources(button)

func _place_sources(button: Control) -> void:
	$Sources.position.x = roundf(button.get_rect().get_center().x - $Sources.size.x * 0.5)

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
	if panel == $Stars:
		for choice in $Stars.get_children():
			if choice.active:
				choice.grab_focus()
				break
	if motion:
		panel.pivot_offset = Vector2(panel.size.x * 0.5, panel.size.y if which == "Scroll" else 0.0)
		_reveal = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_reveal.tween_property(panel, "scale", Vector2.ONE, 0.2).from(Vector2(0.94, 0.94))
		_reveal.tween_property(panel, "modulate:a", 1.0, 0.17).from(0.0)

func _settle() -> void:
	if _reveal:
		_reveal.kill()
		_reveal = null
	if _current:
		_current.scale = Vector2.ONE
		_current.modulate.a = 1.0

func close() -> void:
	if _current:
		PageTurn.popover(_current, motion)
		_settle()
		_current.hide()
		_current = null
	hide()

func _has_point(point: Vector2) -> bool:
	# Leave the entire strip interactive while a dropdown is open.
	if _current is FilterMenu and _search:
		return not _search.get_global_rect().has_point(point + global_position)
	return Rect2(Vector2.ZERO, size).has_point(point)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed:
		accept_event()
		close()

func _open(i: int) -> void:
	close()
	open_requested.emit(i)

func _choose_filter(value: int, button: FilterButton, changed: Signal) -> void:
	close()
	if value != button.selected:
		changed.emit(value)

func bind_visuals(preferences: Visuals) -> void:
	_visuals = preferences
	_show_visuals()
	menu_dim_changed.emit(_visuals.menu_dim / 100.0)

func _show_visuals() -> void:
	$Display/Storyboard.active = storyboard
	$Display/Storyboard.set_icon("check" if storyboard else "x")
	$Display/Video.active = _visuals.video
	$Display/Video.set_icon("check" if _visuals.video else "x")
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

func _video() -> void:
	_visuals.set_video(not _visuals.video)
	_show_visuals()

func _motion() -> void:
	motion = not motion
	_configure()
	motion_changed.emit(motion)

func _volume(gain: float, muted: bool) -> void:
	_show_volume()
	volume_changed.emit(gain, muted)

func adjust_gain(step: int) -> void:
	volume.set_percent(volume.gain * 100.0 + 5 * step)

func mute() -> void:
	volume.toggle()
