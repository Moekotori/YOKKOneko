extends Control

signal shelf_changed(index: int)
signal keys_changed(keys: int)
signal close_pack
signal popup_requested(panel: String)
signal downloads_requested
signal art_requested
signal fullscreen_requested
signal studio_requested
signal offset_requested
signal community_requested
signal profile_requested
signal back_requested
signal mods_requested
signal shuffle_requested
signal judgement_requested
signal start_requested

const Profile := preload("res://app/shortcuts.gd")
const UI := preload("res://pages/song_select/palette.gd")
var _shelf := 0
var _mode := 0
var _slide: Tween
var _switch: Tween
var _speed_hint: Tween
var _focus_x := 123.0:
	set(value):
		_focus_x = value
		$Header.queue_redraw()
var _focus_width := 79.0:
	set(value):
		_focus_width = value
		$Header.queue_redraw()
var _key_x := 405.0:
	set(value):
		_key_x = value
		$Search.queue_redraw()
var _base := UI.panel(Color("101229d9"), 29, Color("d4cfff1c"), 1, Color("05061847"), 8)
var _focus := UI.panel(Color("101229ef"), 29, UI.PINK, 2, Color("ff77aa38"), 9)
var _pill := UI.panel(Color("ff84ab3d"), 25, Color("ff84ab51"))
var _line := UI.panel(UI.PINK, 3, Color.TRANSPARENT, 0, Color("ff6b9f5e"), 9)
var motion := true
@onready var query := $Search/Query
@onready var player := $Footer/Player
@onready var _shelves := [$Header/All, $Header/Favourites, $Header/Recent, $Header/Packs]
@onready var _keys := [$Search/Any, $Search/Four, $Search/Seven]

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	$Header.draw.connect(_header)
	$Footer.draw.connect(_footer)
	$Search.draw.connect(_search)
	$Clock.timeout.connect(update_clock)
	query.focus_entered.connect($Search.queue_redraw)
	query.focus_exited.connect($Search.queue_redraw)
	$Header/Open.pressed.connect(popup_requested.emit.bind("Sources"))
	$Header/Volume.pressed.connect(popup_requested.emit.bind("Sound"))
	$Header/Settings.pressed.connect(popup_requested.emit.bind("Display"))
	$Search/Sort.pressed.connect(popup_requested.emit.bind("Sort"))
	$Footer/Speed.pressed.connect(popup_requested.emit.bind("Scroll"))
	$Header/Downloads.pressed.connect(downloads_requested.emit)
	$Header/Brand.pressed.connect(art_requested.emit)
	$Header/Fullscreen.pressed.connect(fullscreen_requested.emit)
	$Header/Studio.pressed.connect(studio_requested.emit)
	$Header/Offset.pressed.connect(offset_requested.emit)
	$Header.resized.connect(_fit_header)
	$Header/Rating.pressed.connect(studio_requested.emit)
	$Header/Community.pressed.connect(community_requested.emit)
	$Header/Profile.pressed.connect(profile_requested.emit)
	$Footer/Back.pressed.connect(back_requested.emit)
	$Footer/Mods.pressed.connect(mods_requested.emit)
	$Footer/Shuffle.pressed.connect(shuffle_requested.emit)
	$Footer/Judgement.pressed.connect(judgement_requested.emit)
	$Footer/Start.pressed.connect(start_requested.emit)
	loading()
	$Header/PackBack.pressed.connect(close_pack.emit)
	for i in _shelves.size():
		_shelves[i].pressed.connect(shelf_changed.emit.bind(i))
	for i in 3:
		_keys[i].pressed.connect(keys_changed.emit.bind([0, 4, 7][i]))
	$Header/All.active = true
	$Search/Any.active = true
	update_clock()

func bind_keys(profile: Profile) -> void:
	player.listen_hint = tr("select.listen") % profile.label("playback")
	$Header/Brand.tooltip_text = tr("select.art") % profile.label("art")
	$Header/Open.tooltip_text = tr("select.sources") % profile.label("sources")
	$Header/Volume.tooltip_text = tr("select.volume") % profile.label("mute")
	if not $Footer/Mods.active:
		$Footer/Mods.tooltip_text = tr("select.mods") % profile.label("mods")
	$Footer/Shuffle.tooltip_text = tr("select.shuffle") % [profile.label("random"), profile.label("random")]
	$Footer/Speed.tooltip_text = tr("select.speed") % [profile.label("slower"), profile.label("faster")]
	$Footer/Judgement.tooltip_text = tr("judge.open") % profile.label("judgement")
	$Header/Offset.tooltip_text = tr("offset.hint") % profile.label("offset")

func preview_only() -> void:
	$Footer/Back.tooltip_text = "select.demo_exit"

func set_muted(muted: bool) -> void:
	$Header/Volume.set_icon("mute" if muted else "volume")

func set_actions(studio: bool, online: bool, profile: bool, timing: bool) -> void:
	$Header/Studio.visible = studio
	$Header/Community.visible = online
	$Header/Profile.visible = profile
	$Header/Offset.visible = timing
	_fit_header()

func set_timing_offset(ms: int) -> void:
	$Header/Offset.active = ms != 0
	$Header/Offset.set_caption(tr("offset.entry") % ("%+d" % ms if ms else "0"))

func _fit_header() -> void:
	var narrow: bool = $Header.size.x < 1860
	$Header/Offset.offset_left = -1075 if narrow else -1135
	$Header/Offset.font_size = 16 if narrow else 19
	$Header/Offset.set_icon("" if narrow else "clock")
	var edge: float = $Header.size.x + ($Header/Offset.offset_left if $Header/Offset.visible else $Header/Community.offset_left)
	var compact := edge < 775
	$Header/Downloads.size.x = 62 if compact else 182
	$Header/Downloads.set_caption("" if compact else "download.title")
	var pack := $Header/PackBack
	if pack.visible:
		pack.position.x = 585 if compact else 606
		var width: float = get_theme_font("strong", "Song").get_string_size(pack.get_node("Name").text, HORIZONTAL_ALIGNMENT_LEFT, -1, 21).x
		pack.size.x = clampf(width + 110, 104, maxf(104, edge - pack.position.x - 8))
		pack.get_node("Name").visible = pack.size.x >= 128

func set_downloads(enabled: bool) -> void:
	$Header/Downloads.visible = enabled

func loading() -> void:
	$Footer/Start.disabled = true

func listed(count: int, packs: bool) -> void:
	$Search/Matches.text = str(count) if packs or not query.text.is_empty() else ""
	$Footer/Start.disabled = count == 0
	$Footer/Shuffle.disabled = count < 2

func hide_rating() -> void:
	$Header/Rating.hide()

func show_rating(system: String, stars: float, tooltip: String) -> void:
	$Header/Rating.show()
	$Header/Rating.active = true
	$Header/Rating.set_caption("%s %.2f" % [system, stars])
	$Header/Rating.tooltip_text = tooltip

func set_back_picture(picture: Texture2D) -> void:
	$Footer/Back.picture = picture
	$Footer/Back.queue_redraw()

func set_judgement_caption(caption: String) -> void:
	var button := $Footer/Judgement
	button.active = caption != "Neko"
	button.set_caption(caption if button.active else "keys.judgement")

func set_speed_open(open: bool) -> void:
	$Footer/Speed.active = open
	if open:
		$Footer/Speed/Hint.hide()

func flash_speed(caption: String) -> void:
	var hint := $Footer/Speed/Hint
	if _speed_hint:
		_speed_hint.kill()
	hint.text = caption
	hint.modulate.a = 1.0
	hint.show()
	_speed_hint = create_tween()
	_speed_hint.tween_interval(1.0)
	if motion:
		_speed_hint.tween_property(hint, "modulate:a", 0.0, 0.16)
	_speed_hint.tween_callback(hint.hide)

func show_mods(data: Dictionary, profile: Profile) -> void:
	$Footer/Speed.set_caption(UI.adjustment_value(data.rate) + "×")
	$Footer/Mods.active = not data.codes.is_empty()
	$Footer/Codes.text = data.codes
	$Footer/Mods.tooltip_text = data.details if data.codes else tr("select.mods") % profile.label("mods")

func place_filter(rect: Rect2, font_size: int) -> void:
	$Search.position = rect.position if rect.has_area() else Vector2(size.x - 776, 99)
	$Search.scale = rect.size / Vector2(737, 62) if rect.has_area() else Vector2.ONE
	query.add_theme_font_size_override("font_size", font_size)

func enter() -> void:
	if not motion:
		return
	var reveal := create_tween().set_parallel().set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUART)
	reveal.tween_property($Header, "position:y", 0.0, 0.3).from(-22.0)
	reveal.tween_property($Footer, "position:y", size.y - 90, 0.34).from(size.y - 66)
	reveal.tween_property($Search, "position:y", $Search.position.y, 0.33).from($Search.position.y - 22)
	reveal.tween_property(self, "modulate:a", 1.0, 0.22).from(0.0)

func pack_mode(browsing: bool, name_text: String) -> void:
	$Header/PackBack.visible = not name_text.is_empty()
	$Header/PackBack/Name.text = name_text
	_fit_header()
	$Search/Sort.set_icon("sliders" if browsing else "sort")
	$Search/Sort.tooltip_text = "select.pack_filter" if browsing else "select.sort"
	query.placeholder_text = "select.find_pack" if browsing else "select.find"
	$Footer/Start.set_caption("OPEN" if browsing else "")
	$Footer/Start.font_size = 39 if browsing else 40
	$Footer/Start.tooltip_text = "select.open_pack" if browsing else "select.start"
	$Footer/Back.tooltip_text = "select.back_songs" if browsing else ("select.back_packs" if name_text else "select.home")

func filters(shelf: int, keys: int, sort: int) -> void:
	var mode := 1 if keys == 4 else (2 if keys == 7 else 0)
	for i in _shelves.size():
		_shelves[i].active = i == shelf
	for i in 3:
		_keys[i].active = i == mode
	$Search/Sort.active = sort > 0
	if _shelf != shelf:
		_shelf = shelf
		if _slide:
			_slide.kill()
		var to: float = _shelves[shelf].position.x
		var width: float = _shelves[shelf].size.x
		if motion:
			_slide = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
			_slide.tween_property(self, "_focus_x", to, 0.26)
			_slide.tween_property(self, "_focus_width", width, 0.26)
		else:
			_focus_x = to
			_focus_width = width
	if _mode != mode:
		_mode = mode
		if _switch:
			_switch.kill()
		var to := 405.0 + 82.0 * mode
		if motion:
			_switch = create_tween().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
			_switch.tween_property(self, "_key_x", to, 0.22)
		else:
			_key_x = to

func update_clock() -> void:
	var t := Time.get_time_dict_from_system()
	$Header/Time.text = "%02d:%02d" % [t.hour, t.minute]
	var full := get_window().mode in [Window.MODE_FULLSCREEN, Window.MODE_EXCLUSIVE_FULLSCREEN]
	$Header/Fullscreen.set_icon("shrink" if full else "expand")

var _first := Vector2.ZERO
var _last := Vector2.ZERO

func extend_background(first: Vector2, last: Vector2) -> void:
	_first = first
	_last = last
	$Header.queue_redraw()
	$Footer.queue_redraw()

func _header() -> void:
	var node := $Header
	var w: float = node.size.x
	node.draw_rect(Rect2(-_first.x, -_first.y, w + _first.x + _last.x, 71 + _first.y), Color("101126e5"))
	node.draw_line(Vector2(-_first.x, 71), Vector2(w + _last.x, 71), Color("c6c6fd1c"), 1.0)
	node.draw_colored_polygon(PackedVector2Array([Vector2(_focus_x + 16, 0), Vector2(_focus_x + _focus_width + 18, 0), Vector2(_focus_x + _focus_width, 71), Vector2(_focus_x - 3, 71)]), Color("ff8caf13"))
	node.draw_style_box(_line, Rect2(_focus_x, 67, _focus_width, 4))
	for x in [505, w - 192]:
		node.draw_line(Vector2(x, 21), Vector2(x, 50), Color("d5d2ff38"), 1.5)
	var center := Vector2(w - 135.5, 35.5)
	node.draw_arc(center, 22.8, 0, PI * 1.26, 43, UI.PINK, 2.5, true)
	node.draw_arc(center, 22.8, PI * 1.285, TAU, 27, Color("84e7fc"), 2.5, true)

func _search() -> void:
	var node := $Search
	node.draw_style_box(_focus if query.has_focus() else _base, Rect2(0, 0, 650, 62))
	UI.icon(node, "search", Vector2(32, 31), 26, UI.PINK if query.has_focus() else UI.MUTED)
	node.draw_style_box(_pill, Rect2(_key_x, 5, 78, 52))
	node.draw_style_box(_base, Rect2(675, 0, 62, 62))

func _footer() -> void:
	var node := $Footer
	var w: float = node.size.x
	node.draw_rect(Rect2(-_first.x, 0, w + _first.x + _last.x, 90 + _last.y), Color("0e1025f5"))
	node.draw_line(Vector2(-_first.x, 0), Vector2(w + _last.x, 0), Color("c8caff34"), 1.0)
	node.draw_line(Vector2(320, 28), Vector2(320, 62), Color("d5d2ff38"), 1.3)
	node.draw_texture_rect(UI.FACETS, Rect2(w - 531, 0, 531, 90), false, Color(1, 1, 1, 0.038))
