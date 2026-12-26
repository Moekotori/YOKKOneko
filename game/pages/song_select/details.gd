extends Control

signal like_requested
signal watch(id: String)
const UI := preload("res://pages/song_select/palette.gd")
var _level: Dictionary
var _rate := 1.0
var _reveal: Tween
var _id := -1
var _heart: Tween
var _burst := 1.0:
	set(value):
		_burst = value
		$Info.queue_redraw()

func _ready() -> void:
	$Scores.watch.connect(watch.emit)
	$Info.draw.connect(_metadata)
	$Info/Love.pressed.connect(like_requested.emit)
	$Info/Pattern.toggled.connect(func(expanded: bool) -> void: $Scores.visible = not expanded)

func scroll_scores(at: Vector2, step: int) -> bool:
	if not visible or not $Scores.visible or not $Scores.get_global_rect().has_point(at):
		return false
	$Scores.scroll(step)
	return true

func bind_keys(profile: RefCounted) -> void:
	$Info/Love.tooltip_text = tr("select.like") % profile.label("like")
	$Scores/Keys.bind_keys(profile)

func enable_motion(enabled: bool) -> void:
	$Scores/Keys.enable(enabled)
	$Info/Pattern.motion = enabled

func enable_preview(enabled: bool) -> void:
	$Scores/Keys.has_audio = enabled

func load_pattern(lanes: Array) -> void:
	$Scores/Keys.load_pattern(lanes)

func update_stars(data: Dictionary) -> void:
	_level = data
	$Info.queue_redraw()

func show_skills(profile: Dictionary) -> void:
	$Info/Pattern.present(profile)

func collapse_skills() -> bool:
	if not $Info/Pattern.button_pressed:
		return false
	$Info/Pattern.button_pressed = false
	return true

func tick(seconds: float) -> void:
	$Scores/Keys.tick(seconds)

func clear() -> void:
	hide()
	_id = -1
	_level = {}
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
	var fresh: bool = _id != group.id
	_id = group.id
	_level = data
	_rate = rate
	var title: Label = $Info/Title
	title.text = data.title
	title.tooltip_text = "%s · %s" % [data.title, data.format] if data.has("format") else data.title
	var font := title.get_theme_font("font")
	var px := 69
	var width := font.get_string_size(data.title, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	if width > 800:
		px = clampi(floori(px * 800 / width), 39, px)
		width = font.get_string_size(data.title, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	title.add_theme_font_size_override("font_size", px)
	title.size.x = minf(813, width + 20)
	$Info/Love.position.x = minf(826, width + 25)
	liked(group.liked)
	$Info.queue_redraw()
	$Scores.present(catalog, data, motion)
	if not motion:
		if _reveal:
			_reveal.kill()
		$Info.position.x = 0.0
		$Info.modulate.a = 1.0
	elif fresh:
		if _reveal:
			_reveal.kill()
		_reveal = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_reveal.tween_property($Info, "position:x", 0.0, 0.29).from(-24.0)
		_reveal.tween_property($Info, "modulate:a", 1.0, 0.19).from(0.15)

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
	var strong := get_theme_font("strong", "Song")
	var body := get_theme_font("body", "Song")
	var artist: String = _level.artist
	var version: String = "%s · %s" % [_level.get("layout", "%dK" % _level.keys), _level.version]
	var author_w := minf(399, strong.get_string_size(artist, HORIZONTAL_ALIGNMENT_LEFT, -1, 26).x)
	node.draw_string(strong, Vector2(3, 117), artist, HORIZONTAL_ALIGNMENT_LEFT, 405, 26, UI.LIGHT)
	var credit: String = _level.creator
	if _level.get("format", ""):
		credit = "%s   ·   %s" % [credit, _level.format] if credit else _level.format
		if _level.get("source_keys", 0) == 5 and not _level.get("scratch", false):
			credit += "  5K → 7K"
	if credit:
		UI.icon(node, "pen", Vector2(author_w + 58, 108), 21, UI.LIGHT)
		node.draw_string(body, Vector2(author_w + 79, 116), credit, HORIZONTAL_ALIGNMENT_LEFT, 379, 21, UI.LIGHT)
	var mid := 164.0
	UI.badge(node, Rect2(2, mid - 18, 100, 36), _level)
	var w := minf(255.0, strong.get_string_size(version, HORIZONTAL_ALIGNMENT_LEFT, -1, 21).x)
	node.draw_string(strong, Vector2(117, mid + 7), version, HORIZONTAL_ALIGNMENT_LEFT, w + 4, 21)
	var x := w + 142.0
	node.draw_line(Vector2(x, mid - 10), Vector2(x, mid + 10), Color("e2e3f94d"), 2.0)
	x += 22
	var time := UI.clock(roundf(_level.length / _rate)) if _level.length > 0 else "–"
	var bpm := String.num(_level.bpm * _rate, 1).trim_suffix(".0") if _level.bpm > 0 else "–"
	var taps := str(_level.taps) if _level.taps >= 0 else "–"
	var holds := str(_level.holds) if _level.holds >= 0 else "–"
	for stat in [["clock", time, ""], ["pulse", bpm, "BPM"], ["", taps, "TAP"], ["", holds, "HOLD"]]:
		if stat[0]:
			UI.icon(node, stat[0], Vector2(x + 11, mid), 22, UI.LIGHT)
			x += 29
		node.draw_string(strong, Vector2(x, mid + 7), stat[1], HORIZONTAL_ALIGNMENT_LEFT, -1, 20)
		x += strong.get_string_size(stat[1], HORIZONTAL_ALIGNMENT_LEFT, -1, 20).x + 6
		if stat[2]:
			node.draw_string(strong, Vector2(x, mid + 6), stat[2], HORIZONTAL_ALIGNMENT_LEFT, -1, 15, Color("cbcde1"))
			x += strong.get_string_size(stat[2], HORIZONTAL_ALIGNMENT_LEFT, -1, 15).x
		x += 20
