extends Control

signal like_requested
signal credit_requested(field: String, value: String)
signal score_requested(score: Dictionary)
signal score_menu_requested(score: Dictionary, point: Vector2)
signal score_menu_invalidated
signal watch_requested(path: String)
signal overview_requested
signal match_rate_requested(rate: float)
const UI := preload("res://pages/song_select/palette.gd")
@onready var start_pos := $StartPos
var _restore_preview := false
var _covered := false
var _level: Dictionary
var _rate := 1.0
var _scroll: Node
var _reveal: Tween
var _id := -1
var _heart: Tween
var _burst := 1.0:
	set(value):
		_burst = value
		$Info.queue_redraw()

func _ready() -> void:
	$Scores.score_requested.connect(score_requested.emit)
	$Scores.menu_requested.connect(score_menu_requested.emit)
	$Scores.menu_invalidated.connect(score_menu_invalidated.emit)
	$Scores.watch_requested.connect(watch_requested.emit)
	$Info.draw.connect(_metadata)
	$Info/Credits.filter_requested.connect(credit_requested.emit)
	$Info/Love.pressed.connect(like_requested.emit)
	var match_button: Button = $Info/MatchRate
	match_button.add_theme_stylebox_override("normal", UI.panel(Color("111b30e8"), 13, Color("85e2d899")))
	match_button.add_theme_stylebox_override("hover", UI.panel(Color("203754"), 13, Color("85e2d8")))
	match_button.add_theme_stylebox_override("disabled", UI.panel(Color("152235e0"), 13))
	match_button.add_theme_color_override("font_disabled_color", UI.LIGHT)
	$Info/MatchRate.pressed.connect(func() -> void: match_rate_requested.emit(_level.matched_rate))
	$Info/Pattern.expansion_changed.connect(_cover)
	$Scores/Keys.resized.connect(_layout_shelf)
	$Scores/Keys.visibility_changed.connect(_layout_shelf)
	start_pos.expanded.connect(_expand_shelf)
	$Scores/Keys/Heading.toggled.connect(func(folded: bool) -> void:
		if not folded:
			start_pos.collapse()
	)
	$Scores/Keys.toggled.connect(_zoom_preview)
	$Scores/Keys/Heading/Overview.pressed.connect(overview_requested.emit)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_match_rate()

func _match_rate() -> void:
	var target: float = _level.get("matched_rate", 0)
	$Info/MatchRate.visible = target > 0
	if target > 0:
		$Info/MatchRate.disabled = absf(target - _rate) < 1e-8
		$Info/MatchRate.text = tr("ranges.match") % String.num(target, 8)

func bind_rankings(read_page: Callable) -> void:
	$Scores.read_rankings = read_page

func refresh_rankings() -> void:
	if visible:
		$Scores.refresh_rankings()

func _cover(progress: float) -> void:
	_covered = progress > 0
	$Scores.cover(progress)
	_layout_shelf()

func _expand_shelf(open: bool) -> void:
	var heading := $Scores/Keys/Heading
	if open:
		_restore_preview = not heading.button_pressed
		heading.button_pressed = true
	elif _restore_preview:
		heading.button_pressed = false
	_layout_shelf()

func _layout_shelf() -> void:
	var preview: bool = $Scores/Keys.visible
	start_pos.visible = not _covered and not $Scores/Keys.button_pressed
	start_pos.position.y = 250.0 + ($Scores/Keys.size.y + 12.0 if preview else 0.0)
	start_pos.size.x = $Scores/Keys.size.x if preview else $Scores.size.x - 16.0
	$Scores.position.y = 250.0 if preview else 308.0
	if not _covered:
		$Scores.visible = preview or not start_pos.is_expanded()
	elif not preview and start_pos.is_expanded():
		$Scores.hide()

func _zoom_preview(expanded: bool) -> void:
	if expanded:
		start_pos.collapse()
	_layout_shelf()
	$Info.visible = not expanded
	$Scores.zoom_preview(expanded)

func score_order() -> String:
	return $Scores.current_order()

func sort_scores(recent: bool) -> void:
	$Scores.sort_scores(recent)

func set_avatar(texture: Texture2D) -> void:
	$Scores.set_avatar(texture)

func set_player_name(value: String) -> void:
	$Scores.set_player_name(value)

func scroll_scores(at: Vector2, step: int) -> bool:
	if start_pos.scroll(at, step):
		return true
	if not visible or not $Scores.visible or $Scores/Keys.visible or $Scores.mouse_behavior_recursive == MOUSE_BEHAVIOR_DISABLED \
			or not $Scores.get_global_rect().has_point(at):
		return false
	$Scores.scroll(step)
	return true

func bind_keys(profile: RefCounted) -> void:
	start_pos.shortcut = profile.label("startpos")
	$Info/Love.tooltip_text = tr("select.like") % profile.label("like")

func enable_motion(enabled: bool) -> void:
	$Scores.enable_motion(enabled)
	$Info/Pattern.motion = enabled

func bind_scroll(scroll: Node) -> void:
	_scroll = scroll
	_scroll.speed_changed.connect(_update_scroll)
	_update_scroll()

func _update_scroll() -> void:
	if _scroll:
		$Scores/Keys.set_scroll(_scroll.chart_window_ms(_rate), _scroll.is_upscroll())

func configure_practice(field: Control) -> void:
	if _scroll:
		field.window_ms = _scroll.chart_window_ms(_rate)
		field.upscroll = _scroll.is_upscroll()

func enable_preview(enabled: bool) -> void:
	$Scores/Keys.has_audio = enabled

func bind_preview(player: Control) -> void:
	player.pattern_loaded.connect(load_pattern)
	player.skills_invalidated.connect(func() -> void: $Info/Pattern.invalidate(_level.get("keys", 0)))
	player.bind_timeline($Scores/Keys)

func load_pattern(lanes: Array, projection: RefCounted = null) -> void:
	$Scores/Keys.load_pattern(lanes, projection)

func update_stars(data: Dictionary) -> void:
	_level = data
	_match_rate()
	$Info/Credits.present(data, $Info/MatchRate.visible)
	$Info/Stats.present(data, _rate)

func set_judgement(data: Dictionary) -> void:
	$Info/Stats.set_judgement(data)

func show_skills(profile: Dictionary) -> void:
	$Info/Pattern.present(profile)

func collapse_panel() -> bool:
	if $Scores/Keys.button_pressed:
		$Scores/Keys.button_pressed = false
		return true
	if not $Info/Pattern.button_pressed or $Info/Pattern.disabled:
		return false
	$Info/Pattern.button_pressed = false
	return true

func tick(seconds: float) -> void:
	if $Scores.visible:
		$Scores/Keys.tick(seconds)

func clear() -> void:
	hide()
	_id = -1
	_level = {}
	start_pos.present(null, {})
	$Scores.clear()

func liked(value: bool, animate := false) -> void:
	var button := $Info/Love
	button.active = value
	button.set_icon("like" if value else "heart")
	if _heart:
		_heart.kill()
	_burst = 1.0
	button.scale = Vector2.ONE
	if animate:
		button.pivot_offset = button.size / 2
		_heart = create_tween().set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
		_heart.tween_property(button, "scale", Vector2.ONE, 0.31).from(Vector2.ONE * 0.62)
		if value:
			_heart.parallel().tween_property(self, "_burst", 1.0, 0.48).from(0.0).set_trans(Tween.TRANS_QUAD)

func present(catalog: Node, group: Dictionary, data: Dictionary, rate: float, motion: bool) -> void:
	visible = not data.is_empty()
	if not visible:
		return
	var entering := _id < 0
	var fresh: bool = _id != group.id
	_id = group.id
	_level = data
	_rate = rate
	_match_rate()
	$Info/Credits.present(data, $Info/MatchRate.visible)
	$Info/Stats.present(data, rate)
	_update_scroll()
	var title: Label = $Info/Title
	if title.text != data.title or fresh:
		title.text = data.title
		_fit_title(title)
	title.tooltip_text = "%s · %s" % [data.title, data.format] if data.has("format") else data.title
	liked(group.liked)
	$Info.queue_redraw()
	start_pos.present(catalog, data)
	$Scores.present(catalog, data, motion)
	_layout_shelf()
	if not motion:
		if _reveal:
			_reveal.kill()
		$Info.position.x = 0.0
		$Info.modulate.a = 1.0
	elif fresh and not (_reveal and _reveal.is_running()):
		# Repeated keys replace the text in flight without flashing the panel again.
		$Info.position.x = -32.0 if entering else -22.0
		$Info.modulate.a = 0.15 if entering else 0.48
		_reveal = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_reveal.tween_property($Info, "position:x", 0.0, 0.31 if entering else 0.23)
		_reveal.tween_property($Info, "modulate:a", 1.0, 0.21 if entering else 0.15)

func _fit_title(title: Label) -> void:
	var font := title.get_theme_font("font")
	# Share the title glyph atlas across tracks, including fallback fonts.
	# Keep the original centre line and let the label clip at minimum size.
	var px := title.get_theme_font_size(&"font_size")
	var width := font.get_string_size(title.text, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	var fit := clampf(800.0 / maxf(width, 1.0), 39.0 / px, 1.0)
	title.pivot_offset.y = title.size.y * 0.5
	title.scale = Vector2.ONE * fit
	title.size.x = minf(813.0, width * fit + 20.0) / fit
	$Info/Love.position.x = minf(826.0, width * fit + 25.0)

func _metadata() -> void:
	if _level.is_empty():
		return
	var node := $Info
	if _burst < 1.0:
		var center: Vector2 = $Info/Love.get_rect().get_center()
		for i in 8:
			var dir := Vector2.from_angle(i * TAU / 8 + _burst * 0.25)
			var point := center + dir * lerpf(11, 49, _burst)
			var ink := UI.PINK if i % 2 == 0 else Color("ffe2a3")
			node.draw_circle(point, 3.3 * (1.0 - _burst), ink, true, -1, true)
