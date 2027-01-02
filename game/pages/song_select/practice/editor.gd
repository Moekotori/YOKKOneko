extends HBoxContainer
## The timeline, clock and note field all use absolute chart seconds.
const UI := preload("res://pages/song_select/palette.gd")
const Audition := preload("res://pages/song_select/practice/audition.gd")
@onready var graph := %PracticeGraph
@onready var rests := %Rests
@onready var start: HSlider = %Fallback/From
@onready var stop: HSlider = %Fallback/To
@onready var looping := %Loop
@onready var title_field: LineEdit = %Name
var _audio: Audition
var _player: Control
var _index := -1
var _cursor := 0.0
var _marking_start := false
var _inspecting := false
var _scratch := false

func setup(chart: Dictionary, end_ms: int, loop: bool, motion: bool, can_save: bool,
		player: Control, configure_field: Callable) -> void:
	_index = chart.index
	var title: String = chart.get("title", "")
	if chart.get("version", ""):
		title += "   ·   " + chart.version
	$Edit/Track/Title.text = title
	$Edit/Track/Title.tooltip_text = title
	$Edit/Save.visible = can_save
	start.max_value = (end_ms - 1) / 1000.0
	stop.max_value = end_ms / 1000.0
	stop.value = stop.max_value
	%From.setup(start, stop, true, graph.START_COLOR)
	%To.setup(stop, start, false, graph.END_COLOR)
	%Legend/Press.add_theme_color_override("font_color", graph.press_tone)
	%Legend/Release.add_theme_color_override("font_color", graph.release_tone)
	%From.mark_requested.connect(_mark.bind(start))
	%To.mark_requested.connect(_mark.bind(stop))
	looping.motion_enabled = motion
	looping.button_pressed = loop
	looping.toggled.connect(_loop_changed)
	%Play.motion = motion
	%Play.pressed.connect(_toggle)
	%Preview.pressed.connect(_toggle)
	%Ruler.draw.connect(_ruler)
	graph.preview_changed.connect(_inspect)
	graph.drafting.connect(_draft)
	graph.cue_requested.connect(_cue)
	graph.rest_selected.connect(rests.select_after)
	%Caption.text = "practice.offline"
	if player:
		_player = player
		if configure_field.is_valid():
			configure_field.call(%Lanes)
		_scratch = chart.get("scratch", false)
		_audio = player.audition(_index, _pattern)
		if _audio:
			%Caption.text = "skins.loading"
			_audio.loop = loop
			_audio.changed.connect(_refresh)
			_audio.sampled.connect(_sample)
			_player.playhead_changed.connect(_follow)
			visibility_changed.connect(_visibility)
			tree_exiting.connect(_leave)
	_refresh()
	bounds_changed()

func _visibility() -> void:
	if not is_visible_in_tree():
		_leave()

func _leave() -> void:
	if not _audio:
		return
	_audio.changed.disconnect(_refresh)
	_audio.sampled.disconnect(_sample)
	if is_instance_valid(_player):
		_player.pattern_loaded.disconnect(_pattern)
		_player.playhead_changed.disconnect(_follow)
	%Lanes.reset(0, false)
	_audio.finish()
	_audio = null

func _pattern(lanes: Array, projection: RefCounted = null) -> void:
	var count: int = projection.Keys if projection else lanes.size()
	$Deck.visible = count > 0 and _player.is_selected(_index)
	%Lanes.reset(count, _scratch)
	%Lanes.load_pattern(lanes, projection)
	$Deck/Stack/Header/Keys.text = "%dK" % count
	%Lanes.tick(_cursor)

func _loop_changed(value: bool) -> void:
	if _audio:
		_audio.loop = value

func load_profile(profile: Dictionary) -> void:
	graph.configure(profile, stop.max_value)
	rests.configure(profile.get("rests_ms", []), roundi(stop.max_value * 1000))
	%Legend/Speed.visible = not profile.low.is_empty()
	graph.show()
	%Fallback.hide()
	_inspect(-1)
	graph.set_playback(_cursor / stop.max_value)

func _mark(endpoint: HSlider) -> void:
	_marking_start = endpoint == start
	endpoint.value = roundi(_cursor * 1000) / 1000.0
	_marking_start = false

func bounds_changed() -> void:
	var valid := start.value < stop.value
	graph.highlight(start.value if valid else -1.0, stop.value if valid else -1.0)
	_draft(start.value, stop.value)
	if _audio:
		_audio.select(start.value, stop.value, _marking_start)
	else:
		_sample(start.value)
		_refresh()

func _length(first: float, last: float) -> void:
	$Edit/Track/Duration.text = UI.clock_ms(roundi((last - first) * 1000)) if first < last else "—"

func _draft(first: float, last: float) -> void:
	if first < 0:
		first = start.value
		last = stop.value
	%From.display(first)
	%To.display(last)
	_length(first, last)

func _inspect(fraction: float) -> void:
	_inspecting = fraction >= 0
	%Legend.visible = not _inspecting
	if _inspecting:
		var at := fraction * stop.max_value
		%Caption.text = UI.clock_ms(roundi(at * 1000)) + "     " + graph.readout(fraction)
		if not _audio or not _audio.playing:
			%Lanes.tick(at)
	else:
		%Caption.text = "progress.legend"
		%Lanes.tick(_cursor)

func _cue(at: float) -> void:
	if _audio:
		_audio.cue(at)
	else:
		_sample(at)

func _follow(seconds: float) -> void:
	if _audio.playing and seconds >= _audio.first and seconds < _audio.last:
		%Lanes.tick(seconds)

func _sample(seconds: float) -> void:
	_cursor = seconds
	var ms := roundi(seconds * 1000)
	%Position.text = UI.clock_ms(ms)
	%From.update_marker(ms)
	%To.update_marker(ms)
	if graph.visible:
		graph.set_playback(seconds / stop.max_value)
	if not _inspecting or (_audio and _audio.playing):
		%Lanes.tick(seconds)

func _refresh() -> void:
	var active := _audio != null and _audio.playing
	var enabled := _audio != null and _audio.available()
	%Play.disabled = not enabled
	%Preview.disabled = not enabled
	%Play.set_icon("pause" if active else "play")
	%Preview.text = "skins.pause" if active else "practice.preview"
	%Play.tooltip_text = %Preview.text if enabled else "practice.offline"
	%Preview.tooltip_text = %Play.tooltip_text
	if _audio and _audio.closing and not graph.visible:
		%Caption.text = "practice.offline"

func _toggle() -> void:
	if _audio:
		_audio.toggle()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not event is InputEventKey or event.keycode != KEY_SPACE:
		return
	if get_viewport().gui_get_focus_owner() is LineEdit or event.get_modifiers_mask() != 0:
		return
	if event.pressed and not event.echo:
		_toggle()
	get_viewport().set_input_as_handled()

func _ruler() -> void:
	var font := get_theme_font("body", "Song")
	var width: float = %Ruler.size.x
	for i in 5:
		var fraction := i / 4.0
		var clock := UI.clock(stop.max_value * fraction)
		var w := font.get_string_size(clock, HORIZONTAL_ALIGNMENT_LEFT, -1, 16).x
		var x := clampf(fraction * width - w * 0.5, 0, width - w)
		%Ruler.draw_string(font, Vector2(x, 16), clock, HORIZONTAL_ALIGNMENT_LEFT, -1, 16, Color("aaaab0"))
