extends Control

signal play_requested
signal library_requested
signal editor_requested(song: Dictionary)
signal online_requested
signal menu_cue(kind: int)

const PREFS := "user://home.cfg"
const SOUND := preload("res://assets/icons/sound.svg")
const MUTE := preload("res://assets/icons/mute.svg")
const FULL := preload("res://assets/icons/screen.svg")
const WINDOW := preload("res://assets/icons/window.svg")

@export_range(0.4, 1.0) var mascot_size := 0.68
@export_range(0.8, 1.08) var menu_size := 1.0
@export_range(0.0, 1.0) var reveal_seconds := 0.38
@onready var player := $Player
@onready var sheet := $Dialog
@onready var settings := $Settings
@onready var _default_size := mascot_size
var _motion := true
var _closing := false
var _reveal: Tween
var _mascot_fade: Tween
var _config := ConfigFile.new()
var _rest_x: Dictionary
var _menu_x := 0.0
var _drawer_amount := 0.0
var _focusable: Array[Control] = []

func _ready() -> void:
	for part in $Menu.get_children():
		_rest_x[part] = part.position.x
	for section in [$Menu, $Tools, $Player]:
		for control in section.find_children("*", "Button", true, false):
			_focusable.append(control)
	$SaveDelay.timeout.connect(_save)
	$Spectrum.configure(player)
	$Menu/Logo.configure(player, [$Menu/Play, $Menu/Editor, $Menu/Online, $Menu/Cursor, $Mist, $Tools])
	sheet.visibility_changed.connect(_focus_sheet)
	sheet.visibility_changed.connect(func() -> void:
		if not sheet.visible:
			menu_cue.emit(1)
	)
	settings.visibility_changed.connect(func() -> void:
		if not settings.visible:
			menu_cue.emit(1)
	)
	settings.visibility_changed.connect(_focus_sheet)
	settings.shortcuts_changed.connect(_show_shortcuts)
	_show_shortcuts()
	settings.backdrop_changed.connect(_fade_menu)
	settings.bind_menu_beat(player.visual_beat)
	_config.load(PREFS)
	$Menu/Play.pressed.connect(_open.bind("select"))
	$Menu/Editor.pressed.connect(_open.bind("editor"))
	$Menu/Online.pressed.connect(_open.bind("online"))
	$Tools/Settings.pressed.connect(_open.bind("options"))
	$Tools/Library.pressed.connect(_open.bind("library"))
	$Player/Pick.pressed.connect(_open.bind("songs"))
	$Tools/Quit.pressed.connect(_open.bind("quit"))
	$Tools/Fullscreen.pressed.connect(_fullscreen)
	$Tools/Volume.pressed.connect(_mute)
	settings.level_changed.connect(_level)
	settings.level_reset_requested.connect(func(): _level(player.DEFAULT_GAIN, player.muted))
	settings.mute_requested.connect(_mute)
	settings.motion_changed.connect(_set_motion)
	settings.mascot_changed.connect(_set_mascot)
	settings.fullscreen_requested.connect(_fullscreen)
	settings.playback_requested.connect(player.toggle)
	settings.song_requested.connect(player.change)
	settings.seek_requested.connect(player.seek)
	settings.size_requested.connect(_set_size_preference)
	player.progress_changed.connect(settings.set_progress)
	mascot_size = clampf(_config.get_value("ui", "mascot_size", _default_size), 0.4, 1.0)
	player.playback_changed.connect(_update_preview)
	$Desk.visible = _config.get_value("ui", "mascot", true)
	sheet.track_selected.connect(player.select)
	sheet.exit_requested.connect(_quit)
	$ExitHold.exit_requested.connect(_quit)
	_set_motion(_config.get_value("ui", "motion", true), false)
	_level(_config.get_value("ui", "gain", player.DEFAULT_GAIN), _config.get_value("ui", "muted", false), false)
	$Tools/Fullscreen.visible = not OS.has_feature("mobile")
	$Tools/Quit.visible = not OS.has_feature("mobile")
	resized.connect(layout_home)
	layout_home()
	replay()

var menu_skin: Dictionary = {}

func apply_menu_skin(art: Dictionary) -> void:
	menu_skin = art
	$Seaside.texture = art.get("background", preload("res://assets/home/seaside.png"))
	$Seaside.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED if art.has("background") else TextureRect.STRETCH_SCALE

func drop_shortcuts(path: String) -> bool:
	return settings.drop_shortcuts(path)

func bind_skins(show_skins: Callable) -> void:
	settings.skins_requested.connect(show_skins)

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
	var dock_y := size.y - 110 - inset.y
	$EdgeLight.offset_top = -177 - inset.y * 2.0
	var tools_width := 212 if OS.has_feature("mobile") else 356
	$Tools.position = Vector2(size.x - inset.x - tools_width + 14, dock_y + 8)
	$Spectrum.offset_right = $Tools.position.x - size.x - 12
	player.position = Vector2(size.x - inset.x - player.size.x, 32 + inset.y)
	# Canvas items already scale with DPI. Recompose only for changes in aspect.
	var wide := clampf((size.aspect() - 16.0/9.0) / 0.6, 0, 1)
	var zoom := maxf(size.x / 1920, size.y / 1080)
	var art_size := Vector2(1920, 1080) * zoom
	$Seaside.set_anchors_preset(Control.PRESET_TOP_LEFT)
	$Seaside.size = art_size
	$Seaside.position = (size - art_size) * Vector2(0.5, 0.84)
	var menu_zoom := menu_size * minf(1.12, 1.0 + (zoom - 1.0) * 0.35)
	var center := size * Vector2(0.234 + wide * 0.023, 0.44)
	$Menu.position = (center - Vector2(345,330) * menu_zoom).max(inset + Vector2(0,30))
	_menu_x = $Menu.position.x
	$Menu.position.x -= _drawer_amount * 64.0
	$Menu.scale = Vector2.ONE * menu_zoom
	$Desk.position = $Seaside.position + art_size * Vector2(0.684 - wide * 0.018, 0.864)
	$Seaside.pivot_offset = $Desk.position - $Seaside.position
	_apply_mascot_scale()
	$Tools/Fullscreen/Icon.texture = WINDOW if _is_full() else FULL
	if settings.visible:
		settings.set_fullscreen(_is_full())

func _apply_mascot_scale() -> void:
	var zoom := maxf(size.x / 1920, size.y / 1080)
	$Desk.scale = Vector2.ONE * minf(minf(size.y / 1080 * 1.13, size.x / 1920 * 1.22), zoom) * 1.57 * mascot_size

func replay() -> void:
	$Menu/Logo.expand()
	if _reveal:
		_reveal.kill()
	_reveal = create_tween().set_parallel()
	for part in [$Menu/Logo, $Menu/Play, $Menu/Editor, $Menu/Online, $Menu/Cursor, player]:
		var delay := 0.0
		if part == $Menu/Play:
			delay = 0.06
		elif part != $Menu/Logo:
			delay = 0.12
		var duration := reveal_seconds if _motion else 0.0
		part.modulate.a = 0.0
		_reveal.tween_property(part, "modulate:a", 1.0, duration).set_delay(delay if duration > 0 else 0.0)
		if part.get_parent() == $Menu:
			var end_x: float = _rest_x[part]
			_reveal.tween_property(part,"position:x",end_x,duration).from(end_x-40).set_delay(delay if duration > 0 else 0.0).set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)

func _open(which: String) -> void:
	$Menu/Logo.expand()
	if which in ["options", "songs", "quit"]:
		menu_cue.emit(0)
	if which == "online" and online_requested.has_connections():
		$ExitHold.cancel()
		online_requested.emit()
		return
	if which == "editor" and editor_requested.has_connections():
		$ExitHold.cancel()
		editor_requested.emit(player.TRACKS[player.index])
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
		settings.open(player.gain, player.muted, _motion, $Desk.visible, _is_full(),
			mascot_size, _default_size, player.DEFAULT_GAIN)
		_update_preview(player.audio.playing and not player.audio.stream_paused)
		return
	sheet.open(which, player.index)

func _update_preview(active: bool) -> void:
	$Desk/Mascot.set_music(player.TRACKS[player.index].bpm if active else 0, player.visual_beat)
	if settings.visible:
		settings.set_track(player.TRACKS[player.index], active, player.ENVELOPES.SAMPLES[player.index],
			player.preview_progress())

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
	if not _motion:
		_finish_mascot(enabled)
		return
	if not $Desk.visible:
		$Desk.modulate.a = 0.0
		$Desk.show()
	$Desk/Mascot.preview_visibility(enabled)
	_mascot_fade = create_tween().set_trans(Tween.TRANS_SINE)
	_mascot_fade.tween_property($Desk, "modulate:a", float(enabled), 0.13 if enabled else 0.16)
	_mascot_fade.tween_callback(_finish_mascot.bind(enabled))

func _finish_mascot(enabled: bool) -> void:
	$Desk.visible = enabled
	$Desk.modulate.a = 1.0
	_mascot_fade = null

func _fade_menu(amount: float) -> void:
	_drawer_amount = amount
	$Menu.position.x = _menu_x - 64.0 * amount
	$Menu.modulate.a = 1.0 - smoothstep(0.0, 0.8, amount)
	$Menu.visible = amount < 1.0
	# Move the horizon toward the player without shifting the desk under the mascot.
	$Seaside.scale = Vector2.ONE * (1.0 + amount * 0.035)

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
	if not enabled and _mascot_fade:
		_mascot_fade.custom_step(1.0)
	$Menu/Logo.motion = enabled
	$Spectrum.motion = enabled
	$Menu.motion = enabled
	$Desk/Mascot.motion = enabled
	for item in find_children("*", "Button", true, false):
		if item.has_method("_center_pivot"):
			item.motion = enabled
	if save:
		_config.set_value("ui", "motion", enabled)
		$SaveDelay.start()

func _level(gain: float, silent := false, save := true) -> void:
	player.set_level(gain, silent)
	if settings.visible:
		settings.set_level(gain, silent)
	$Tools/Volume/Icon.texture = MUTE if silent or gain == 0 else SOUND
	_mute_hint(silent or gain == 0)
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
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_show_shortcuts()

func _show_shortcuts() -> void:
	var profile = settings.shortcuts
	$Menu.bind_keys(profile)
	$Tools/Library.tooltip_text = tr("home.library_hint") % profile.label("library")
	$Tools/Settings.tooltip_text = tr("home.settings_hint") % profile.label("options")
	$Player/Toggle.tooltip_text = tr("home.play_pause") % profile.label("playback")
	_mute_hint(player.muted or player.gain == 0)

func _mute_hint(silent: bool) -> void:
	$Tools/Volume.tooltip_text = tr("home.unmute_hint" if silent else "home.mute_hint") % settings.shortcuts.label("mute")

func menu_preferences() -> Dictionary:
	return {"shortcuts": settings.shortcuts, "gain": player.gain, "muted": player.muted, "motion": _motion,
		"set_level": _level, "set_motion": _set_motion, "fullscreen": _fullscreen}

func _is_full() -> bool:
	return get_window().mode in [Window.MODE_FULLSCREEN, Window.MODE_EXCLUSIVE_FULLSCREEN]

func _fullscreen() -> void:
	get_window().mode = Window.MODE_WINDOWED if _is_full() else Window.MODE_FULLSCREEN
	$Tools/Fullscreen/Icon.texture = WINDOW if _is_full() else FULL
	if settings.visible:
		settings.set_fullscreen(_is_full())
	$Tools/Fullscreen.tooltip_text = "home.window_hint" if _is_full() else "home.fullscreen_hint"

func _input(event: InputEvent) -> void:
	if not (event is InputEventKey and event.pressed) or sheet.visible or settings.visible or not is_visible_in_tree():
		return
	var focused := get_viewport().gui_get_focus_owner()
	if focused and not $Menu.is_ancestor_of(focused) and not _focusable.has(focused):
		return
	if focused and not $Menu.is_ancestor_of(focused) and event.keycode in [KEY_ENTER, KEY_KP_ENTER]:
		return
	if $Menu.navigate(event):
		get_viewport().set_input_as_handled()
	elif event.keycode in [KEY_LEFT, KEY_RIGHT] and not event.echo:
		player.change(1 if event.keycode == KEY_RIGHT else -1)
		get_viewport().set_input_as_handled()

func _unhandled_key_input(event: InputEvent) -> void:
	if not event.is_pressed() or event.is_echo():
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
		_fullscreen()
	elif not sheet.visible:
		var action: String = settings.shortcuts.action(event, settings.shortcuts.HOME)
		match action:
			"playback": player.toggle()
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
				$Desk/Mascot.tap_ear(-1 if event.keycode == KEY_F else 1)
			_: return
	get_viewport().set_input_as_handled()
