extends Control

signal shelf_changed(index: int)
signal options_requested
signal group_requested
signal close_pack
signal popup_requested(panel: String)
signal dan_requested
signal library_requested
signal fullscreen_requested
signal settings_requested
signal offset_requested
signal profile_requested
signal back_requested
signal mods_requested
signal clear_mods_requested
signal nsv_requested
signal judgement_requested
signal skins_requested
signal start_requested

const Profile := preload("res://app/shortcuts.gd")
@onready var search := $Search
@onready var _search_y: float = $Search.position.y
var _entrance: Tween
var motion := true:
	set(value):
		motion = value
		if not value and is_node_ready():
			_settle()
			$Footer/NSV.settle()
@onready var query: LineEdit = search.query
@onready var player := $Footer/Player
@onready var source_button: Control = $Header/All
@onready var header_height: float = $Header.size.y

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	hidden.connect(_settle)
	$Clock.timeout.connect(update_clock)
	$Header.sources_requested.connect(popup_requested.emit.bind("Sources"))
	$Header/Volume.pressed.connect(popup_requested.emit.bind("Sound"))
	$Header/Display.pressed.connect(popup_requested.emit.bind("Display"))
	$Header/Settings.pressed.connect(settings_requested.emit)
	search.options_requested.connect(options_requested.emit)
	search.key_button.pressed.connect(popup_requested.emit.bind("Keys"))
	search.filter_button.pressed.connect(popup_requested.emit.bind("Filters"))
	search.scratch_button.pressed.connect(popup_requested.emit.bind("Scratch"))
	search.format_button.pressed.connect(popup_requested.emit.bind("Format"))
	search.group_button.pressed.connect(group_requested.emit)
	search.sort_button.pressed.connect(popup_requested.emit.bind("Sort"))
	$Footer/Speed.pressed.connect(popup_requested.emit.bind("Scroll"))
	$Header/Dan.pressed.connect(dan_requested.emit)
	$Header/Library.pressed.connect(library_requested.emit)
	$Header/Fullscreen.pressed.connect(fullscreen_requested.emit)
	$Header/Skins.pressed.connect(skins_requested.emit)
	$Header/Offset.pressed.connect(offset_requested.emit)
	$Header/Rating.pressed.connect(popup_requested.emit.bind("Stars"))
	$Header/Profile.pressed.connect(profile_requested.emit)
	$Footer/Back.pressed.connect(back_requested.emit)
	$Footer/Mods.pressed.connect(mods_requested.emit)
	$Footer/NSV.pressed.connect(nsv_requested.emit)
	$Footer.clear_mods_requested.connect(clear_mods_requested.emit)
	$Footer/Judgement.pressed.connect(judgement_requested.emit)
	$Footer/Start.pressed.connect(start_requested.emit)
	loading()
	$Header/PackBack.pressed.connect(close_pack.emit)
	$Header.shelf_requested.connect(shelf_changed.emit)
	update_clock()

func bind_keys(profile: Profile) -> void:
	$Header/Settings.tooltip_text = tr("home.settings_hint") % "Ctrl+O"
	player.mark_key = profile.label("startpos")
	player.listen_hint = tr("select.listen") % (Profile.caption(KEY_SPACE) + " / " + profile.label("playback"))
	$Header.set_source_hint(tr("select.sources") % profile.label("sources"))
	$Header/Dan.tooltip_text = tr("dan.mode") + "\tAlt+D"
	$Header/Volume.tooltip_text = tr("select.volume") % profile.label("mute")
	if not $Footer/Mods.active:
		$Footer/Mods.tooltip_text = tr("select.mods") % profile.label("mods")
	$Footer/Speed.tooltip_text = tr("select.speed") % ["Ctrl+↑", "Ctrl+↓"]
	$Footer/Judgement.tooltip_text = tr("judge.open") % profile.label("judgement")
	$Header/Offset.tooltip_text = tr("offset.hint") % profile.label("offset")

func preview_only() -> void:
	$Footer/Back.tooltip_text = "select.demo_exit"

func set_muted(muted: bool) -> void:
	$Header/Volume.set_icon("mute" if muted else "volume")

func set_avatar(texture: Texture2D) -> void:
	$Header/Profile.set_avatar(texture)

func set_player_name(value: String) -> void:
	$Header/Profile.set_player_name(value)

func set_actions(stars: bool, profile: bool, timing: bool) -> void:
	$Header.set_actions(stars, profile, timing)

func set_timing_offset(ms: int) -> void:
	$Header.set_timing_offset(ms)

func set_dan(enabled: bool) -> void:
	$Header.set_dan(enabled)

func loading() -> void:
	rating_progress(0, 0)
	clear_rating()
	search.listed(-1)
	$Footer/Start.disabled = true

func listed(count: int) -> void:
	search.listed(count)
	$Footer/Start.disabled = count == 0

func clear_rating() -> void:
	$Header.clear_rating()

func rating_progress(done: int, total: int) -> void:
	$Header.rating_progress(done, total)

func show_rating(chart: Dictionary, tooltip: String) -> void:
	$Header.show_rating(chart, tooltip)

func set_judgement_caption(caption: String) -> void:
	$Footer.set_judgement_caption(caption)

func set_speed_open(open: bool) -> void:
	$Footer.set_speed_open(open)

func flash_speed(caption: String) -> void:
	$Footer.flash_speed(caption, motion)

func show_mods(data: Dictionary, profile: Profile) -> void:
	$Footer.show_mods(data, profile)

func show_nsv(available: bool) -> void:
	$Footer/NSV.present(available)

func enter() -> void:
	_settle()
	if not motion or not is_visible_in_tree():
		return
	_arrive(0.0)
	_entrance = create_tween()
	_entrance.tween_method(_arrive, 0.0, 1.0, 0.32)

func _arrive(t: float) -> void:
	$Header.position.y = -22.0 * pow(1.0 - minf(1.0, t / 0.86), 3)
	$Footer.position.y = size.y - $Footer.size.y + 24.0 * pow(1.0 - t, 3)
	$Search.position.y = _search_y - 18.0 * pow(1.0 - maxf(0.0, (t - 0.12) / 0.88), 3)
	modulate.a = 1.0 - pow(1.0 - minf(t / 0.62, 1.0), 2)

func _settle() -> void:
	if _entrance:
		_entrance.kill()
		_entrance = null
		_arrive(1.0)
	$Header.settle()
	$Header/Time.settle()

func pack_mode(browsing: bool, name_text: String, grouping := 0, return_to_library := false) -> void:
	var dynamic := grouping > 3
	search.pack_mode(browsing, grouping)
	$Header.set_pack(name_text, dynamic)
	$Footer/Start.set_caption("select.enter_group" if browsing else "select.launch")
	$Footer/Start.tooltip_text = ("select.open_group" if dynamic else "select.open_collection") if browsing else "select.start"
	var back := "select.return_library" if return_to_library else "select.home"
	if browsing:
		back = "select.back_songs"
	elif name_text:
		back = "select.back_groups" if dynamic else "select.back_collections"
	$Footer/Back.tooltip_text = back

func filters(shelf: int, keys: int, sort: int, preserve_order := false, chart_format := 0) -> void:
	$Header.select_shelf(shelf, motion)
	search.key_button.select(keys)
	search.format_button.select(chart_format)
	search.select_sort(sort, preserve_order)

func update_clock() -> void:
	# Keep the existing window-mode polling cadence, waking sooner at the minute boundary.
	var remaining := 60.0 - fmod(Time.get_unix_time_from_system(), 60.0)
	$Clock.start(minf(5.0, remaining + 0.01))
	var t := Time.get_time_dict_from_system()
	$Header/Time.show_time(t.hour, t.minute, motion)
	var full := preload("res://app/display_settings.gd").window_mode(get_window()) == Window.MODE_FULLSCREEN
	$Header/Fullscreen.set_icon("shrink" if full else "expand")

func extend_background(first: Vector2, last: Vector2) -> void:
	$Header.extend_background(first, last)
	search.extend_background(last.x)
	$Footer.extend_background(first, last)
