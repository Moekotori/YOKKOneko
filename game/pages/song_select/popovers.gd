extends Control

signal open_requested(source: int)
signal sort_changed(order: int)
signal group_changed(kind: int)
signal keys_changed(keys: int)
signal scratch_changed(value: int)
signal format_changed(value: int)
signal chart_filter_changed(field: String, state: int)
signal star_system_requested(system: int)
signal menu_dim_changed(value: float)
signal volume_changed(gain: float, muted: bool)
signal motion_changed(enabled: bool)
signal view_requested
signal rate_requested(value: float)
signal bpm_requested(source: float, target: float)
signal od_requested(value: float, automatic: bool)
const Visuals := preload("res://app/play_visuals.gd")
const Tuning := preload("res://app/play_tuning.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const FilterMenu := preload("res://pages/song_select/filter_menu.gd")
const FilterButton := preload("res://pages/song_select/filter_button.gd")
const SpeedKeys := preload("res://pages/song_select/speed_keys.gd")
@onready var display := $Display
@onready var score_menu := $ScoreMenu
@onready var preplay := $Preplay
var motion := true
var storyboard: bool:
	get: return display.visuals.storyboard
var volume := preload("res://app/play_volume.gd").new()
var tuning: Tuning
@onready var mixer := $Sound/Padding/Rows/Mixer
@onready var quick_output := $Sound/Padding/Rows/QuickOutput
var _current: Control
var _reveal: Tween
var _search: Control

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	preplay.finished.connect(hide.unbind(1))
	score_menu.dismissed.connect(close)
	resized.connect(close_score_menu)
	$Sound.minimum_size_changed.connect(func() -> void: $Sound.size.y = 0)
	for i in $Sources.get_child_count():
		$Sources.get_child(i).pressed.connect(_open.bind(i))
	for choice: Button in $Stars/Rows.get_children():
		FilterMenu.style_row(choice)
		# Only the persisted rating system changes the selection, including after a failed save.
		choice.toggled.connect(func(value: bool) -> void: choice.set_pressed_no_signal(not value))
		choice.pressed.connect(_choose_stars.bind(choice.get_meta("system")))
	if not OS.has_feature("windows"):
		$Stars/Rows/Etterna.hide()
	$Scroll/Bpm.requested.connect(bpm_requested.emit)
	$Scroll/Playback.changed.connect(rate_requested.emit)
	$Scroll/Playback.reset_requested.connect(rate_requested.emit.bind(1.0))
	$Scroll/Od.changed.connect(od_requested.emit.bind(false))
	$Scroll/Od.reset_requested.connect(od_requested.emit.bind(0.0, true))
	display.motion_requested.connect(_motion)
	display.view_requested.connect(view_requested.emit)
	display.menu_dim_changed.connect(menu_dim_changed.emit)
	volume.changed.connect(volume_changed.emit)
	_configure()

var _dynamic_hint := ""
var _od_label := ""

func anchor_filters(search: Control) -> void:
	_search = search
	_bind_filter($Sort, search.sort_button, sort_changed)
	_bind_filter($Group, search.group_button, group_changed)
	_bind_filter($Keys, search.key_button, keys_changed)
	_bind_filter($Scratch, search.scratch_button, scratch_changed)
	_bind_filter($Format, search.format_button, format_changed)
	$Filters.bind(search.filter_button)
	$Filters.changed.connect(chart_filter_changed.emit)
	search.item_rect_changed.connect($Filters.place)
	search.query.focus_entered.connect(close)
	search.stars.interacted.connect(close)
	search.options_requested.connect(close)

func show_chart_filters(flags: Dictionary) -> void:
	$Filters.present(flags)

func _bind_filter(menu: FilterMenu, button: FilterButton, changed: Signal) -> void:
	menu.bind(button)
	menu.chosen.connect(_choose_filter.bind(button, changed))
	_search.item_rect_changed.connect(menu.place)

func show_star_system(system: int) -> void:
	for choice: Button in $Stars/Rows.get_children():
		choice.set_pressed_no_signal(choice.get_meta("system") == system)

func _choose_stars(system: int) -> void:
	close()
	star_system_requested.emit(system)

func bind_keys(profile: RefCounted) -> void:
	_dynamic_hint = tr("select.dynamic") % profile.label("mods")
	if not $Scroll/Playback.slider.editable:
		$Scroll/Playback.set_hint(_dynamic_hint)
	if _od_label and $Scroll/Od.slider.editable:
		$Scroll/Od.set_hint(tr("select.od_hint") % _od_label)
	display.set_art_key(profile.label("art"))
	mixer.set_mute_key(profile.label("mute"))

func select_chart(chart: Dictionary) -> void:
	preplay.select_chart(chart)
	$Scroll/Bpm.select_chart(chart)

func handle_speed_key(event: InputEventKey, profile: RefCounted) -> bool:
	if not $Scroll.is_visible_in_tree() or get_viewport().gui_get_focus_owner() is LineEdit:
		return false
	var action := SpeedKeys.resolve(event, profile)
	match action:
		"slower", "faster": $Scroll/Speed.nudged.emit(1 if action == "faster" else -1)
		"rate_down", "rate_up": $Scroll/Playback.nudge(1 if action == "rate_up" else -1)
		"od_down", "od_up": $Scroll/Od.nudge(1 if action == "od_up" else -1)
		"bpm_down", "bpm_up": $Scroll/Bpm.nudge(1 if action == "bpm_up" else -1)
		_: return false
	return true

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
	display.set_motion(motion)
	if sound_open():
		refresh_mixer()

func sound_open() -> bool:
	return _current == $Sound

func refresh_mixer() -> void:
	mixer.display(volume, tuning, motion)

func show_library_return(available: bool) -> void:
	$Sources/BuiltIn.set_caption("select.return_library" if available else "select.demos")
	$Sources/BuiltIn.set_icon("back" if available else "disc")

func anchor_sources(button: Control) -> void:
	button.item_rect_changed.connect(_place_sources.bind(button))
	_place_sources(button)

func _place_sources(button: Control) -> void:
	$Sources.position.x = maxf(12, roundf(button.get_rect().get_center().x - $Sources.size.x * 0.5))

func offer_options(chart: Dictionary) -> bool:
	if not tuning or not tuning.value("preplay_prompt"):
		return false
	close()
	preplay.offer(chart, motion)
	show()
	return true

func show_score_menu(row: Dictionary, index: int, catalog: Node, point: Vector2) -> void:
	if visible:
		return
	score_menu.prepare(row, index, catalog, point, tuning)
	toggle("ScoreMenu")

func close_score_menu() -> void:
	if _current == score_menu:
		close()

func toggle(which: String) -> void:
	if preplay.visible:
		return
	var panel := get_node(which) as Control
	if panel == _current:
		close()
		return
	close()
	if which == "Display":
		display.refresh()
	elif which == "Sound":
		refresh_mixer()
	show()
	_current = panel
	panel.show()
	if panel == $Stars:
		for choice: Button in $Stars/Rows.get_children():
			if choice.button_pressed:
				choice.grab_focus(true)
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
	# Opening a nested settings page dismisses transient menus only.
	if preplay.visible:
		return
	if _current:
		PageTurn.popover(_current, motion)
		_settle()
		_current.hide()
		_current = null
	hide()

func _has_point(point: Vector2) -> bool:
	# Leave the entire strip interactive while a dropdown is open.
	if (_current is FilterMenu or _current == $Filters) and _search:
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
	display.visuals = preferences
	display.refresh()
	menu_dim_changed.emit(preferences.menu_dim / 100.0)

func _motion() -> void:
	motion = not motion
	_configure()
	motion_changed.emit(motion)

func adjust_gain(step: int) -> void:
	volume.set_percent(volume.gain * 100.0 + 5 * step)

func mute() -> void:
	volume.toggle()
