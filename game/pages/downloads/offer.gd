extends BaseButton

signal inspect(index: int)
signal requested(index: int)
signal source_requested(index: int)
const Style := preload("res://pages/downloads/style.gd")
const UI := preload("res://pages/song_select/palette.gd")
const DifficultyTip := preload("res://pages/downloads/difficulty_tip.tscn")
var _data: Dictionary
var _normal := UI.panel(Style.SURFACE, 12)
var _over := UI.panel(Color("343044"), 12)
var _focus := UI.panel(Color.TRANSPARENT, 13, Style.ACCENT, 2)
var _banner := false
var _website := false
var _browser := false
var _job := ""
var _installed := false
var _busy := false
var _motion := false
var _art: Texture2D
var _touch := OS.has_feature("mobile") or DisplayServer.is_touchscreen_available()
var _fade: Tween
var _revealed := false

func _ready() -> void:
	pressed.connect(func() -> void: inspect.emit(get_index()))
	$Fetch.pressed.connect(_quick_action)
	for control: BaseButton in [self, $Fetch]:
		control.mouse_entered.connect(_reveal)
		control.focus_entered.connect(_reveal)
		# Recheck after the pointer or keyboard focus has crossed into the child.
		control.mouse_exited.connect(_reveal, CONNECT_DEFERRED)
		control.focus_exited.connect(_reveal, CONNECT_DEFERRED)
	_reveal(true)

func _hot() -> bool:
	return not disabled and (is_hovered() or has_focus(true) or $Fetch.is_hovered() or $Fetch.has_focus(true))

func _reveal(immediate := false) -> void:
	queue_redraw()
	$Art.highlight(_hot(), _motion and not immediate)
	var show_action: bool = _touch or $Fetch.active or not _job.is_empty() or _hot()
	if show_action == _revealed and not immediate:
		return
	_revealed = show_action
	$Fetch.mouse_filter = MOUSE_FILTER_STOP if show_action else MOUSE_FILTER_IGNORE
	if _fade:
		_fade.kill()
	var opacity := 1.0 if show_action else 0.0
	if immediate or not _motion:
		$Fetch.modulate.a = opacity
	else:
		_fade = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_fade.tween_property($Fetch, "modulate:a", opacity, 0.12)

func fit(columns: int, height: int, compact: bool) -> void:
	custom_minimum_size.y = height
	var extra := 2 if columns == 2 else 0
	var footer := (31 if compact else 43) if $Stats.visible else 0
	$Art.fit(footer, _banner)
	$Sleeve.offset_bottom = -footer
	$Text.offset_left = 15 if compact else 20
	$Text.offset_bottom = -footer
	$Text.add_theme_constant_override("separation", 0 if compact else 2)
	$Text/Title.add_theme_font_size_override("font_size", (21 if compact else 26) + extra)
	$Text/Artist.add_theme_font_size_override("font_size", (16 if compact else 19) + extra)
	$Text/Meta.fit(compact, 16 + extra)
	$Stats.offset_top = -footer
	$Stats.offset_left = $Text.offset_left
	$Stats.offset_right = -$Text.offset_left
	$Stats.fit(compact, (15 if compact else 16) + extra)
	var radius := 23 if compact else 28
	$Fetch.offset_left = -radius
	$Fetch.offset_right = radius
	$Fetch.offset_top = -radius - footer * 0.5
	$Fetch.offset_bottom = radius - footer * 0.5
	$Fetch.pixels = 22 if compact else 26
	$Fetch.queue_redraw()
	queue_redraw()

func _draw() -> void:
	draw_style_box(_over if _hot() else _normal, Rect2(Vector2.ZERO, size))
	if not $Art.visible and $Stats.visible:
		var y: float = size.y + $Stats.offset_top
		draw_line(Vector2(16, y), Vector2(size.x - 16, y), Color("ffffff12"), 1)
	if _hot():
		_focus.border_color = Style.ACCENT if has_focus(true) else Color(Style.ACCENT, 0.63)
		draw_style_box(_focus, Rect2(Vector2(-2, -2), size + Vector2(4, 4)))

func present(data: Dictionary, motion: bool) -> void:
	_motion = motion
	_data = data
	_banner = data.get("game", "") in ["StepMania", "Etterna", "OsuPacks"]
	$Fetch.motion = motion
	$Text/Title.text = data.title
	$Text/Meta.present(data)
	$Stats.present(data)
	_browser = data.get("browser", false)
	_website = data.file.is_empty() and not _browser and not data.get("pending", false)
	_describe()
	$Sleeve.present(data.title, data.get("tag", ""))
	set_art(data.get("art"), false)
	_job = ""
	_busy = false
	mark_saved(data.installed)
	lock(false)
	show()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and not _data.is_empty():
		$Stats.translate_summary(_data)
		_describe()

func _describe() -> void:
	$Text/Artist.text = Style.artist(_data)
	$Text/Artist.visible = not $Text/Artist.text.is_empty()
	tooltip_text = $Text/Title.text + "\n" + $Text/Artist.text
	var meta: String = $Text/Meta.translate_description()
	if meta:
		tooltip_text += "\n" + meta
	var timing: String = $Stats.timing()
	if timing:
		tooltip_text += "\n" + timing
	accessibility_name = "  ".join([tooltip_text, tr($Stats/Status.text),
		$Stats/Keys.text, $Stats/Summary.text])

func _get_tooltip(at_position: Vector2) -> String:
	if disabled:
		return ""
	if not _data.is_empty() and not _data.maps.is_empty() and $Stats.get_rect().grow(5).has_point(at_position):
		return tr("download.difficulties")
	return tooltip_text

func _make_custom_tooltip(for_text: String) -> Object:
	if for_text != tr("download.difficulties") or _data.is_empty() or _data.maps.is_empty():
		return null
	var tip := DifficultyTip.instantiate()
	tip.present(_data.game, _data.maps)
	return tip

func set_art(texture: Texture2D, animate := true) -> void:
	_art = texture
	$Sleeve.visible = texture == null
	$Text.anchor_right = 0.54 if texture and _banner else 0.63
	$Art.present(texture, _motion and animate)
	queue_redraw()

func art() -> Texture2D:
	return _art

func reset() -> void:
	_data = {}
	_art = null
	$Art.present(null, false)
	$Sleeve.present("", "")
	hide()
	_reveal(true)

func mark_saved(value: bool) -> void:
	_installed = value
	_action()

func show_job(state: String, busy: bool) -> void:
	if state == _job and _busy == busy:
		return
	_job = state
	_busy = busy
	_action()

func _action() -> void:
	var icon := "check" if _installed else ("external" if _website else "download")
	var hint := "download.select" if _installed else ("download.source" if _website else "download.get")
	if _browser and not _installed:
		icon = "external"
		hint = "download.browser_note"
	if _job:
		icon = "clock" if _job == "queued" else "download"
		hint = "download." + _job
	$Fetch.set_icon(icon)
	$Fetch.active_color = Style.MINT if _job == "downloading" else (Style.SECONDARY if _job else Style.ACCENT)
	$Fetch.active = _installed or not _job.is_empty()
	$Fetch.tooltip_text = hint
	$Fetch.accessibility_name = $Fetch.tooltip_text
	lock(disabled)

func lock(busy: bool) -> void:
	disabled = busy
	$Fetch.disabled = busy or not _job.is_empty() or (_busy and _installed)
	_reveal(true)

func _quick_action() -> void:
	if _website and not $Fetch.active:
		source_requested.emit(get_index())
	else:
		requested.emit(get_index())
