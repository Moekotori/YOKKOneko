extends Control

signal play_requested
signal library_requested
signal editor_requested(song: Dictionary)
signal downloads_opened(page: Control)

const PREFS := "user://home.cfg"
const PageTurn := preload("res://components/transitions/page_turn.gd")

@export_range(0.4, 1.0) var mascot_size := 0.68
@export_range(0.8, 1.08) var menu_size := 1.0
@export_range(0.0, 1.0) var reveal_seconds := 0.38
@onready var player := $Player
@onready var sheet := $Dialog
@onready var settings := $Settings
@onready var _default_size := mascot_size
var _motion := true
var _activity := preload("res://app/window_activity.gd").new()
var _closing := false
@onready var _menu_motion := preload("res://pages/home/menu_motion.gd").new($Menu, player, [$Mist, $Tools])
var _mascot_fade: Tween
var _config := ConfigFile.new()
var _focusable: Array[Control] = []

func _ready() -> void:
	for section in [$Menu, $Tools, $Player]:
		for control in section.find_children("*", "Button", true, false):
			_focusable.append(control)
	$SaveDelay.timeout.connect(_save)
	$Spectrum.configure(player)
	$Backdrop/Accents.configure(player)
	$Menu/Logo.configure(player)
	sheet.visibility_changed.connect(_focus_sheet)
	settings.visibility_changed.connect(_focus_sheet)
	settings.shortcuts_changed.connect(_show_shortcuts)
	_show_shortcuts()
	_config.load(PREFS)
	$Menu/Play.pressed.connect(_open.bind("select"))
	$Menu/Editor.pressed.connect(_open.bind("editor"))
	$Menu/Download.pressed.connect(_open.bind("download"))
	$Tools/Settings.pressed.connect(_open.bind("options"))
	$Tools/Library.pressed.connect(_open.bind("library"))
	$Player/Pick.pressed.connect(_open.bind("songs"))
	$Tools/Quit.pressed.connect(_open.bind("quit"))
	settings.level_changed.connect(_level)
	settings.level_reset_requested.connect(func(): _level(player.DEFAULT_GAIN, player.muted))
	settings.mute_requested.connect(_mute)
	settings.motion_changed.connect(_set_motion)
	settings.mascot_changed.connect(_set_mascot)
	settings.size_requested.connect(_set_size_preference)
	mascot_size = clampf(_config.get_value("ui", "mascot_size", _default_size), 0.4, 1.0)
	player.playback_changed.connect(_sync_mascot_music)
	$Desk.visible = _config.get_value("ui", "mascot", true)
	sheet.track_selected.connect(player.select)
	sheet.exit_requested.connect(_quit)
	$ExitHold.exit_requested.connect(_quit)
	_set_motion(_config.get_value("ui", "motion", true), false)
	# The player's initial demo track is a placeholder until autoplay picks a song.
	player.cover_changed.connect(_show_cover)
	$Dusk.tone_changed.connect($Desk/Light.illuminate)
	$Desk/Light.bind(player.set_accent)
	PageTurn.prepare(self, _motion)
	_level(_config.get_value("ui", "gain", player.DEFAULT_GAIN), _config.get_value("ui", "muted", false), false)
	if OS.has_feature("mobile"):
		$Tools/Quit.hide()
		$Tools.size.x = $Tools/Settings.offset_right
	resized.connect(layout_home)
	layout_home()
	replay()
	visibility_changed.connect(_return_home)

func _show_cover(cover: Texture2D) -> void:
	$Jacket.texture = cover
	$Dusk.present(cover, _motion and is_visible_in_tree())

func _return_home() -> void:
	if is_visible_in_tree() and not $Menu/Logo.listening:
		_menu_motion.enter(minf(0.22, reveal_seconds))

func drop_shortcuts(path: String) -> bool:
	return settings.drop_shortcuts(path)

func bind_skins(show_skins: Callable) -> void:
	settings.skins_requested.connect(show_skins)

func bind_updates(model: Node) -> void:
	var panel := preload("res://components/update/update.tscn").instantiate()
	add_child(panel)
	move_child(panel, sheet.get_index())
	panel.bind(model)
	visibility_changed.connect(func() -> void:
		if not visible:
			model.PauseTransfer()
	)

func bind_output(output: Node, show_settings: Callable) -> void:
	player.bind_output(output)
	settings.output_requested.connect(show_settings)

func set_output_summary(backend: String, hz: int) -> void:
	settings.set_output_summary(backend, hz)

func layout_home() -> void:
	var inset := Vector2(46,0)
	if OS.has_feature("mobile"):
		var safe := DisplayServer.get_display_safe_area()
		var screen := DisplayServer.screen_get_size()
		var margin := Vector2(safe.position.max(screen - safe.end)) * size / Vector2(screen)
		inset = inset.max(margin + Vector2(16,16))
	var dock_y := size.y - inset.y
	$Tools.position = Vector2(size.x - inset.x - $Tools.size.x + 14, dock_y - $Tools.size.y - 5)
	$Spectrum.position.y = dock_y - $Spectrum.size.y
	$Spectrum.material.set_shader_parameter(&"tool_edge", $Tools.position.x / size.x)
	player.position = Vector2(size.x - inset.x - player.size.x, 32 + inset.y)
	# Canvas items already scale with DPI. Recompose only for changes in aspect.
	var wide := clampf((size.aspect() - 16.0/9.0) / 0.6, 0, 1)
	var zoom := maxf(size.x / 1920, size.y / 1080)
	var art_size := Vector2(1920, 1080) * zoom
	$Backdrop.set_anchors_preset(Control.PRESET_TOP_LEFT)
	$Backdrop.size = art_size
	$Backdrop/Accents.scale = Vector2.ONE * zoom
	$Backdrop.position = (size - art_size) * Vector2(0.5, 0.84)
	var menu_zoom := menu_size * minf(1.12, 1.0 + (zoom - 1.0) * 0.35)
	var center := size * Vector2(0.234 + wide * 0.023, 0.44)
	$Menu.position = (center - Vector2(345, $Menu.size.y * 0.5) * menu_zoom).max(inset + Vector2(0,30))
	$Menu.scale = Vector2.ONE * menu_zoom
	$Desk.position = Vector2(size.x * (0.73 - wide * 0.018), dock_y - 135)
	$Backdrop.pivot_offset = $Desk.position - $Backdrop.position
	_apply_mascot_scale()

func _apply_mascot_scale() -> void:
	var room: float = $Desk.position.y - player.position.y - player.size.y - 24
	var fit := minf(room / 465.0, size.x * 0.46 / 415.0)
	var ratio := remap(mascot_size, 0.4, 1.0, 0.55, 1.0)
	$Desk.scale = Vector2.ONE * fit * ratio

func replay() -> void:
	_menu_motion.enter(reveal_seconds)

func _open(which: String) -> void:
	_play_menu_armed = false
	if which != "options":
		$Menu/Logo.expand()
	if which == "download":
		_open_downloads()
		return
	if which == "editor" and editor_requested.has_connections():
		$ExitHold.cancel()
		editor_requested.emit(player.track)
		return
	if which == "library" and library_requested.has_connections():
		$ExitHold.cancel()
		library_requested.emit()
		return
	if which == "select" and play_requested.has_connections():
		$ExitHold.cancel()
		play_requested.emit()
		return
	if which == "options":
		open_settings()
		return
	sheet.open(which, player.index, _motion)

func open_settings() -> void:
	settings.open(player.gain, player.muted, _motion, $Desk.visible,
		mascot_size, _default_size, player.DEFAULT_GAIN)

func offer_osu() -> void:
	var prompt := preload("res://pages/settings/osu_sync/offer.tscn").instantiate()
	add_child(prompt)
	move_child(prompt, sheet.get_index())
	prompt.connect("configure", func() -> void:
		open_settings()
		settings.open_osu()
	)
	prompt.connect("dismissed", settings.osu_sync.dismiss)
	settings.visibility_changed.connect(prompt.refresh.bind(settings))
	prompt.refresh(settings)

func _open_downloads() -> void:
	$ExitHold.cancel()
	$Desk/Mascot.cancel_interaction()
	var page := preload("res://pages/downloads/downloads.tscn").instantiate()
	page.hide()
	page.process_mode = Node.PROCESS_MODE_PAUSABLE
	process_mode = Node.PROCESS_MODE_DISABLED
	add_child(page)
	page.closed.connect(func(_browse: bool, _identity: String) -> void:
		page.queue_free()
		process_mode = Node.PROCESS_MODE_INHERIT
	)
	downloads_opened.emit(page)
	page.open(_motion)

func _sync_mascot_music(active: bool) -> void:
	$Desk/Mascot.set_music(player.track.bpm if active else 0, player.visual_beat)

func _set_size_preference(factor: float) -> void:
	mascot_size = factor
	_apply_mascot_scale()
	_config.set_value("ui", "mascot_size", factor)
	$SaveDelay.start()

func _set_mascot(enabled: bool) -> void:
	_config.set_value("ui", "mascot", enabled)
	$SaveDelay.start()
	if _mascot_fade:
		_mascot_fade.kill()
	if not _motion or not is_visible_in_tree():
		_finish_mascot(enabled)
		return
	if not $Desk.visible:
		$Desk.modulate.a = 0.0
		$Desk.show()
	_mascot_fade = create_tween().set_trans(Tween.TRANS_SINE)
	_mascot_fade.tween_property($Desk, "modulate:a", float(enabled), 0.13 if enabled else 0.16)
	_mascot_fade.tween_callback(_finish_mascot.bind(enabled))

func _finish_mascot(enabled: bool) -> void:
	$Desk.visible = enabled
	$Desk.modulate.a = 1.0
	_mascot_fade = null

func _focus_sheet() -> void:
	if not settings.visible and _mascot_fade:
		_mascot_fade.custom_step(1.0)
	if sheet.visible or settings.visible:
		$Desk/Mascot.cancel_interaction()
	$ExitHold.cancel()
	for control in _focusable:
		control.focus_mode = Control.FOCUS_NONE if sheet.visible or settings.visible else Control.FOCUS_ALL

func _save() -> void:
	_config.save(PREFS)

func _quit() -> void:
	if _closing:
		return
	_closing = true
	if player.audio is AudioStreamPlayer and (player.audio.playing or player.audio.stream_paused):
		hide()
		player.stop_preview()
		# Leave the mixer time to retire the last Vorbis playback before teardown.
		await get_tree().create_timer(0.08).timeout
	get_tree().quit()

func _exit_tree() -> void:
	if not $SaveDelay.is_stopped():
		_save()

func _set_motion(enabled: bool, save := true) -> void:
	_motion = enabled
	preload("res://components/motion/preference.gd").apply(get_viewport(), enabled)
	if not enabled:
		PageTurn.finish(self)
	if not enabled and _mascot_fade:
		_mascot_fade.custom_step(1.0)
	_menu_motion.enable(enabled)
	_set_ambient_motion()
	$Menu.motion = enabled
	for item in find_children("*", "Button", true, false):
		if item.has_method("_center_pivot"):
			item.motion = enabled
	if save:
		_config.set_value("ui", "motion", enabled)
		$SaveDelay.start()

func _set_ambient_motion() -> void:
	var active := _motion and not _activity.should_pause(settings.tuning.pause_on_focus_loss)
	$Menu/Logo.motion = active
	$Backdrop/Accents.motion = _motion and _activity.accepts_input
	$Spectrum.motion = active
	if $Desk/Mascot.motion != active:
		$Desk/Mascot.motion = active

func _level(gain: float, silent := false, save := true) -> void:
	player.set_level(gain, silent)
	if settings.visible:
		settings.set_level(gain, silent)
	if save:
		_config.set_value("ui", "gain", gain)
		_config.set_value("ui", "muted", silent)
		$SaveDelay.start()

func _mute() -> void:
	if player.gain == 0:
		_level(player.DEFAULT_GAIN)
	else:
		_level(player.gain, not player.muted)

func _notification(what: int) -> void:
	if not is_node_ready():
		return
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		_show_shortcuts()
	elif _activity.update(what):
		_set_ambient_motion()

func _show_shortcuts() -> void:
	var profile = settings.shortcuts
	$Tools/Library.tooltip_text = tr("home.library_hint") % profile.label("library")
	var settings_key: String = profile.label("options")
	$Tools/Settings.tooltip_text = tr("home.settings_hint") % ("Ctrl+O" if settings_key in ["", "Ctrl+O"] else settings_key + " / Ctrl+O")
	$Player/Toggle.tooltip_text = tr("home.play_pause") % profile.caption(profile.values.playback[0])

func menu_preferences() -> Dictionary:
	return {"shortcuts": settings.shortcuts, "gain": player.gain, "muted": player.muted, "motion": _motion,
		"pause_on_focus_loss": settings.tuning.pause_on_focus_loss,
		"set_level": _level, "set_motion": _set_motion, "fullscreen": settings.display.toggle_fullscreen}

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or settings.visible or not event.is_pressed():
		return
	if sheet.visible and (settings.shortcuts.action(event, ["nav_back"]) or
			(event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_XBUTTON1)):
		sheet.hide()
		get_viewport().set_input_as_handled()
		return
	if event is InputEventMouseButton and not sheet.visible and not event.canceled:
		var pointer: String = settings.shortcuts.home_action(event)
		if not pointer:
			return
		if event.button_index == MOUSE_BUTTON_LEFT and get_viewport().gui_get_hovered_control() is BaseButton:
			return
		match pointer:
			"playback": player.toggle()
			"previous": player.previous()
			"next": player.change(1)
			"mute": _mute()
			"volume_up", "volume_down": _level(clampf(player.gain + (0.05 if pointer == "volume_up" else -0.05), 0.0, 1.0))
			_: _open(pointer)
		get_viewport().set_input_as_handled()
		return
	if not event is InputEventKey or sheet.visible:
		return
	var shortcut: String = settings.shortcuts.action(event, ["profile", "download", "mute", "options"])
	if not shortcut:
		shortcut = settings.shortcuts.menu_shortcut(event)
	if shortcut:
		if not event.echo:
			if shortcut == "mute":
				_mute()
			else:
				_open(shortcut)
		get_viewport().set_input_as_handled()
		return
	var volume: String = settings.shortcuts.action(event, ["volume_up", "volume_down"])
	if volume or (event.alt_pressed and event.keycode in [KEY_UP, KEY_DOWN]):
		var up: bool = volume == "volume_up" if volume else event.keycode == KEY_UP
		_level(clampf(player.gain + (0.05 if up else -0.05), 0.0, 1.0))
		get_viewport().set_input_as_handled()
		return
	if settings.shortcuts.settings_shortcut(event):
		get_viewport().set_input_as_handled()
		if not event.echo:
			_open("options")
		return
	var focused := get_viewport().gui_get_focus_owner()
	if focused and not $Menu.is_ancestor_of(focused) and not _focusable.has(focused):
		return
	if focused and not $Menu.is_ancestor_of(focused) and event.keycode in [KEY_ENTER, KEY_KP_ENTER]:
		return
	if event.keycode != KEY_P:
		_play_menu_armed = false
	if $Menu.navigate(event):
		get_viewport().set_input_as_handled()
	elif event.keycode in [KEY_LEFT, KEY_RIGHT] and not event.echo:
		player.change(1 if event.keycode == KEY_RIGHT else -1)
		get_viewport().set_input_as_handled()

var _play_menu_armed := false

func _unhandled_key_input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not event.is_pressed() or event.is_echo():
		return
	if settings.editing_keys or (settings.visible and event.keycode != KEY_F11):
		return
	if event.keycode == KEY_ESCAPE:
		if sheet.visible:
			sheet.hide()
		elif $Menu/Logo.listening:
			$Menu/Logo.expand()
		elif OS.has_feature("android"):
			_open("quit")
		else:
			$ExitHold.arm()
	elif event.keycode == KEY_F11:
		settings.display.toggle_fullscreen()
	elif not sheet.visible:
		var action: String = settings.shortcuts.home_action(event)
		match action:
			"select":
				if event.keycode == KEY_P and not _play_menu_armed:
					_play_menu_armed = true
					if $Menu/Logo.listening:
						$Menu/Logo.expand()
					$Menu/Play.grab_focus()
				else:
					_play_menu_armed = false
					_open("select")
			"playback": player.toggle()
			"previous": player.previous()
			"next": player.change(1)
			"mute": _mute()
			"": pass
			_: _open(action)
		if action:
			get_viewport().set_input_as_handled()
			return
		match event.keycode:
			KEY_SPACE: player.toggle()
			KEY_LEFT: player.change(-1)
			KEY_RIGHT: player.change(1)
			KEY_F, KEY_J:
				if event.get_modifiers_mask() != 0 or not $Desk.is_visible_in_tree():
					return
				if not $Desk/Mascot.handle_ear_key(-1 if event.keycode == KEY_F else 1):
					return
			_: return
	get_viewport().set_input_as_handled()
