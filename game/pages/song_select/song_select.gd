extends Control

signal chosen(index: int, details: Dictionary)
signal back
signal mod_requested
signal judgement_requested(chart: Dictionary, motion: bool)
signal chart_changed(chart: Dictionary)
signal offset_requested(chart: Dictionary, motion: bool)
signal studio_requested(chart: Dictionary, motion: bool)
signal profile_requested(motion: bool)
signal online_requested(chart: Dictionary)
signal downloads_requested(motion: bool)
signal skins_dropped(paths: PackedStringArray)
signal rate_requested(value: float)
signal od_requested(value: float, automatic: bool)
signal level_changed(gain: float, muted: bool)
signal motion_changed(enabled: bool)
signal fullscreen_requested
signal menu_cue(kind: int)

const Profile := preload("res://app/shortcuts.gd")
var shortcuts := Profile.new()
const CatalogBrowser := preload("res://pages/song_select/catalog_browser.gd")
const ACTION := preload("res://pages/song_select/action.gd")
const Navigation := preload("res://pages/song_select/navigation.gd")
const Shuffle := preload("res://pages/song_select/shuffle.gd")
const LIBRARY_ACTIVE_POLL := 0.10
@onready var _library_idle_poll: float = $LibraryPoll.wait_time
@onready var artwork := $Artwork
@onready var bars := $Surface/Bars
@onready var carousel := $Surface/Carousel
@onready var info := $Surface/Details
@onready var summary := $Surface/PackSummary
@onready var _page_layout := preload("res://pages/song_select/quaver_layout.gd").new($Surface, info, summary, carousel, bars)
@onready var popups := $Popovers
@onready var speed := $Popovers/Scroll/Speed
@onready var status := $Surface/Status
var _catalog: Node
var _preview: Node
var _skin: Dictionary = {}
var _motion := true
var _rate := 1.0
var _mod_signature := ""
var _browser := CatalogBrowser.new()
var navigation := Navigation.new()
var _count := 0
var _position := 0
var _level := 0
var _group: Dictionary = {}
var _chart: Dictionary = {}
var _shuffle := Shuffle.new()
var _suspended := false
var _sample_notice: Callable

func bind_keys(profile: Profile) -> void:
	shortcuts = profile
	info.bind_keys(profile)
	bars.bind_keys(profile)
	popups.bind_keys(profile)

func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	bind_keys(shortcuts)
	navigation.bind(bars.query)
	navigation.filter_requested.connect(_filter)
	$Debounce.timeout.connect(_filter)
	$Listen.timeout.connect(_listen)
	_browser.scan_started.connect(_clear_selection)
	_browser.source_ready.connect(_source_ready)
	_browser.status_changed.connect(_status)
	_browser.replay_requested.connect(_replay)
	_browser.listed.connect(_listed)
	$Browse.file_selected.connect(_browser.open_file)
	$Browse.folder_selected.connect(_browser.scan)
	$Library.scan_requested.connect(_browser.scan)
	$Library.osu_requested.connect(_browser.mount_osu)
	$Library.add_requested.connect(_browse.bind(6))
	$Library.download_requested.connect(_downloads)
	$LibraryPoll.timeout.connect(_poll_library)
	$LibraryPanel.visibility_changed.connect(_update_drag)
	$Drop.Identified.connect(_identified)
	get_window().files_dropped.connect(_drop_chart)
	bars.query.text_changed.connect(_browser.queue_filter)
	bars.shelf_changed.connect(_tab)
	bars.close_pack.connect(navigation.close_pack)
	bars.keys_changed.connect(navigation.set_keys)
	bars.player.move_requested.connect(_song)
	bars.player.pattern_loaded.connect(info.load_pattern)
	bars.player.skills_loaded.connect(info.show_skills)
	bars.player.playhead_changed.connect(_preview_tick)
	bars.popup_requested.connect(popups.toggle)
	speed.visibility_changed.connect(func() -> void: bars.set_speed_open(speed.is_visible_in_tree()))
	bars.downloads_requested.connect(_downloads)
	bars.art_requested.connect(_view)
	bars.fullscreen_requested.connect(_fullscreen)
	bars.studio_requested.connect(_studio)
	bars.offset_requested.connect(_offset)
	bars.community_requested.connect(community)
	bars.profile_requested.connect(_profile)
	bars.back_requested.connect(_back)
	bars.mods_requested.connect(_mods)
	bars.shuffle_requested.connect(_random.bind(false))
	bars.judgement_requested.connect(_judgement)
	bars.start_requested.connect(_confirm)
	info.watch.connect(_watch)
	info.like_requested.connect(_like)
	summary.song_requested.connect(_open_pack)
	summary.window_changed.connect(_scroll_pack)
	carousel.song_chosen.connect(_pick_card)
	carousel.play_requested.connect(_confirm)
	carousel.level_chosen.connect(_difficulty)
	carousel.step_requested.connect(_move)
	carousel.drag_requested.connect(_song)
	carousel.reset_requested.connect(_reset)
	popups.open_requested.connect(_browse)
	popups.sort_changed.connect(navigation.set_sort)
	popups.rate_requested.connect(rate_requested.emit)
	popups.od_requested.connect(od_requested.emit)
	popups.view_requested.connect(_view)
	popups.menu_dim_changed.connect(artwork.set_dim)
	popups.motion_changed.connect(_set_motion)
	popups.volume_changed.connect(_volume)
	popups.visibility_changed.connect(_update_drag)
	resized.connect(_resize)
	info.hide()

func configure(preferences: Dictionary) -> void:
	popups.settings(preferences)
	_set_motion(preferences.motion, false)
	_volume(preferences.gain, preferences.muted, false)

func preview_only(notice: Callable) -> void:
	_sample_notice = notice
	bars.preview_only()

func _set_motion(value: bool, save := true) -> void:
	_motion = value
	bars.motion = value
	artwork.set_motion(value)
	info.enable_motion(value)
	for button in find_children("*", "BaseButton", true, false):
		if button.get_script() == ACTION:
			button.motion = value
	if _catalog and _count and not _busy():
		_layout()
	if save:
		motion_changed.emit(value)

func _volume(gain: float, muted: bool, save := true) -> void:
	bars.set_muted(muted or gain == 0.0)
	if save:
		level_changed.emit(gain, muted)

func _fullscreen() -> void:
	if fullscreen_requested.has_connections():
		fullscreen_requested.emit()
	else:
		get_window().mode = Window.MODE_WINDOWED if get_window().mode == Window.MODE_FULLSCREEN else Window.MODE_FULLSCREEN
	bars.update_clock()

func bind(catalog: Node, preview: Node = null, source := "", files := {}) -> void:
	_catalog = catalog
	_preview = preview
	bars.player.bind(preview)
	bars.set_actions(studio_requested.has_connections(), online_requested.has_connections(),
		profile_requested.has_connections(), offset_requested.has_connections())
	if catalog.has_signal("StarsLoaded"):
		catalog.StarsLoaded.connect(_stars_loaded)
	info.enable_preview(preview != null)
	bars.enter()
	_browser.bind(catalog, navigation, $Debounce)
	artwork.bind(catalog)
	_catalog.CoverLoaded.connect(_cover_ready)
	_catalog.DetailsLoaded.connect(_details_ready)
	if _browser.managed:
		$Library.bind(_catalog, $LibraryPanel)
		if _catalog.has_signal("LibraryUpdateAvailable"):
			_catalog.LibraryUpdateAvailable.connect(_poll_library)
		$LibraryPoll.timeout.connect(_browser.poll_progress)
		$LibraryPoll.start()
	_browser.start(source, files)

func manage_library() -> void:
	if _browser.managed:
		bars.query.release_focus()
		$Library.open(_motion)

func _downloads() -> void:
	if not _busy() and downloads_requested.has_connections():
		suspend_for_mods()
		downloads_requested.emit(_motion)

func downloads_closed(browse: bool, identity: String) -> void:
	process_mode = Node.PROCESS_MODE_INHERIT
	if browse:
		_browser.scan("@downloads", false, identity)

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	for layer: Control in [$Surface, $Popovers]:
		layer.offset_left = first.x
		layer.offset_top = first.y
		layer.offset_right = -last.x
		layer.offset_bottom = -last.y
	bars.extend_background(first, last)

func _poll_library() -> void:
	var idle: bool = not (_busy() or $Drop.Inspecting or artwork.viewing or popups.visible or $Browse.visible)
	var interval := LIBRARY_ACTIVE_POLL if idle and _browser.poll() else _library_idle_poll
	if not is_equal_approx($LibraryPoll.wait_time, interval):
		$LibraryPoll.start(interval)

func _browse(source: int) -> void:
	if source == 5 and downloads_requested.has_connections():
		_downloads()
		return
	if _sample_notice.is_valid():
		_sample_notice.call()
		return
	if source == 2:
		_browser.scan(CatalogBrowser.DEMOS)
		return
	if source == 4:
		manage_library()
		return
	$Browse.choose(source)

func _drop_chart(paths: PackedStringArray) -> void:
	if paths and _can_drop():
		$Drop.Inspect(paths)

func _can_drop() -> bool:
	return _browser.managed and not _sample_notice.is_valid() and not _suspended \
		and is_visible_in_tree() and can_process() and not $Browse.visible

func _identified(files: Dictionary) -> void:
	if not _can_drop():
		return
	var add: bool = $LibraryPanel.visible
	$LibraryPanel.close()
	popups.close()
	if artwork.viewing:
		_view()
	bars.query.release_focus()
	if files.songs or files.replay:
		_browser.drop_files(files, add)
	elif files.skins and skins_dropped.has_connections():
		skins_dropped.emit(files.skins)
	else:
		_status("library.unsupported")

func _replay(path: String) -> void:
	if not _suspended:
		bars.query.release_focus()
		chosen.emit(_chart.get("index", -1), {"replay_path": path})

func _clear_selection(updating: bool) -> void:
	$Drop.Cancel()
	$Listen.stop()
	_shuffle.clear()
	_group = {}
	_chart = {}
	chart_changed.emit(_chart)
	_count = 0
	info.clear()
	summary.reset()
	carousel.clear()
	bars.player.suspend()
	if _preview:
		if updating:
			_preview.InvalidateSelection()
		else:
			_preview.StopPreview()
	bars.loading()
	_status("select.loading")

func _source_ready(builtin: bool, group: int, chart: int) -> void:
	artwork.builtin = builtin
	if _browser.managed:
		$LibraryPoll.start(LIBRARY_ACTIVE_POLL)
	_filter(group, chart)

func _status(message: String) -> void:
	status.text = message
	status.visible = message != ""
	status.tooltip_text = message

func _reset() -> void:
	if navigation.unfiltered_packs():
		popups.toggle("Sources")
		return
	navigation.reset()

func _tab(index: int) -> void:
	navigation.switch_shelf(index, _group.get("id", -1), _chart.get("index", -1))

func _pick_card(row: int) -> void:
	if _busy():
		return
	if navigation.browsing():
		_open_pack(-1, -1, row)
	elif row == _position and _group.count > 1:
		carousel.toggle_levels()
		_layout()
	else:
		_select(row)

func _open_pack(song := -1, chart := -1, row := -1) -> void:
	if not navigation.browsing() or _busy() or not _count:
		return
	var current: Dictionary = _catalog.Row(row) if row >= 0 and row != _position else _group
	navigation.open_pack(current)
	if song < 0:
		var first: Dictionary = _catalog.PackSongs(row if row >= 0 else _position, 1, 0)[0]
		song = first.id
		chart = first.index
	_filter(song, chart)

func _filter(target := Navigation.KEEP_FOCUS, chart := -1) -> void:
	if not _catalog or _browser.loading:
		return
	var browsing := navigation.browsing()
	var option := navigation.pack_kind if browsing else navigation.order
	bars.pack_mode(browsing, navigation.pack_name)
	bars.set_downloads(navigation.pack_name.is_empty() and downloads_requested.has_connections())
	bars.filters(navigation.shelf, navigation.mode, option)
	popups.choices(browsing, option, navigation.pack >= 0 or navigation.shelf == 2)
	if target == Navigation.KEEP_FOCUS:
		target = _group.get("id", -1)
		chart = _chart.get("index", -1)
	_browser.filter(bars.query.text, target, chart)

func _listed(count: int, selected: int, level: int) -> void:
	_count = count
	_shuffle.clear()
	bars.listed(_count, navigation.shelf == Navigation.PACKS)
	if not count:
		carousel.empty_state(navigation.browsing(), navigation.unfiltered_packs())
	_position = selected
	_level = level
	_refresh()

func _select(position_index: int, difficulty := 0) -> void:
	if _busy() or not _count:
		return
	bars.query.release_focus()
	if position_index == _position:
		return
	menu_cue.emit(0)
	_position = position_index
	_level = difficulty
	_refresh()

func _difficulty(value: int) -> void:
	if _busy() or not _count or _level == value:
		return
	menu_cue.emit(3)
	_level = value
	_refresh()

func _song(step: int) -> void:
	if _count > 1:
		_select(posmod(_position + step, _count))
	elif _count:
		_move(step)

func _move(step: int) -> void:
	if _busy() or not _count or navigation.browsing():
		return
	carousel.expand_levels()
	_difficulty(posmod(_level + step, _group.count))

func _random(undo: bool) -> void:
	if _busy() or _count < 2:
		return
	var target := _shuffle.previous() if undo else _shuffle.next(Vector2i(_position, _level), _count)
	if target.x >= 0:
		_select(target.x, target.y)

func _like() -> void:
	if _busy() or not _count or navigation.browsing():
		return
	_group.liked = _catalog.ToggleLike(_position)
	info.liked(_group.liked, _motion)
	if navigation.shelf == 1:
		_filter()

func _refresh() -> void:
	_group = _catalog.Row(_position) if _count else {}
	_chart = _catalog.Level(_position, _level) if _count else {}
	chart_changed.emit(_chart)
	if _browser.managed and _count and not navigation.browsing():
		_catalog.Remember(_chart.index)
	_layout()
	$Listen.stop()
	var restart: bool = bars.player.prepare(_chart.get("index", -1), _count)
	if restart or not _count:
		bars.hide_rating()
	if _count:
		_show_rating()
		_catalog.RequestDetails(_chart.index)
		artwork.present(_chart, _skin)
		if restart:
			$Listen.start()
	else:
		if _preview:
			_preview.StopPreview()
		bars.player.select(-1, -1, 0.0)
		artwork.clear(_skin)

func _scroll_pack() -> void:
	if _busy() or not navigation.browsing() or not _count:
		return
	var tracks: Array = _catalog.PackSongs(_position, summary.LIMIT, summary.start_for(_group))
	carousel.retain_covers(_catalog, _group.index, tracks)
	summary.present(_group, tracks, artwork.thumbnail, _motion)

func _layout() -> void:
	var active := _group.duplicate()
	var tracks: Array = []
	if _count and navigation.browsing():
		tracks = _catalog.PackSongs(_position, summary.LIMIT, summary.start_for(_group))
	elif not _chart.is_empty():
		active.index = _chart.index
		active.title = _chart.title
		active.artist = _chart.artist
	carousel.present(_catalog, _count, _position, _level, active, _skin, _motion, artwork.thumbnail, tracks)
	if tracks:
		info.hide()
		summary.present(_group, tracks, artwork.thumbnail, _motion)
	else:
		if summary.visible:
			summary.reset(false)
		info.present(_catalog, _group, _chart, _rate, _motion)

func _resize() -> void:
	if is_node_ready():
		_page_layout.apply(size, _skin)
	if is_node_ready() and _catalog and _count and not _busy():
		_layout.call_deferred()

func _listen() -> void:
	if _count and not _suspended:
		var wave: int = artwork.wave(_chart)
		bars.player.select(_chart.index, wave, _chart.length)

func _preview_tick(seconds: float) -> void:
	if _motion and not artwork.viewing and _count:
		if info.visible:
			info.tick(seconds)
		carousel.beat(seconds * maxf(_chart.bpm, 1.0) / 60.0)

func current_cover() -> Texture2D:
	return $Cover.current()

func chart_cover(index: int, title: String) -> Texture2D:
	return artwork.texture_for({"index": index, "title": title}, true)

func _cover_ready(index: int, full: bool, texture: Texture2D) -> void:
	if _suspended or _browser.loading:
		return
	if full:
		$Cover.loaded(index, texture)
	else:
		carousel.jacket(index, texture)
		if summary.visible:
			summary.jacket(index, texture)

func _details_ready(index: int) -> void:
	if _chart.get("index") == index and not _suspended and not _browser.filtering:
		_chart = _catalog.Level(_position, _level)
		_show_rating()
		chart_changed.emit(_chart)
		if not navigation.browsing():
			info.present(_catalog, _group, _chart, _rate, _motion)

func apply_menu_skin(art: Dictionary) -> void:
	_skin = art
	_page_layout.apply(size, art)
	bars.set_back_picture(art.get("back"))
	if not _count:
		artwork.clear(_skin)
	if _count and not _suspended:
		_layout()
		artwork.present(_chart, _skin)

func _busy() -> bool:
	return _browser.loading or _browser.filtering or _suspended or $LibraryPanel.visible

func _back() -> void:
	menu_cue.emit(1)
	if artwork.viewing:
		_view()
	elif popups.visible:
		popups.close()
	elif info.visible and info.collapse_skills():
		return
	elif bars.query.has_focus() or bars.query.text:
		bars.query.release_focus()
		bars.query.clear()
		_filter()
	elif navigation.pack >= 0:
		navigation.close_pack()
	elif navigation.browsing():
		_tab(navigation.return_shelf)
	elif not _suspended:
		back.emit()

func _confirm() -> void:
	menu_cue.emit(2)
	if navigation.browsing():
		_open_pack()
		return
	if _count and not _busy():
		bars.query.release_focus()
		chosen.emit(_chart.index, _chart)

func _watch(id: String) -> void:
	if not _busy() and _chart.has("index"):
		chosen.emit(_chart.index, {"replay_path": "@local:" + id})

func ratings_changed() -> void:
	bars.hide_rating()
	if _catalog and not _suspended:
		_filter()

func _stars_loaded() -> void:
	if not _count or _suspended or _browser.loading or _browser.filtering:
		return
	_chart = _catalog.Level(_position, _level)
	_show_rating()
	if not navigation.browsing():
		_group = _catalog.Row(_position)
		info.update_stars(_chart)
		carousel.update_stars(_catalog, _position, _level)

func _show_rating() -> void:
	if not _chart.get("star_system", ""):
		bars.hide_rating()
		return
	var title := "%s  %.2f" % [_chart.star_system, _chart.level]
	if _chart.source_level > 0:
		title += "    ·    %s  %.2f" % [_chart.source_unit, _chart.source_level]
	var summary_text := tr("studio.density") % [_chart.nps, _chart.jacks * 100, _chart.chords * 100, _chart.ln_ratio * 100]
	_chart.rating = title + "    ·    " + summary_text
	bars.show_rating(_chart.star_system, _chart.level, title + "\n" + summary_text)

func _profile() -> void:
	if not _busy():
		suspend_for_mods()
		profile_requested.emit(_motion)

func community() -> void:
	if not _busy() and online_requested.has_connections():
		suspend_for_mods()
		online_requested.emit(_chart)

func _studio() -> void:
	if not _busy() and studio_requested.has_connections():
		suspend_for_mods()
		studio_requested.emit(_chart, _motion)

func offset_chart() -> Dictionary:
	return {} if navigation.browsing() else _chart

func _offset() -> void:
	if not _busy() and offset_requested.has_connections():
		suspend_for_mods()
		offset_requested.emit(offset_chart(), _motion)

func _mods() -> void:
	if not _suspended:
		menu_cue.emit(0)
		mod_requested.emit()

func _judgement() -> void:
	if not _suspended and judgement_requested.has_connections():
		suspend_for_mods()
		judgement_requested.emit(_chart, _motion)

func flash_speed() -> void:
	if not popups.visible and not artwork.viewing:
		bars.flash_speed(speed.caption())

func set_judgement(data: Dictionary) -> void:
	bars.set_judgement_caption(data.label)
	popups.show_od(data)

func suspend_for_mods() -> String:
	$Drop.Cancel()
	bars.query.release_focus()
	popups.close()
	process_mode = Node.PROCESS_MODE_DISABLED
	return _chart.get("title", "")

func show_mods(data: Dictionary) -> void:
	process_mode = Node.PROCESS_MODE_INHERIT
	_rate = data.rate
	var signature: String = data.get("fingerprint", str(_rate))
	if signature != _mod_signature:
		_mod_signature = signature
		bars.player.suspend()
	popups.show_rate(data)
	bars.show_mods(data, shortcuts)
	if _count and not _busy():
		_refresh()

func suspend() -> void:
	$Drop.Cancel()
	_suspended = true
	if _browser.managed:
		_catalog.CancelFilter()
		_catalog.StoreFocus()
	$Listen.stop()
	bars.player.suspend()
	_catalog.KeepCovers(PackedInt32Array(), -1)
	mouse_filter = MOUSE_FILTER_IGNORE
	process_mode = Node.PROCESS_MODE_DISABLED

func resume(exported := "") -> void:
	_suspended = false
	mouse_filter = MOUSE_FILTER_STOP
	process_mode = Node.PROCESS_MODE_INHERIT
	if exported.is_empty():
		_filter()
	else:
		_browser.scan(exported)

func _view() -> void:
	popups.close()
	bars.query.release_focus()
	artwork.toggle()
	_update_drag()

func _update_drag() -> void:
	carousel.allow_drag(not popups.visible and not artwork.viewing and not $LibraryPanel.visible)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		if artwork.viewing or (event.position.x > size.x * 0.30 and event.position.x < size.x * 0.54):
			_view()
		else:
			bars.query.release_focus()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or $Browse.visible or _suspended or $LibraryPanel.visible:
		return
	if artwork.viewing and event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_LEFT:
			_view()
		get_viewport().set_input_as_handled()
		return
	if event is InputEventMouseButton and event.pressed and not popups.visible and not artwork.viewing:
		if event.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
			var step := 1 if event.button_index == MOUSE_BUTTON_WHEEL_DOWN else -1
			if summary.can_scroll(event.position):
				summary.scroll(step)
			elif not info.scroll_scores(event.position, step):
				_song(step)
			get_viewport().set_input_as_handled()
		return
	if not (event is InputEventKey and event.pressed):
		return
	if artwork.viewing:
		if not event.echo and (event.keycode in [KEY_ESCAPE, KEY_ENTER, KEY_SPACE] or shortcuts.action(event, ["art"]) == "art"):
			_view()
	elif popups.visible:
		if event.keycode != KEY_ESCAPE:
			return
		popups.close()
	elif event.keycode == KEY_F and event.is_command_or_control_pressed():
		bars.query.grab_focus()
		bars.query.select_all()
	elif event.keycode == KEY_F5 and not event.echo and shortcuts.action(event, Profile.SELECT).is_empty():
		_studio()
	elif event.keycode == KEY_TAB:
		if not event.echo:
			_tab(navigation.return_shelf if navigation.shelf == Navigation.PACKS else Navigation.PACKS)
	elif bars.query.has_focus():
		if event.keycode == KEY_ESCAPE:
			_back()
		elif event.keycode in [KEY_ENTER, KEY_KP_ENTER]:
			bars.query.release_focus()
		elif event.keycode in [KEY_DOWN, KEY_UP]:
			_song(1 if event.keycode == KEY_DOWN else -1)
		else:
			return
	else:
		if event.echo and event.keycode not in [KEY_UP, KEY_DOWN, KEY_LEFT, KEY_RIGHT]:
			return
		match event.keycode:
			KEY_ESCAPE: _back()
			KEY_ENTER, KEY_KP_ENTER: _confirm()
			KEY_UP, KEY_PAGEUP: _song(-1)
			KEY_DOWN, KEY_PAGEDOWN: _song(1)
			KEY_LEFT:
				if navigation.browsing():
					_tab(navigation.return_shelf)
				else:
					_move(-1)
			KEY_RIGHT:
				if navigation.browsing():
					_open_pack()
				else:
					_move(1)
			KEY_SLASH: bars.query.grab_focus()
			KEY_F11: _fullscreen()
			KEY_SPACE: bars.player.toggle()
			_:
				match shortcuts.action(event, Profile.SELECT):
					"mods": _mods()
					"judgement": _judgement()
					"offset": _offset()
					"random": _random(event.shift_pressed)
					"like": _like()
					"art": _view()
					"mute": popups.mute()
					"playback": bars.player.toggle()
					"sources": popups.toggle("Sources")
					"":
						if event.unicode < 33 or event.is_command_or_control_pressed() or event.alt_pressed:
							return
						bars.query.grab_focus()
						bars.query.caret_column = bars.query.text.length()
						bars.query.insert_text_at_caret(String.chr(event.unicode))
						_browser.queue_filter(bars.query.text)
					_: return
	get_viewport().set_input_as_handled()
