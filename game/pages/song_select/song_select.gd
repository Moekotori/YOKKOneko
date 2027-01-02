extends Control

signal chosen(index: int, details: Dictionary)
signal back
signal online_requested(song: Dictionary)
signal score_mods_requested(preset: String)
signal clear_mods_requested
signal nsv_requested
signal sv_chart_changed(index: int)
signal mod_requested(motion: bool)
signal judgement_requested(chart: Dictionary, motion: bool)
signal chart_changed(chart: Dictionary)
signal offset_requested(chart: Dictionary, motion: bool)
signal star_system_requested(system: int)
signal edit_requested(index: int)
signal profile_requested(motion: bool)
signal downloads_requested(motion: bool)
signal dan_requested(index: int, motion: bool)
signal skins_dropped(paths: PackedStringArray)
signal skins_requested(chart: Dictionary, motion: bool)
signal rate_requested(value: float)
signal exact_rate_requested(value: float)
signal bpm_requested(source: float, target: float)
signal od_requested(value: float, automatic: bool)
signal level_changed(gain: float, muted: bool)
signal motion_changed(enabled: bool)
signal fullscreen_requested
signal settings_requested

const Profile := preload("res://app/shortcuts.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
var shortcuts := Profile.new()
const CatalogBrowser := preload("res://pages/song_select/catalog_browser.gd")
const ACTION := preload("res://pages/song_select/action.gd")
const Navigation := preload("res://pages/song_select/navigation.gd")
const UI := preload("res://pages/song_select/palette.gd")
const Shuffle := preload("res://pages/song_select/shuffle.gd")
const LIBRARY_ACTIVE_POLL := 0.10
@onready var _browse_delay: float = $Listen.wait_time
var _last_selection_ms := -1000
@onready var _library_idle_poll: float = $LibraryPoll.wait_time
@onready var artwork := $Artwork
@onready var bars := $Surface/Bars
@onready var carousel := $Surface/Carousel
@onready var info := $Surface/Details
@onready var replays := $Replays
@onready var _score_details := $ScoreReport
@onready var summary := $Surface/PackSummary
@onready var popups := $Popovers
@onready var speed := $Popovers/Scroll/Speed
@onready var status := $Surface/Status
var _catalog: Node
var _preview: Node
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
var _tools := preload("res://pages/song_select/selection_tools.gd").new()
var _removal := preload("res://pages/song_select/score_removal.gd").new()
var _practice := preload("res://pages/song_select/practice.gd").new()
var _pending_start := -1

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
	_browser.filter_requested.connect(_filter)
	$Listen.timeout.connect(_listen)
	_browser.scan_started.connect(_clear_selection)
	_browser.source_ready.connect(_source_ready)
	_browser.status_changed.connect(status.catalog)
	_browser.rating_progress.connect(bars.rating_progress)
	_browser.save_problem.connect(status.save_problem)
	_browser.replay_requested.connect(func(path: String) -> void: _import_replays(PackedStringArray([path])))
	_browser.replay_batch_requested.connect(_import_replays)
	replays.watch_requested.connect(_replay)
	replays.browse_requested.connect($Browse.choose_replays)
	replays.rankings_changed.connect(info.refresh_rankings)
	replays.notice.connect(status.notice)
	chart_changed.connect(replays.selection)
	info.watch_requested.connect(_watch_score)
	_browser.listed.connect(_listed)
	$Browse.file_selected.connect(_browser.open_file)
	$Browse.replays_selected.connect(_import_replays.bind(false))
	$Browse.folder_selected.connect(_browser.scan)
	$Library.scan_requested.connect(_browser.scan)
	$Library.mount_requested.connect(_browser.mount_libraries)
	$Library.add_requested.connect($Browse.choose.bind(6))
	$Tables.selected.connect(_table_chart)
	$Library.download_requested.connect(_downloads)
	$LibraryPoll.timeout.connect(_poll_library)
	$LibraryPanel.fit_safe_area(Vector2.ZERO, Vector2.ZERO, bars.header_height)
	$LibraryPanel.visibility_changed.connect(_update_drag)
	$Tools.visibility_changed.connect(_update_drag)
	_score_details.visibility_changed.connect(_update_drag)
	_tools.bind($Tools)
	_tools.like_requested.connect(_like)
	_tools.score_order_requested.connect(info.sort_scores)
	_tools.autoplay_requested.connect(_confirm.bind(true))
	_tools.practice_requested.connect(_open_practice)
	_tools.pattern_requested.connect(filter_pattern)
	_tools.ranges_requested.connect(_apply_ranges)
	_tools.chart_filter_requested.connect(navigation.set_chart_filter)
	_tools.overview_requested.connect(_open_overview)
	_tools.suggestions_requested.connect(_open_suggestions)
	_tools.score_filter_changed.connect(info.refresh_rankings)
	_tools.online_requested.connect(open_online)
	_tools.goals_requested.connect(_open_goals)
	_tools.sections_requested.connect(_open_sections)
	_tools.rotation_requested.connect(_rotate)
	info.overview_requested.connect(_open_overview)
	_tools.edit_requested.connect(edit_requested.emit)
	_practice.launch.connect(chosen.emit)
	_practice.save_range = info.start_pos.save
	info.start_pos.changed.connect(bars.player.show_marks)
	info.start_pos.practice_requested.connect(_start_saved_practice)
	bars.player.practice_requested.connect(_open_practice)
	_score_details.watch_requested.connect(_watch_score)
	popups.group_changed.connect(_group_by)
	_tools.collection_changed.connect(_collections_changed)
	_tools.sv_changed.connect(_sv_changed)
	bars.group_requested.connect(_groups)
	bars.options_requested.connect(_options)
	$Drop.Identified.connect(_identified)
	get_window().files_dropped.connect(_drop_chart)
	bars.query.text_changed.connect(_search_changed)
	bars.search.stars.changed.connect(_star_range_changed)
	bars.search.stars.committed.connect(_browser.commit_range)
	# Leave management before dispatching navigation. Header tools stay on this page.
	for action: Signal in [bars.close_pack, bars.dan_requested, bars.offset_requested,
			bars.profile_requested, bars.skins_requested, popups.view_requested]:
		action.connect($LibraryPanel.close)
	bars.shelf_changed.connect(_tab)
	bars.close_pack.connect(navigation.close_pack)
	info.bind_preview(bars.player)
	bars.player.progress_loaded.connect(_practice.load_progress)
	bars.player.practice_region.connect(_open_practice)
	bars.player.skills_loaded.connect(info.show_skills)
	bars.player.playhead_changed.connect(_preview_tick)
	bars.popup_requested.connect(_bar_popup)
	popups.anchor_sources(bars.source_button)
	popups.anchor_filters(bars.search)
	speed.visibility_changed.connect(func() -> void: bars.set_speed_open(speed.is_visible_in_tree()))
	bars.dan_requested.connect(_open_dan)
	bars.library_requested.connect(_toggle_library)
	artwork.viewing_changed.connect(_update_drag)
	hidden.connect(artwork.cancel_hold)
	bars.fullscreen_requested.connect(_fullscreen)
	bars.settings_requested.connect(_settings)
	bars.offset_requested.connect(_offset)
	bars.profile_requested.connect(_profile)
	bars.back_requested.connect(_back)
	bars.mods_requested.connect(_mods)
	bars.clear_mods_requested.connect(clear_mods_requested.emit)
	bars.nsv_requested.connect(func() -> void:
		if not _busy() and not navigation.browsing() and _chart.get("has_sv", false):
			nsv_requested.emit()
	)
	chart_changed.connect(_show_sv)
	bars.judgement_requested.connect(_judgement)
	bars.skins_requested.connect(_skins)
	bars.start_requested.connect(_play_selection)
	info.score_requested.connect(_score)
	info.score_menu_requested.connect(_open_score_menu)
	info.score_menu_invalidated.connect(popups.close_score_menu)
	info.score_menu_invalidated.connect(_removal.cancel)
	popups.score_menu.removal_requested.connect(_ask_removal)
	_removal.confirmed.connect(_remove_record)
	replays.record_removed.connect(_record_removed)
	popups.score_menu.score_requested.connect(_score)
	popups.score_menu.watch_requested.connect(_watch_score)
	popups.score_menu.actions.copy_mods.connect(score_mods_requested.emit)
	popups.score_menu.actions.rival_requested.connect(replays.rival)
	popups.score_menu.notice.connect(show_status)
	popups.score_menu.visibility_changed.connect(_update_drag)
	info.like_requested.connect(_like)
	info.credit_requested.connect(_filter_credit)
	summary.song_requested.connect(_open_pack)
	summary.window_changed.connect(_scroll_pack)
	carousel.song_chosen.connect(_pick_card)
	carousel.options_requested.connect(_options)
	carousel.level_chosen.connect(_pick_level)
	carousel.step_requested.connect(_move)
	carousel.drag_requested.connect(_drag_list)
	carousel.seek_requested.connect(_seek_list)
	carousel.window_changed.connect(_scroll_window)
	carousel.reset_requested.connect(_reset)
	popups.open_requested.connect(_browse)
	popups.sort_changed.connect(navigation.set_sort)
	popups.keys_changed.connect(navigation.set_keys)
	popups.scratch_changed.connect(navigation.set_scratch)
	popups.format_changed.connect(navigation.set_format)
	popups.chart_filter_changed.connect(navigation.set_chart_filter)
	popups.star_system_requested.connect(star_system_requested.emit)
	popups.rate_requested.connect(rate_requested.emit)
	popups.bpm_requested.connect(bpm_requested.emit)
	chart_changed.connect(popups.select_chart)
	popups.od_requested.connect(od_requested.emit)
	popups.display.cover_source = current_cover
	popups.view_requested.connect(_view)
	popups.menu_dim_changed.connect(artwork.set_dim)
	popups.motion_changed.connect(_set_motion)
	popups.volume_changed.connect(_volume)
	popups.visibility_changed.connect(_update_drag)
	popups.preplay.finished.connect(_preplay_finished)
	popups.preplay.action_requested.connect(_preplay_action)
	resized.connect(_resize)
	info.hide()

func configure(preferences: Dictionary) -> void:
	popups.settings(preferences)
	bars.update_clock()
	bars.player.pause_on_focus_loss = preferences.get("pause_on_focus_loss", false)
	_set_motion(preferences.motion, false)
	_volume(preferences.gain, preferences.muted, false)

func preview_only(notice: Callable) -> Control:
	_sample_notice = notice
	bars.preview_only()
	return $LibraryPanel

func _set_motion(value: bool, save := true) -> void:
	_motion = value
	preload("res://components/motion/preference.gd").apply(get_viewport(), value)
	if not value:
		$Launch.cancel()
		PageTurn.finish(self)
	bars.motion = value
	bars.player.motion = value
	artwork.set_motion(value)
	info.enable_motion(value)
	for button in find_children("*", "BaseButton", true, false):
		if button is ACTION:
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
	if not fullscreen_requested.has_connections():
		# The bare scene can also run without the shared settings drawer.
		var display := preload("res://app/display_settings.gd").new()
		add_child(display)
		fullscreen_requested.connect(display.toggle_fullscreen)
	fullscreen_requested.emit()
	bars.update_clock()

func _settings() -> void:
	if not settings_requested.has_connections():
		return
	$Drop.Cancel()
	popups.close()
	process_mode = Node.PROCESS_MODE_DISABLED
	settings_requested.emit()

func bind(catalog: Node, preview: Node = null, source := "", files := {}) -> void:
	_catalog = catalog
	_preview = preview
	bars.player.bind(preview)
	bars.set_actions(star_system_requested.has_connections(), profile_requested.has_connections(),
		offset_requested.has_connections())
	bars.set_dan(dan_requested.has_connections())
	if catalog.has_signal("StarsLoaded"):
		catalog.StarsLoaded.connect(_stars_loaded)
	info.enable_preview(preview != null)
	_browser.bind(catalog, navigation, $Debounce)
	artwork.bind(catalog)
	_catalog.CoverLoaded.connect(_cover_ready)
	_catalog.DetailsLoaded.connect(_details_ready)
	if _browser.managed:
		$Library.bind(_catalog, $LibraryPanel)
		replays.bind(_catalog, $Tools)
		info.bind_rankings(replays.standings)
		if _catalog.has_signal("LibraryUpdateAvailable"):
			_catalog.LibraryUpdateAvailable.connect(_poll_library)
		$LibraryPoll.timeout.connect(_browser.poll_progress)
	enter(source, files)

func enter(source: String, files: Dictionary) -> void:
	_suspended = false
	mouse_filter = MOUSE_FILTER_STOP
	process_mode = Node.PROCESS_MODE_INHERIT
	bars.enter()
	if _browser.managed:
		$LibraryPoll.start()
	_browser.start(source, files)

func park() -> void:
	$LibraryPoll.stop()
	_browser.cancel_queued()
	bars.query.release_focus()
	navigation.order = 0
	_clear_selection(true)
	status.reset()
	artwork.clear()

func can_sync_osu() -> bool:
	return _can_drop() and not _busy() and not popups.visible and _pending_start < 0

func mount_osu(path: String) -> void:
	_browser.mount_osu(PackedStringArray([path]))

func _bar_popup(panel: String) -> void:
	if $LibraryPanel.visible and panel == "Sources":
		$LibraryPanel.close()
	else:
		popups.toggle(panel)

func _toggle_library() -> void:
	if $LibraryPanel.visible:
		$LibraryPanel.close()
	else:
		manage_library()

func manage_library() -> void:
	popups.close()
	bars.query.release_focus()
	if _browser.managed:
		$Library.open()
	elif _sample_notice.is_valid():
		$LibraryPanel.present()

func _open_dan() -> void:
	if not _busy() and _catalog and dan_requested.has_connections():
		popups.close()
		bars.query.release_focus()
		dan_requested.emit(_chart.get("index", -1) if not navigation.browsing() else -1, _motion)

func _downloads() -> void:
	if not _busy() and downloads_requested.has_connections():
		if _browser.managed:
			_catalog.StoreFocus()
		suspend_for_mods()
		downloads_requested.emit(_motion)

func downloads_closed(browse: bool, identity: String) -> void:
	process_mode = Node.PROCESS_MODE_INHERIT
	if browse:
		_browser.scan("@downloads", false, identity)

func import_dan(identity: String, paths := PackedStringArray()) -> void:
	if identity == "@courses":
		_browser.import_courses(paths)
	else:
		_browser.scan("@downloads", true, identity)

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	$LibraryPanel.fit_safe_area(first, last, bars.header_height)
	_score_details.fit_safe_area(first, last)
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
		_browser.toggle_builtin()
		return
	if source == 3:
		if _browser.managed and not _busy():
			bars.query.release_focus()
			replays.open(_motion)
		return
	if source == 4:
		manage_library()
		return
	if source == 6:
		if not _busy() and _catalog:
			bars.query.release_focus()
			$Tables.open($Tools, _catalog, _motion)
		return
	$Browse.choose(source)

func focus_online_chart(index: int) -> void:
	_table_chart(index)

func can_open_online() -> bool:
	return is_visible_in_tree() and can_process() and not _busy() and not popups.visible \
		and not $Browse.visible and not artwork.viewing and _pending_start < 0

func open_online() -> void:
	suspend_for_mods()
	online_requested.emit(_chart)

func _table_chart(index: int) -> void:
	var group: int = _catalog.GroupFor(index)
	if group < 0:
		return
	navigation.begin_scan("")
	navigation.finish_scan()
	_filter(group, index)

func _drop_chart(paths: PackedStringArray) -> void:
	if paths and _can_drop():
		$Drop.Inspect(paths)

func _can_drop() -> bool:
	return _browser.managed and not popups.preplay.visible and not _score_details.visible and not _sample_notice.is_valid() and not _suspended \
		and is_visible_in_tree() and can_process() and not $Browse.visible and (not $Tools.visible or replays.editing())

func _identified(files: Dictionary) -> void:
	if not _can_drop():
		return
	if replays.editing():
		if files.replay and not files.songs:
			_import_replays(files.replays)
			return
		replays.close()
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
		show_status("library.unsupported")

func _import_replays(paths: PackedStringArray, direct := true) -> void:
	if not _suspended and _browser.managed:
		bars.query.release_focus()
		replays.import_files(paths, _motion, direct)

func _watch_score(path: String) -> void:
	if not _busy() and _chart.has("index"):
		_replay(path)

func _replay(path: String) -> void:
	if not _suspended:
		bars.query.release_focus()
		chosen.emit(_chart.get("index", -1), {"replay_path": path})

func _clear_selection(updating: bool) -> void:
	_score_details.close()
	replays.release()
	_pending_start = -1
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
	status.begin(updating)

func _source_ready(builtin: bool, group: int, chart: int) -> void:
	artwork.builtin = builtin
	popups.show_library_return(_browser.can_return_to_library)
	if _browser.managed:
		$LibraryPoll.start(LIBRARY_ACTIVE_POLL)
		if not _suspended:
			replays.schedule()
	if not _suspended:
		_filter(group, chart)

func show_status(message: String, fields: Array = []) -> void:
	status.present(message, fields)

func _reset() -> void:
	if navigation.unfiltered_collections():
		_tab(navigation.return_shelf)
		return
	navigation.reset()

func _groups() -> void:
	if not _busy():
		popups.toggle("Group")

func _group_by(kind: int) -> void:
	var focus := _browser.selection_or_target(_group, _chart)
	navigation.group_by(kind, focus.x, focus.y)

func _sv_changed() -> void:
	if bars.query.text.is_empty() and not navigation.chart_filters().has("sv"):
		_stars_loaded()
	else:
		_filter()

func _show_sv(chart: Dictionary) -> void:
	var available: bool = not navigation.browsing() and chart.get("has_sv", false)
	sv_chart_changed.emit(chart.index if available else -1)
	bars.show_nsv(available)

func update_scroll_mod(data: Dictionary) -> void:
	_mod_signature = data.fingerprint
	bars.show_mods(data, shortcuts)
	bars.player.refresh_scroll(_chart.get("index", -1))

func _collections_changed() -> void:
	if navigation.shelf == Navigation.COLLECTIONS and navigation.grouping == Navigation.COLLECTIONS:
		if navigation.pack >= 0:
			navigation.close_pack()
		else:
			_filter()

func _options(row := -1, level := -1) -> void:
	if _busy() or navigation.browsing():
		return
	if not _count:
		if _catalog and _catalog.has_method("ReadSkillRanges"):
			bars.query.release_focus()
			_tools.patterns_menu(_catalog, bars.query.text, navigation.mode, _motion, true, navigation.chart_filters())
		return
	if row >= 0:
		_select(row)
	if level >= 0:
		_difficulty(level)
	bars.query.release_focus()
	_tools.options(_catalog, _chart, _group.liked, _motion, edit_requested.has_connections(), info.score_order(),
			bars.query.text, navigation.chart_filters())

func _rotate() -> void:
	if not _busy() and not navigation.browsing() and _chart.has("index"):
		chosen.emit(_chart.index, _chart.merged({"rotation": true}))

func _open_sections() -> void:
	if _busy() or navigation.browsing() or not _catalog or not _catalog.has_method("ReadSkillRanges"):
		return
	if _chart.get("keys", 0) not in [4, 7]:
		return
	bars.query.release_focus()
	if not $Listen.is_stopped():
		$Listen.stop()
		_listen()
	var view := preload("res://pages/song_select/sections/sections.tscn").instantiate()
	view.seek.connect(bars.player.seek_seconds)
	view.practice.connect(_open_practice.bind(true))
	view.loop_requested.connect(_practice.start_range.bind(_chart, true))
	view.open($Tools, _catalog, _chart, _motion)

func _open_suggestions() -> void:
	if _busy() or navigation.browsing() or not _chart.has("index"):
		return
	var view := preload("res://pages/song_select/suggestions.tscn").instantiate()
	view.selected.connect(_select_suggestion)
	view.open($Tools, _catalog, _chart.index, _motion)

func _select_suggestion(index: int, rate: float) -> void:
	if _rate == rate:
		_filter(_catalog.GroupFor(index), index)
	else:
		_select_goal(index, rate)

func _open_goals() -> void:
	if _busy() or not _catalog or not _catalog.has_method("ReadSkillRanges"):
		return
	bars.query.release_focus()
	var view := preload("res://pages/song_select/goals/goals.tscn").instantiate()
	view.selected.connect(_select_goal)
	var index: int = _chart.get("index", -1) if _count and not navigation.browsing() else -1
	view.open($Tools, _catalog, index, _motion)

func _select_goal(index: int, rate: float) -> void:
	exact_rate_requested.emit(rate)
	_table_chart(index)

func _open_overview() -> void:
	if _busy() or navigation.browsing() or not _chart.has("index") or not _catalog.has_method("WithPattern"):
		return
	bars.query.release_focus()
	if not $Listen.is_stopped():
		$Listen.stop()
		_listen()
	var view := preload("res://pages/song_select/overview/overview.tscn").instantiate()
	view.seek.connect(bars.player.seek_seconds)
	view.practice.connect(_open_practice)
	view.open($Tools, _catalog, _chart, _motion)

func _start_saved_practice(span: Vector2i) -> void:
	if _busy() or navigation.browsing() or not _chart.has("index"):
		return
	bars.query.release_focus()
	_practice.start_range(span.x, span.y, _chart, true)

func _open_practice(first := -1.0, last := -1.0, end_ms := -1, loop := false) -> void:
	if _busy() or navigation.browsing() or not _chart.has("index"):
		return
	bars.query.release_focus()
	var level := _chart if end_ms < 0 else _chart.merged({"end_ms": end_ms}, true)
	var span: Vector2i = info.start_pos.span
	if first < 0 and span.x >= 0:
		first = span.x / 1000.0
		last = span.y / 1000.0 if span.y >= 0 else -1.0
		loop = span.y >= 0
	_practice.open($Tools, level, _motion, bars.player.progress_for(_chart.index), first, last, loop,
		_catalog.has_method("EditPractice"), bars.player, info.configure_practice)

func _open_score_menu(score: Dictionary, point: Vector2) -> void:
	if not _busy() and _chart.has("index"):
		get_viewport().gui_release_focus()
		popups.show_score_menu(score, _chart.index, _catalog, point)

func _ask_removal(row: Dictionary) -> void:
	if not _busy() and _chart.has("index"):
		_removal.ask($Tools, _chart, row, _score_details.player_name, _motion)

func _remove_record(index: int, row: Dictionary) -> void:
	if _browser.managed:
		replays.remove_record(index, row)
	elif _catalog.has_method("RemovePreviewScore"):
		_record_removed(_catalog.RemovePreviewScore(index, row))

func _record_removed(success: bool) -> void:
	if not success:
		show_status("select.delete_failed")
		return
	info.refresh_rankings()
	_filter()

func _score(score: Dictionary) -> void:
	if not _busy() and _count:
		get_viewport().gui_release_focus()
		_score_details.present(score, _chart, current_cover(), _catalog, _motion, popups.tuning)

func _tab(index: int) -> void:
	$LibraryPanel.close()
	var focus := _browser.selection_or_target(_group, _chart)
	navigation.switch_shelf(index, focus.x, focus.y)

func _pick_card(row: int) -> void:
	if _busy():
		return
	if navigation.browsing():
		_open_pack(-1, -1, row)
	elif row == _position and _group.get("standalone", false):
		_play_selection()
	elif row == _position:
		carousel.toggle_levels()
		_layout()
	else:
		_select(row)

func _adjacent_group(step: int) -> void:
	if _busy() or navigation.shelf != Navigation.COLLECTIONS:
		return
	if navigation.browsing():
		if _count:
			_open_pack(-1, -1, posmod(_position + step, _count))
	elif _catalog.has_method("AdjacentPack"):
		var group: Dictionary = _catalog.AdjacentPack(navigation.pack, step)
		if group:
			navigation.open_pack(group)
			_filter(-1, -1)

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

func _filter(target := Navigation.KEEP_FOCUS, chart := -1, start := -1) -> void:
	if not _catalog or _browser.loading:
		return
	# Enter belongs only to the query it confirmed, even if a new filter replaces it.
	_pending_start = start
	navigation.reconcile_filters()
	var browsing := navigation.browsing()
	bars.pack_mode(browsing, navigation.pack_name, navigation.grouping if navigation.shelf == Navigation.COLLECTIONS else 0,
			_browser.can_return_to_library)
	bars.filters(navigation.shelf, navigation.mode, navigation.order,
			navigation.pack >= 0 or navigation.shelf == 2, navigation.chart_format)
	bars.search.stars.present(navigation.star_limits, navigation.star_step)
	bars.search.select_scratch(navigation.scratch, navigation.supports_scratch())
	popups.show_chart_filters(navigation.chart_filters())
	if target == Navigation.KEEP_FOCUS and _count:
		target = _group.get("id", -1)
		chart = _chart.get("index", -1)
	# One filter can publish several usable pages before the ratings finish.
	carousel.cancel_drag()
	carousel.reset_browse()
	_browser.filter(navigation.search_text(), target, chart)

func _listed(count: int, selected: int, level: int) -> void:
	_count = count
	_shuffle.listed([navigation.shelf, navigation.grouping, navigation.pack, navigation.mode,
			navigation.order, navigation.search_text(), count])
	bars.listed(_count)
	if not count:
		carousel.empty_state(navigation.browsing() and navigation.grouping == Navigation.COLLECTIONS,
				navigation.unfiltered_collections())
	_position = selected
	_level = level
	_refresh(false, true)
	if _pending_start >= 0 and not _browser.filtering:
		var autoplay := _pending_start == 1
		_pending_start = -1
		_confirm(autoplay)

func _select(position_index: int, difficulty := -1, fold_levels := false) -> void:
	if _busy() or not _count:
		return
	bars.query.release_focus()
	carousel.reset_browse(fold_levels)
	if position_index == _position:
		if difficulty >= 0 and difficulty != _level:
			_difficulty(difficulty, true)
		else:
			_layout()
		return
	if difficulty < 0 and _catalog.has_method("Recommend") and not navigation.browsing():
		difficulty = _catalog.Recommend(position_index, _chart.get("keys", 0), _chart.get("level", 0.0))
	_position = position_index
	_level = maxi(0, difficulty)
	_refresh()

func _pick_level(value: int) -> void:
	if _busy() or not _count:
		return
	if value == _level:
		_play_selection()
	else:
		_difficulty(value, true)

func _difficulty(value: int, keep_scroll := false) -> void:
	if _busy() or not _count:
		return
	bars.query.release_focus()
	if not keep_scroll:
		carousel.reset_browse()
	if value == _level:
		_layout()
		return
	_level = value
	_refresh(true)

func _seek_list(fraction: float) -> void:
	if not _busy() and _count:
		carousel.seek(roundi(fraction * (_count - 1)), _position, _count)

func _drag_list(pixels: float) -> void:
	if not _busy() and _count:
		carousel.drag(pixels, _position, _count)

func _scroll_window() -> void:
	if not _browser.loading and not _browser.filtering and _count:
		_layout_list(false, true)

func _song(step: int, scrolling := false, factor := 1.0) -> void:
	if _busy() or not _count:
		return
	if scrolling:
		carousel.browse(step * factor, _position, _count)
	else:
		_select(posmod(_position + step, _count), -1, true)

func _edge(last: bool) -> void:
	if not _busy() and _count:
		var row := _count - 1 if last else 0
		_select(row, _catalog.Row(row).count - 1 if last and not navigation.browsing() else 0, true)

func _move(step: int) -> void:
	if _busy() or not _count:
		return
	if navigation.browsing() or (carousel.levels_folded and _count == 1):
		_song(step)
	elif not carousel.levels_folded and _level + step >= 0 and _level + step < _group.count:
		_difficulty(_level + step)
	else:
		var next := posmod(_position + step, _count)
		_select(next, 0 if step > 0 else _catalog.Row(next).count - 1, next != _position)

func _random(undo: bool) -> void:
	if _busy() or _count < 2:
		return
	var browsing := navigation.browsing()
	var target := _shuffle.previous(_catalog, browsing) if undo else _shuffle.next(
			_position, _position if browsing else _chart.index, _count)
	if target.x >= 0:
		_select(target.x, target.y, true)

func _like() -> void:
	if _busy() or not _count or navigation.browsing():
		return
	_group.liked = _catalog.ToggleLike(_position)
	info.liked(_group.liked, _motion)
	if navigation.shelf == 1:
		_filter()

func _refresh(difficulty_only := false, relisted := false) -> void:
	var previous := _group
	if not difficulty_only:
		_group = _catalog.Row(_position) if _count else {}
	var next: Dictionary = _catalog.Level(_position, _level) if _count else {}
	carousel.prepare_refresh(_count, difficulty_only, relisted and _count > 0 and not navigation.browsing()
			and next.index == _chart.get("index", -1))
	if _score_details.visible and next.get("index", -1) != _chart.get("index", -1):
		$Tools.close()
		_score_details.close()
	# A narrower list can keep exactly the same difficulty. Leave its detail
	# request, preview timer and loaded pattern alone while updating the cards.
	if relisted and _count and info.visible and not navigation.browsing() and next == _chart \
			and previous.get("liked") == _group.get("liked") \
			and (not $Listen.is_stopped() or bars.player.is_selected(next.index)):
		_layout_list()
		return
	_chart = next
	chart_changed.emit(_chart)
	if _browser.managed and _count and not navigation.browsing():
		_catalog.Remember(_chart.index)
	_layout(difficulty_only)
	$Listen.stop()
	var restart: bool = bars.player.prepare(_chart.get("index", -1))
	if restart or not _count:
		bars.clear_rating()
	if _count:
		_show_rating()
		_catalog.RequestDetails(_chart.index)
		artwork.present(_chart)
		if restart:
			var now := Time.get_ticks_msec()
			var browsing := now - _last_selection_ms < _browse_delay * 1000
			_last_selection_ms = now
			$Listen.start(_browse_delay if browsing else 0.07)
	else:
		if _preview:
			_preview.StopPreview()
		bars.player.select(-1, -1, 0.0)
		artwork.clear()
	popups.display.refresh_cover()

func _scroll_pack() -> void:
	if _busy() or not navigation.browsing() or not _count:
		return
	var tracks: Array = _catalog.PackSongs(_position, summary.LIMIT, summary.start_for(_group))
	carousel.retain_covers(_catalog, _group.index, tracks)
	summary.present(_group, tracks, artwork.thumbnail, _motion)

func _layout_list(difficulty_only := false, scrolling := false) -> Array:
	var active := _group.duplicate()
	var tracks: Array = []
	if _count and navigation.browsing():
		tracks = _catalog.PackSongs(_position, summary.LIMIT, summary.start_for(_group))
	elif not _chart.is_empty():
		active.index = _chart.index
		active.title = _chart.title
		active.artist = _chart.artist
	if not difficulty_only or not carousel.select_difficulty(_catalog, _level, active, _chart, artwork.thumbnail):
		carousel.present(_catalog, _count, _position, _level, active, _motion, artwork.thumbnail, tracks, scrolling)
	return tracks

func _layout(difficulty_only := false) -> void:
	var tracks := _layout_list(difficulty_only)
	if not difficulty_only and _count and is_visible_in_tree() and not _suspended \
			and ((tracks and info.visible) or (not tracks and summary.visible)):
		PageTurn.section(self, _motion, info.visible)
	if tracks:
		info.hide()
		summary.present(_group, tracks, artwork.thumbnail, _motion)
	else:
		if summary.visible:
			summary.reset(false)
		info.present(_catalog, _group, _chart, _rate, _motion)

func _resize() -> void:
	if is_node_ready() and _catalog and _count and not _busy():
		_layout.call_deferred()

func _listen() -> void:
	if _count and not _suspended:
		var wave: int = artwork.wave(_chart)
		bars.player.select(_chart.index, wave, _chart.length)

func _preview_tick(seconds: float) -> void:
	if _motion and not artwork.viewing and not _score_details.visible and _count:
		if info.visible:
			info.tick(seconds)
		carousel.beat(seconds * maxf(_chart.bpm, 1.0) / 60.0)

func current_cover() -> Texture2D:
	return $Cover.current()

func current_bpm() -> float:
	return 0.0 if navigation.browsing() else _chart.get("bpm", 0.0)

func chart_cover(index: int, title: String) -> Texture2D:
	var ready_cover: Texture2D = $Cover.resolved_for(index)
	return ready_cover if ready_cover else artwork.texture_for({"index": index, "title": title}, true)

func _cover_ready(index: int, full: bool, texture: Texture2D) -> void:
	if _suspended or _browser.loading:
		return
	if full:
		$Cover.loaded(index, texture)
		popups.display.refresh_cover()
		_score_details.set_cover(index, texture)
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

func _busy() -> bool:
	return _browser.loading or _browser.filtering or _suspended or $LibraryPanel.visible or $Tools.visible or _score_details.visible

func _back() -> void:
	_pending_start = -1
	if artwork.viewing:
		_view()
	elif popups.visible:
		popups.close()
	elif not bars.query.has_focus() and info.visible and (info.collapse_panel() or info.start_pos.cancel()):
		return
	elif bars.query.has_focus() or bars.query.text:
		bars.query.release_focus()
		if bars.query.text:
			bars.query.clear()
			_filter()
	elif navigation.pack >= 0:
		navigation.close_pack()
	elif navigation.browsing():
		_tab(navigation.return_shelf)
	elif _browser.can_return_to_library and not _suspended:
		_browser.toggle_builtin()
	elif not _suspended:
		back.emit()

func _filter_credit(field: String, value: String) -> void:
	if _busy() or navigation.browsing():
		return
	var query := '%s=="%s"' % [field, value.replace('"', '""')]
	_apply_ranges("" if bars.query.text == query else query)

func filter_pattern(label: String, keys := 0) -> void:
	if not _catalog or not _catalog.has_method("WithPattern"):
		return
	_apply_ranges(_catalog.WithPattern(bars.query.text, label), keys)

func _apply_ranges(query: String, keys := 0) -> void:
	bars.query.text = query
	bars.query.release_focus()
	_pending_start = -1
	if keys in [4, 7]:
		navigation.set_keys(keys)
	else:
		_filter()

func _search_changed(value: String) -> void:
	_pending_start = -1
	_browser.queue_filter(value)

func _star_range_changed(limits: Vector2i) -> void:
	_pending_start = -1
	navigation.star_limits = limits
	_browser.queue_filter(bars.query.text, true)

func _play_selection() -> void:
	# Snapshot the modifier before a pending search can outlive the click.
	_confirm(Input.is_key_pressed(KEY_META if OS.has_feature("macos") else KEY_CTRL))

func _confirm(autoplay := false, expand_folded := false) -> void:
	if _browser.filtering and not _browser.loading:
		if _browser.has_queued_filter():
			_filter(Navigation.KEEP_FOCUS, -1, int(autoplay))
		else:
			_pending_start = int(autoplay)
		return
	if navigation.browsing():
		_open_pack()
		return
	if _count and not _busy():
		bars.query.release_focus()
		if expand_folded and not autoplay and carousel.levels_folded and _group.count > 1:
			_pick_card(_position)
			return
		if not autoplay and popups.offer_options(_chart):
			return
		chosen.emit(_chart.index, _chart.merged({"autoplay": true}) if autoplay else _chart)

func _preplay_finished(start: bool) -> void:
	# A rate edit may be refreshing star ratings. The confirmed chart remains
	# valid until a new selection arrives, and suspend() cancels that filter.
	if start and _count and not _browser.loading and not _suspended and is_visible_in_tree() and can_process():
		chosen.emit(_chart.index, _chart)

func _preplay_action(action: String) -> void:
	match action:
		"options": _settings()
		"skins": _skins()
		_: _bound_action(action)

func ratings_changed(system: int) -> void:
	navigation.set_rating_system(system)
	bars.clear_rating()
	if _catalog and not _suspended:
		_filter()

func _stars_loaded() -> void:
	if not _count or _suspended or _browser.loading or _browser.filtering:
		return
	var had_sv: bool = _chart.get("has_sv", false)
	_chart = _catalog.Level(_position, _level)
	if had_sv != _chart.get("has_sv", false):
		_show_sv(_chart)
	_show_rating()
	if not navigation.browsing():
		_group = _catalog.Row(_position)
		info.update_stars(_chart)
		carousel.update_stars(_catalog, _position, _level)

func _show_rating() -> void:
	if not _chart.get("star_system", ""):
		bars.clear_rating()
		return
	var title := "%s  %s" % [_chart.star_system, UI.rating_text(_chart)]
	if _chart.source_level > 0:
		title += "    ·    %s  %.2f" % [_chart.source_unit, _chart.source_level]
	if _chart.nps > 0:
		title += "\n" + tr("studio.density") % [_chart.nps, _chart.jacks * 100, _chart.chords * 100, _chart.ln_ratio * 100]
	bars.show_rating(_chart, title)

func set_avatar(texture: Texture2D) -> void:
	bars.set_avatar(texture)
	info.set_avatar(texture)

func set_player_name(value: String) -> void:
	_score_details.player_name = value
	bars.set_player_name(value)
	info.set_player_name(value)

func _profile() -> void:
	if not _busy():
		suspend_for_mods()
		profile_requested.emit(_motion)

func offset_chart() -> Dictionary:
	return {} if navigation.browsing() else _chart

func _offset() -> void:
	if not _busy() and offset_requested.has_connections():
		suspend_for_mods()
		offset_requested.emit(offset_chart(), _motion)

func _mods() -> void:
	if not _suspended:
		mod_requested.emit(_motion)

func _judgement() -> void:
	if not _suspended and judgement_requested.has_connections():
		suspend_for_mods()
		judgement_requested.emit(_chart, _motion)

func _skins() -> void:
	if not _suspended and skins_requested.has_connections():
		suspend_for_mods()
		skins_requested.emit(offset_chart(), _motion)

func flash_speed() -> void:
	if not popups.visible and not artwork.viewing:
		bars.flash_speed(speed.caption())

func set_judgement(data: Dictionary) -> void:
	bars.set_judgement_caption(data.label)
	info.set_judgement(data)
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

func launch() -> void:
	if _motion:
		$Launch.start()

func suspend(keep_music := false) -> void:
	popups.preplay.cancel()
	_score_details.close()
	replays.park()
	$Drop.Cancel()
	# A quick return can precede the first preview debounce. Prefer an already audible track.
	if keep_music and _preview and not $Listen.is_stopped() and not _preview.Busy() and _preview.Duration() <= 0:
		_listen()
	_suspended = true
	_browser.cancel_queued()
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
	replays.schedule()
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

func _update_drag() -> void:
	var modal: bool = $LibraryPanel.visible or _score_details.visible or popups.preplay.visible or popups.score_menu.visible
	$Surface.focus_behavior_recursive = FOCUS_BEHAVIOR_DISABLED if modal else FOCUS_BEHAVIOR_INHERITED
	var overlay: bool = popups.visible or $LibraryPanel.visible or $Tools.visible or _score_details.visible
	if overlay:
		artwork.cancel_hold()
	var covered: bool = overlay or artwork.viewing
	if covered:
		_pending_start = -1
	carousel.allow_drag(not covered)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		bind_keys(shortcuts)
		_show_rating()
		if navigation.pack >= 0:
			bars.pack_mode(false, navigation.pack_name, navigation.grouping)
		elif navigation.browsing() and _count and not _busy():
			_group = _catalog.Row(_position)
			_layout()
	if what in [NOTIFICATION_DISABLED, NOTIFICATION_APPLICATION_FOCUS_OUT,
			NOTIFICATION_WM_WINDOW_FOCUS_OUT, NOTIFICATION_APPLICATION_PAUSED]:
		_pending_start = -1
		if is_node_ready():
			artwork.cancel_hold()
			carousel.cancel_drag()

func _gui_input(event: InputEvent) -> void:
	if not (event is InputEventMouseButton and event.pressed and not event.canceled):
		return
	var point: Vector2 = get_global_transform() * event.position
	if event.button_index == MOUSE_BUTTON_LEFT:
		bars.query.release_focus()
		if event.device != InputEvent.DEVICE_ID_EMULATION and not _busy() and not popups.visible \
				and not carousel.get_global_rect().has_point(point):
			artwork.hold(point)
	elif event.button_index == MOUSE_BUTTON_RIGHT and not _busy():
		carousel.begin_seek(point)

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or $Browse.visible or _suspended:
		return
	if $LibraryPanel.visible:
		if popups.visible and event is InputEventKey and event.pressed and event.keycode == KEY_ESCAPE:
			get_viewport().set_input_as_handled()
			if not event.echo:
				popups.close()
		return
	if event is InputEventKey and event.pressed and popups.handle_speed_key(event, shortcuts):
		get_viewport().set_input_as_handled()
		return
	if popups.preplay.visible:
		popups.preplay.handle(event, shortcuts)
		return
	if event is InputEventKey and info.start_pos.is_expanded():
		var focus := get_viewport().gui_get_focus_owner()
		if focus is LineEdit and info.start_pos.is_ancestor_of(focus):
			return
	if _score_details.visible and not $Tools.visible:
		if _score_details.handle(event):
			get_viewport().set_input_as_handled()
		return
	if event is InputEventMouseButton and event.pressed and not event.canceled:
		var mouse_action := shortcuts.selection_action(event)
		if mouse_action and not $Tools.visible and not popups.visible and not artwork.viewing:
			if event.button_index == MOUSE_BUTTON_LEFT and get_viewport().gui_get_hovered_control() is BaseButton:
				return
			match mouse_action:
				"options": _settings()
				"download": _downloads()
				"profile": _profile()
				"mute": popups.mute()
				_: _bound_action(mouse_action)
			get_viewport().set_input_as_handled()
			return
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_XBUTTON1:
		if $Tools.visible:
			$Tools.close()
		else:
			_back()
		get_viewport().set_input_as_handled()
		return
	if $Tools.visible:
		if event is InputEventKey and event.pressed and not event.echo and (event.keycode == KEY_F3 or shortcuts.selection_action(event) == "beatmap_options"):
			$Tools.close()
			get_viewport().set_input_as_handled()
		return
	if artwork.viewing and event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_LEFT:
			_view()
		get_viewport().set_input_as_handled()
		return
	if event is InputEventPanGesture and not popups.visible and not artwork.viewing:
		if not _busy() and _count and event.delta.y and carousel.get_global_rect().has_point(event.position):
			carousel.cancel_drag()
			carousel.pan(event.delta.y * 0.25, _position, _count)
			get_viewport().set_input_as_handled()
		return
	if event is InputEventMouseButton and event.pressed and not popups.visible and not artwork.viewing:
		if event.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
			carousel.cancel_drag()
			var step := 1 if event.button_index == MOUSE_BUTTON_WHEEL_DOWN else -1
			if summary.can_scroll(event.position):
				summary.scroll(step)
			elif not info.scroll_scores(event.position, step):
				_song(step, true, event.factor if event.factor > 0 else 1.0)
			get_viewport().set_input_as_handled()
		return
	if not (event is InputEventKey and event.pressed):
		return
	if event.keycode == KEY_ESCAPE and event.echo:
		get_viewport().set_input_as_handled()
		return
	var bound := shortcuts.selection_action(event)
	var gain_key: bool = bound in ["volume_up", "volume_down"] or (event.alt_pressed and event.keycode in [KEY_UP, KEY_DOWN] and not bound)
	if Profile.settings_shortcut(event) or bound == "options":
		if not event.echo:
			_settings()
	elif artwork.viewing:
		if not event.echo and (event.keycode in [KEY_ESCAPE, KEY_ENTER, KEY_SPACE] or bound == "art"):
			_view()
	elif not bound and event.get_modifiers_mask() == KEY_MASK_SHIFT and event.keycode in [KEY_F3, KEY_F4] \
			and not popups.visible and not get_viewport().gui_get_focus_owner() is LineEdit:
		if not event.echo:
			speed.nudged.emit(-1 if event.keycode == KEY_F3 else 1)
			flash_speed()
	elif popups.visible and not (popups.sound_open() and (bound == "mute" or gain_key)):
		if event.keycode != KEY_ESCAPE:
			return
		popups.close()
	elif event.keycode == KEY_HOME and event.alt_pressed:
		if not event.echo:
			back.emit()
	elif event.keycode == KEY_D and event.get_modifiers_mask() == KEY_MASK_ALT and dan_requested.has_connections():
		if not event.echo:
			_open_dan()
	elif bound in ["download", "profile", "mute"]:
		if not event.echo:
			match bound:
				"download": _downloads()
				"profile":
					if profile_requested.has_connections():
						_profile()
				"mute": popups.mute()
	elif bound and not bars.query.has_focus() and not (event.keycode == KEY_BACKSPACE and bars.query.text):
		if not event.echo or bound in ["rate_up", "rate_down", "volume_up", "volume_down", "prev_set", "next_set"]:
			_bound_action(bound)
	elif event.keycode == KEY_J and event.is_command_or_control_pressed():
		if not event.echo:
			_open_sections()
	elif event.keycode == KEY_G and event.is_command_or_control_pressed():
		if not event.echo:
			_open_goals()
	elif event.keycode == KEY_F and event.is_command_or_control_pressed():
		bars.query.grab_focus()
		bars.query.select_all()
	elif event.keycode == KEY_V and event.is_command_or_control_pressed() and not bars.query.has_focus():
		_insert_search(DisplayServer.clipboard_get().strip_edges())
	elif bars.query.has_focus() and bars.query.has_ime_text():
		return
	elif gain_key:
		popups.adjust_gain(1 if bound == "volume_up" or (not bound and event.keycode == KEY_UP) else -1)
	elif event.keycode in [KEY_UP, KEY_DOWN] and event.is_command_or_control_pressed():
		rate_requested.emit(snappedf(_rate + (0.05 if event.keycode == KEY_UP else -0.05), 0.05))
	elif event.keycode in [KEY_LEFT, KEY_RIGHT] and event.shift_pressed and not bars.query.has_focus() and navigation.shelf == Navigation.COLLECTIONS:
		_adjacent_group(1 if event.keycode == KEY_RIGHT else -1)
	elif event.keycode in [KEY_ENTER, KEY_KP_ENTER] and event.shift_pressed and navigation.shelf == Navigation.COLLECTIONS:
		if not event.echo:
			if navigation.browsing():
				_confirm()
			else:
				navigation.close_pack()
	elif event.keycode in [KEY_ENTER, KEY_KP_ENTER]:
		if not event.echo:
			_confirm(event.is_command_or_control_pressed(), true)
	elif event.keycode == KEY_ESCAPE:
		_back()
	elif event.keycode in [KEY_UP, KEY_DOWN]:
		_move(1 if event.keycode == KEY_DOWN else -1)
	elif event.keycode in [KEY_PAGEUP, KEY_PAGEDOWN]:
		var step: int = carousel.page_step() * (1 if event.keycode == KEY_PAGEDOWN else -1)
		if _count:
			_select(clampi(_position + step, 0, _count - 1), -1, true)
	elif event.keycode in [KEY_HOME, KEY_END] and not bars.query.has_focus():
		_edge(event.keycode == KEY_END)
	elif event.keycode == KEY_F3 and bound.is_empty():
		if not event.echo:
			_options()
	elif event.keycode == KEY_F5 and not event.echo and bound.is_empty():
		_open_practice()
	elif bars.query.has_focus() and event.keycode not in [KEY_F1, KEY_F2, KEY_F11]:
		return
	else:
		if event.echo and event.keycode not in [KEY_LEFT, KEY_RIGHT]:
			return
		match event.keycode:
			KEY_LEFT: _song(-1)
			KEY_RIGHT: _song(1)
			KEY_F11: _fullscreen()
			KEY_SPACE: bars.player.toggle()
			KEY_BACKSPACE:
				if bars.query.text:
					bars.query.grab_focus()
					bars.query.caret_column = bars.query.text.length()
					bars.query.delete_char_at_caret()
				else:
					clear_mods_requested.emit()
			_:
				if bound:
					_bound_action(bound)
				elif event.unicode >= 33 and not event.is_command_or_control_pressed() and not event.alt_pressed:
					_insert_search(String.chr(event.unicode))
				else:
					return
	get_viewport().set_input_as_handled()

func _bound_action(action: String) -> void:
	match action:
		"mods": _mods()
		"startpos":
			if not _busy() and not navigation.browsing() and _chart.has("index"):
				info.start_pos.mark(bars.player.mark_time(_chart.index))
		"judgement": _judgement()
		"offset": _offset()
		"random", "undo_random": _random(action == "undo_random")
		"like": _like()
		"art": _view()
		"playback": bars.player.toggle()
		"previous", "prev_set": _song(-1)
		"next", "next_set": _song(1)
		"go_home": back.emit()
		"nav_back": _back()
		"volume_up", "volume_down": popups.adjust_gain(1 if action == "volume_up" else -1)
		"sources": popups.toggle("Sources")
		"beatmap_options": _options()
		"clear_mods": clear_mods_requested.emit()
		"rate_up", "rate_down":
			rate_requested.emit(snappedf(_rate + (0.05 if action == "rate_up" else -0.05), 0.05))

func _insert_search(value: String) -> void:
	bars.query.grab_focus()
	bars.query.caret_column = bars.query.text.length()
	bars.query.insert_text_at_caret(value)
	_search_changed(bars.query.text)
