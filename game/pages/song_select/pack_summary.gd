extends Control

var layout_x := 48.0
## Only five song shortcuts are bound, even for a collection with thousands of charts.
signal song_requested(id: int, chart: int)
signal window_changed
const UI := preload("res://pages/song_select/palette.gd")
const TRACK := preload("res://pages/song_select/pack_track.gd")
const LIMIT := 5
var _pack: Dictionary
var _reveal: Tween
var _first := 0
var _shown := 0
var _anchor := Vector3i(-1, -1, -1)
var _pressed_track := Vector2i(-1, -1)

func _ready() -> void:
	$Prev.pressed.connect(scroll.bind(-LIMIT))
	$Next.pressed.connect(scroll.bind(LIMIT))
	for i in LIMIT:
		var button := TRACK.new()
		$Tracks.add_child(button)
		button.position = Vector2(0, i * 92)
		button.button_down.connect(func() -> void: _pressed_track = Vector2i(_pack.id, button.chart))
		button.pressed.connect(_open.bind(button))
		button.hide()

func _open(button: BaseButton) -> void:
	var pressed := _pressed_track
	_pressed_track = Vector2i(-1, -1)
	if pressed.x >= 0 and pressed != Vector2i(_pack.id, button.chart):
		return
	song_requested.emit(button.song, button.chart)

func reset(clear_window := true) -> void:
	hide()
	_pack = {}
	if clear_window:
		_anchor = Vector3i(-1, -1, -1)
	for item in $Tracks.get_children():
		item.cover = null
		item.hide()

func start_for(pack: Dictionary) -> int:
	var next := Vector3i(pack.id, pack.index, pack.songs)
	if next != _anchor:
		_anchor = next
		_first = 0
	return _first

func can_scroll(at: Vector2) -> bool:
	return visible and _pack.songs > LIMIT and $Tracks.get_global_rect().grow_individual(0, 0, 0, 60).has_point(at)

func scroll(step: int) -> void:
	var target := clampi(_first + step, 0, maxi(0, _pack.songs - LIMIT))
	if _first != target:
		_first = target
		window_changed.emit()

func present(pack: Dictionary, tracks: Array, resolve: Callable, motion: bool) -> void:
	var changed: bool = _pack.get("id", -1) != pack.id or not visible
	var direction := 0 if changed else signi(_first - _shown)
	_shown = _first
	_pack = pack
	show()
	$Title.text = pack.title
	$Title.tooltip_text = pack.title
	var width: float = $Title.get_theme_font("font").get_string_size(pack.title, HORIZONTAL_ALIGNMENT_LEFT, -1, 68).x
	$Title.add_theme_font_size_override("font_size", clampi(floori(68 * 820 / maxf(width, 1.0)), 39, 68))
	$Prev.visible = pack.songs > LIMIT
	$Next.visible = pack.songs > LIMIT
	$Prev.disabled = _first == 0
	$Next.disabled = _first + LIMIT >= pack.songs
	_more_hint()
	for i in LIMIT:
		var button := $Tracks.get_child(i)
		button.position.y = i * 92
		button.visible = i < tracks.size()
		if button.visible:
			button.show_track(tracks[i], resolve.call(tracks[i]), UI.PINK, motion, i if changed else -1, direction)
		else:
			button.cover = null
	if _reveal:
		_reveal.kill()
	position.x = layout_x
	modulate.a = 1.0
	if motion and changed:
		_reveal = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_reveal.tween_property(self, "position:x", layout_x, 0.32).from(layout_x - 28)
		_reveal.tween_property(self, "modulate:a", 1.0, 0.23).from(0.18)
	queue_redraw()

func jacket(index: int, texture: Texture2D) -> void:
	for button in $Tracks.get_children():
		if button.visible and button.chart == index:
			button.cover = texture

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and not _pack.is_empty():
		_more_hint()
		queue_redraw()

func _more_hint() -> void:
	$Next.tooltip_text = "" if $Next.disabled else tr("select.pack_more") % (_pack.songs - LIMIT - _first)

func _draw() -> void:
	if _pack.is_empty():
		return
	var strong := get_theme_font("strong", "Song")
	var body := get_theme_font("body", "Song")
	UI.icon(self, "album", Vector2(16, 19), 28, UI.PINK)
	draw_string(strong, Vector2(42, 27), tr("select.collections_hint" if _pack.kind == 3 else "select.group_by"), HORIZONTAL_ALIGNMENT_LEFT, 560, 22, UI.PINK)
	var counts := tr("select.pack_counts") % [_pack.songs, _pack.charts]
	draw_string(strong, Vector2(4, 156), counts, HORIZONTAL_ALIGNMENT_LEFT, -1, 22)
	var x := 4.0 + strong.get_string_size(counts, HORIZONTAL_ALIGNMENT_LEFT, -1, 22).x
	var groups := [["4K", _pack.four, UI.PINK], ["5K", _pack.get("five", 0), Color("86f0cb")],
			["6K", _pack.get("six", 0), Color("80e8f4")], ["7K", _pack.seven, Color("c59aff")],
			["8K", _pack.get("eight", 0), UI.PINK], ["9K", _pack.get("nine", 0), Color("ffe49b")],
			["10K", _pack.get("ten", 0), Color("86f0cb")],
			["DP", _pack.get("dp", 0), Color("80e8f4")]]
	var remaining := size.x - x
	var modes := 0
	for pair in groups:
		if pair[1] > 0:
			modes += 1
			remaining -= 38 + body.get_string_size(str(pair[1]), HORIZONTAL_ALIGNMENT_LEFT, -1, 21).x
	var wrap := remaining < 12 * modes
	if wrap:
		remaining += x
		x = 0.0
	var y := 181 if wrap else 156
	var gap := clampf(floorf(remaining / maxi(1, 2 * modes)), 2, 22)
	for pair in groups:
		if pair[1] == 0:
			continue
		x += gap
		draw_line(Vector2(x, y - 16), Vector2(x, y + 1), Color("c7cbe953"), 2.0)
		x += gap
		draw_string(strong, Vector2(x, y), pair[0], HORIZONTAL_ALIGNMENT_LEFT, -1, 20, pair[2])
		draw_string(body, Vector2(x + 38, y), str(pair[1]), HORIZONTAL_ALIGNMENT_LEFT, -1, 21, UI.LIGHT)
		x += 38 + body.get_string_size(str(pair[1]), HORIZONTAL_ALIGNMENT_LEFT, -1, 21).x
	draw_line(Vector2(0, 189), Vector2(568, 189), Color("c7cbe92f"), 1.0)
	draw_line(Vector2(0, 189), Vector2(50, 189), UI.PINK, 3.0)
	if _pack.songs > LIMIT:
		var counter := "%d–%d  /  %d" % [_shown + 1, _shown + LIMIT, _pack.songs]
		draw_string(strong, Vector2(4, 702), counter, HORIZONTAL_ALIGNMENT_LEFT, 260, 19, UI.LIGHT)
		var start := 26.0 + strong.get_string_size(counter, HORIZONTAL_ALIGNMENT_LEFT, -1, 19).x
		var length := 439.0 - start
		var thumb := maxf(18.0, length * LIMIT / _pack.songs)
		var left: float = start + (length - thumb) * _shown / (_pack.songs - LIMIT)
		draw_line(Vector2(start, 695), Vector2(439, 695), Color("d8d8ff38"), 3.0)
		draw_line(Vector2(left, 695), Vector2(left + thumb, 695), UI.PINK, 3.0)
