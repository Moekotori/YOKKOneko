extends ColorRect

signal level_changed(gain: float)
signal level_reset_requested
signal mute_requested
signal fullscreen_requested
signal motion_changed(active: bool)
signal mascot_changed(active: bool)
signal size_requested(factor: float)
signal song_requested(direction: int)
signal seek_requested(fraction: float)
signal playback_requested
signal output_requested
signal skins_requested

const PLAY := preload("res://assets/icons/play.svg")
const PAUSE := preload("res://assets/icons/pause.svg")
@onready var search: LineEdit = %Search
@onready var sections: VBoxContainer = %Sections
@onready var language: OptionButton = %LanguageChoice
@onready var list := %Scroll
var _default_size: float
var _default_gain: float
var _bpm := 0
var _origin: Control
var _slide: Tween
var _closing := false
var _inset := 0.0

func _ready() -> void:
	for code in Language.OPTIONS:
		language.add_item(Language.OPTIONS[code])
	language.select(Language.OPTIONS.keys().find(Language.preference()))
	language.item_selected.connect(_change_language)
	_translate()
	%Back.pressed.connect(close)
	list.register_reset(%Volume, _reset_volume, 110)
	list.register_reset(%ScaleRow, func(): %ScaleSlider.value = _default_size * 100, 110)
	list.register_reset(%LanguageRow, _restore_language, 304)
	list.register_reset(%Motion, func(): %Motion.button_pressed = true, 112)
	list.register_reset(%Mascot, func(): %Mascot.button_pressed = true, 112)
	list.register_reset(%Mute, mute_requested.emit, 112)
	list.register_reset(%Fullscreen, fullscreen_requested.emit, 202)
	%Motion.toggled.connect(func(enabled: bool): list.changed(%Motion, not enabled))
	%Mascot.toggled.connect(func(enabled: bool): list.changed(%Mascot, not enabled))
	%ScaleSlider.value_changed.connect(_scale_changed)
	%Wave.seek_requested.connect(seek_requested.emit)
	%Previous.pressed.connect(song_requested.emit.bind(-1))
	%Next.pressed.connect(song_requested.emit.bind(1))
	search.text_changed.connect(func(_text): _shortcut())
	%Edited.toggled.connect(func(_edited): _shortcut())
	search.focus_entered.connect(_shortcut)
	search.focus_exited.connect(_shortcut)
	%Gain.value_changed.connect(_volume)
	%Mute.pressed.connect(mute_requested.emit)
	%Motion.toggled.connect(motion_changed.emit)
	%Mascot.toggled.connect(mascot_changed.emit)
	%Fullscreen.pressed.connect(fullscreen_requested.emit)
	%Output.pressed.connect(output_requested.emit)
	%Skins.pressed.connect(skins_requested.emit)
	%Play.pressed.connect(playback_requested.emit)
	if OS.has_feature("mobile"):
		%Back.text = "common.back"
		resized.connect(_safe_area)
		_safe_area()
	if visible:
		open(0.55, false, true, true, false, 0.68, 0.68, 0.55)

func _reset_volume() -> void:
	if level_reset_requested.has_connections():
		level_reset_requested.emit()
	else:
		%Gain.value = _default_gain * 100

func _restore_language() -> void:
	language.select(0)
	_change_language(0)

func _change_language(index: int) -> void:
	if Language.choose(Language.OPTIONS.keys()[index]) != OK:
		language.select(Language.OPTIONS.keys().find(Language.preference()))
		push_warning(tr("settings.save_error"))
	list.changed(%LanguageRow, language.selected != 0)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_translate()

func _translate() -> void:
	var bilingual := TranslationServer.get_locale().get_slice("_", 0) != "en"
	$Drawer/Banner/English.visible = bilingual
	$Drawer/Banner/Title.add_theme_font_size_override("font_size", 59 if bilingual else 42)
	$Drawer/Banner/Title.offset_top = 21 if bilingual else 45
	for section in sections.get_children():
		section.get_node("Heading/Name").visible = bilingual
	if _bpm:
		%Hint.text = tr("settings.track") % _bpm
	if not search.text.is_empty():
		list.refresh()

func _safe_area() -> void:
	var safe := DisplayServer.get_display_safe_area()
	var screen := DisplayServer.screen_get_size()
	var margin := Vector2(safe.position.max(screen - safe.end)) * size / Vector2(screen)
	_inset = margin.x
	$Drawer.position.x = _inset
	$Drawer.offset_top = margin.y
	$Drawer.offset_bottom = -margin.y

func open(gain: float, muted: bool, motion: bool, mascot: bool, fullscreen: bool,
		mascot_size: float, default_size: float, default_gain: float) -> void:
	_default_gain = default_gain
	_default_size = default_size
	%ScaleSlider.set_value_no_signal(round(mascot_size * 100))
	_show_scale(%ScaleSlider.value)
	list.changed(%LanguageRow, language.selected != 0)
	list.changed(%Motion, not motion)
	list.changed(%Mascot, not mascot)
	_origin = get_viewport().gui_get_focus_owner()
	if _origin:
		_origin.release_focus()
	%Motion.sync(motion)
	%Mascot.sync(mascot)
	set_fullscreen(fullscreen)
	set_level(gain, muted)
	_available(%Output, output_requested.has_connections())
	_available(%Skins, skins_requested.has_connections())
	$Drawer/Footer.visible = playback_requested.has_connections()
	_closing = false
	show()
	list.clear()
	_shortcut()
	if not OS.has_feature("mobile"):
		search.grab_focus()
	_transition(true)

func set_output_summary(backend: String, hz: int) -> void:
	%Output/Detail.text = "%s   ·   %d Hz" % [backend, hz]

func _available(button: Button, enabled: bool) -> void:
	button.disabled = not enabled
	if not enabled:
		button.get_node("Detail").text = "settings.unavailable"

func _show_scale(percent: float) -> void:
	%ScaleLevel.text = "%d%%" % percent
	list.changed(%ScaleRow, percent != round(_default_size * 100))

func _scale_changed(percent: float) -> void:
	_show_scale(percent)
	size_requested.emit(percent / 100.0)

func set_level(gain: float, muted: bool) -> void:
	%Gain.set_value_no_signal(round(gain * 100))
	%Level.text = "%d%%" % %Gain.value
	%Mute.sync(muted or gain == 0)
	list.changed(%Mute, muted and gain > 0)
	list.changed(%Volume, %Gain.value != round(_default_gain * 100))

func set_fullscreen(fullscreen: bool) -> void:
	%Fullscreen.sync(fullscreen)
	list.changed(%Fullscreen, fullscreen)

func set_progress(progress: float) -> void:
	if visible:
		%Wave.progress = progress

func set_track(track: Dictionary, active: bool, peaks: PackedByteArray, progress: float) -> void:
	%Wave.peaks = peaks
	set_progress(progress)
	%Cover.texture = track.cover
	%Track.text = track.title
	_bpm = track.bpm
	%Hint.text = tr("settings.track") % _bpm
	%Play.icon = PAUSE if active else PLAY
	%Play.tooltip_text = "settings.pause" if active else "settings.listen"

func _volume(percent: float) -> void:
	set_level(percent / 100.0, false)
	level_changed.emit(percent / 100.0)

func _shortcut() -> void:
	%Search/Shortcut.visible = not OS.has_feature("mobile") and search.text.is_empty() and not search.has_focus()

func close() -> void:
	if not visible or _closing:
		return
	_closing = true
	_transition(false)

func _transition(opening: bool) -> void:
	if _slide:
		_slide.kill()
	var hidden_x: float = -$Drawer.size.x - 40
	var target := _inset if opening else hidden_x
	var alpha := 1.0 if opening else 0.0
	if not %Motion.button_pressed:
		$Drawer.position.x = target
		modulate.a = alpha
		if not opening:
			_finish()
		return
	if opening:
		$Drawer.position.x = hidden_x
		modulate.a = 0
	_slide = create_tween().set_parallel().set_trans(Tween.TRANS_QUART)
	_slide.set_ease(Tween.EASE_OUT if opening else Tween.EASE_IN)
	_slide.tween_property($Drawer, "position:x", target, 0.32 if opening else 0.18)
	_slide.tween_property(self, "modulate:a", alpha, 0.18).set_trans(Tween.TRANS_SINE)
	if not opening:
		_slide.chain().tween_callback(_finish)

func _finish() -> void:
	hide()
	if get_tree().current_scene == self:
		get_tree().quit()
		return
	if is_instance_valid(_origin) and _origin.is_visible_in_tree():
		_origin.grab_focus()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		if not $Drawer.get_rect().has_point(event.position):
			close()
			accept_event()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not event is InputEventKey or not event.pressed:
		return
	if _closing:
		get_viewport().set_input_as_handled()
		return
	if event.keycode == KEY_ESCAPE:
		if not event.echo:
			if search.text.is_empty() and not %Edited.button_pressed:
				close()
			else:
				list.clear()
				_shortcut()
	elif event.ctrl_pressed and event.keycode in [KEY_1, KEY_2, KEY_3]:
		list.navigate(event.keycode - KEY_1)
	elif (event.keycode == KEY_SLASH and not search.has_focus()) or (event.ctrl_pressed and event.keycode == KEY_F):
		search.grab_focus()
		search.select_all()
	elif not search.has_focus() and not event.ctrl_pressed and not event.alt_pressed and event.unicode > 32:
		search.grab_focus()
		return
	else:
		return
	get_viewport().set_input_as_handled()
