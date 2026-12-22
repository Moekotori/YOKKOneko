extends Control

signal chosen(index: int, details: Dictionary)
signal back
signal mod_requested
signal rate_requested(value: float)
signal level_changed(gain: float, muted: bool)
signal motion_changed(enabled: bool)
signal fullscreen_requested

const Profile := preload("res://app/shortcuts.gd")
var shortcuts := Profile.new()
const DEMOS := "res://assets/audio"
const BLUE := preload("res://assets/home/blue-signal.png")
const WATER := preload("res://assets/home/waterfall-cute.png")
const DEFAULT := preload("res://assets/home/seaside.png")
const ACTION := preload("res://pages/song_select/action.gd")
const PACKS := 3
@onready var bars := $Surface/Bars
@onready var carousel := $Surface/Carousel
@onready var info := $Surface/Details
@onready var summary := $Surface/PackSummary
@onready var popups := $Popovers
@onready var speed := $Popovers/Scroll/Speed
@onready var status := $Surface/Status
var _catalog: Node
var _preview: Node
var _skin: Dictionary = {}
var _motion := true
var _rate := 1.0
var _mod_signature := ""
var _loading := false
var _filtering := false
var _builtin := false
var _shelf := 0
var _pack := -1
var _pack_name := ""
var _pack_kind := 0
var _pack_query := ""
var _pack_keys := 0
var _pack_focus := -1
var _return_song := Vector2i(-1, -1)
var _return_search := ""
var _return_keys := 0
var _return_shelf := 0
var _target_chart := -1
var _from_packs := false
var _mode := 0
var _order := 0
var _count := 0
var _position := 0
var _level := 0
var _group: Dictionary = {}
var _chart: Dictionary = {}
var _history: Array[Vector2i] = []
var _visited := {}
var _focus: Tween
var _viewing := false
var _suspended := false
var _sample_notice: Callable

func bind_keys(profile: Profile) -> void:
	shortcuts = profile
	info.bind_keys(profile)
	bars.player.listen_hint = tr("select.listen") % profile.label("playback")
	$Surface/Bars/Header/Brand.tooltip_text = tr("select.art") % profile.label("art")
	$Surface/Bars/Header/Open.tooltip_text = tr("select.sources") % profile.label("sources")
	$Surface/Bars/Header/Volume.tooltip_text = tr("select.volume") % profile.label("mute")
	if not $Surface/Bars/Footer/Mods.active:
		$Surface/Bars/Footer/Mods.tooltip_text = tr("select.mods") % profile.label("mods")
	$Surface/Bars/Footer/Shuffle.tooltip_text = tr("select.shuffle") % [profile.label("random"), profile.label("random")]
	$Surface/Bars/Footer/Speed.tooltip_text = tr("select.speed") % [profile.label("slower"), profile.label("faster")]
	popups.bind_keys(profile)

func _ready() -> void:
	bind_keys(shortcuts)
	$Debounce.timeout.connect(_filter)
	$Listen.timeout.connect(_listen)
	$Browse.file_selected.connect(_scan)
	$Browse.dir_selected.connect(_scan)
	get_window().files_dropped.connect(_drop_chart)
	bars.query.text_changed.connect(_queue_filter)
	bars.shelf_changed.connect(_tab)
	bars.close_pack.connect(_close_pack)
	bars.keys_changed.connect(_keys)
	bars.player.move_requested.connect(_song)
	bars.player.pattern_loaded.connect(info.load_pattern)
	bars.player.playhead_changed.connect(_preview_tick)
	$Surface/Bars/Header/Open.pressed.connect(popups.toggle.bind("Sources"))
	$Surface/Bars/Header/Brand.pressed.connect(_view)
	$Surface/Bars/Header/Volume.pressed.connect(popups.toggle.bind("Sound"))
	$Surface/Bars/Header/Fullscreen.pressed.connect(_fullscreen)
	$Surface/Bars/Header/Settings.pressed.connect(popups.toggle.bind("Display"))
	$Surface/Bars/Search/Sort.pressed.connect(popups.toggle.bind("Sort"))
	$Surface/Bars/Footer/Back.pressed.connect(_back)
	$Surface/Bars/Footer/Mods.pressed.connect(_mods)
	$Surface/Bars/Footer/Shuffle.pressed.connect(_random.bind(false))
	$Surface/Bars/Footer/Speed.pressed.connect(popups.toggle.bind("Scroll"))
	$Surface/Bars/Footer/Start.pressed.connect(_confirm)
	$Surface/Bars/Footer/Start.disabled = true
	info.like_requested.connect(_like)
	summary.song_requested.connect(_open_pack)
	carousel.song_chosen.connect(_pick_card)
	carousel.play_requested.connect(_confirm)
	carousel.level_chosen.connect(_difficulty)
	carousel.step_requested.connect(_move)
	carousel.drag_requested.connect(_song)
	carousel.reset_requested.connect(_reset)
	popups.open_requested.connect(_browse)
	popups.sort_changed.connect(_sort)
	popups.rate_requested.connect(rate_requested.emit)
	popups.view_requested.connect(_view)
	popups.dim_changed.connect(func(value: float) -> void: $Tint.material.set_shader_parameter("dim", value))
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
	$Surface/Bars/Footer/Back.tooltip_text = "select.demo_exit"
	popups.preview_only()

func _set_motion(value: bool, save := true) -> void:
	_motion = value
	bars.motion = value
	$Cover.motion = value
	info.enable_motion(value)
	for button in find_children("*", "BaseButton", true, false):
		if button.get_script() == ACTION:
			button.motion = value
	$Glints.visible = value
	$Glints.emitting = value
	if save:
		motion_changed.emit(value)

func _volume(gain: float, muted: bool, save := true) -> void:
	$Surface/Bars/Header/Volume.set_icon("mute" if muted or gain == 0.0 else "volume")
	if save:
		level_changed.emit(gain, muted)

func _fullscreen() -> void:
	if fullscreen_requested.has_connections():
		fullscreen_requested.emit()
	else:
		get_window().mode = Window.MODE_WINDOWED if get_window().mode == Window.MODE_FULLSCREEN else Window.MODE_FULLSCREEN
	bars._clock()

func bind(catalog: Node, preview: Node = null, source := "") -> void:
	_catalog = catalog
	_preview = preview
	bars.player.bind(preview)
	info.enable_preview(preview != null)
	bars.enter()
	_catalog.Scanned.connect(_scanned)
	_catalog.Listed.connect(_listed)
	_catalog.CoverLoaded.connect(_cover_ready)
	_catalog.DetailsLoaded.connect(_details_ready)
	_scan(source if not source.is_empty() else DEMOS)

func _browse(source: int) -> void:
	if _sample_notice.is_valid():
		_sample_notice.call()
		return
	if source == 2:
		_scan(DEMOS)
		return
	var folder := source == 1
	$Browse.file_mode = FileDialog.FILE_MODE_OPEN_DIR if folder else FileDialog.FILE_MODE_OPEN_FILE
	$Browse.filters = PackedStringArray() if folder else PackedStringArray([
		"*.osu,*.osz,*.mc,*.mcz,*.qua,*.qp,*.sm,*.ssc,*.smzip,*.zip,client.realm,osu!.db,collection.db ; osu!mania / Malody / Quaver / Etterna",
		"*.osu,*.osz,client.realm,osu!.db,collection.db ; osu!mania",
		"*.mc,*.mcz ; Malody Key",
		"*.qua,*.qp ; Quaver",
		"*.sm,*.ssc,*.smzip,*.zip ; Etterna / StepMania"
	])
	$Browse.title = tr("select.browse") if folder else tr("select.file")
	$Browse.popup_centered()

func _drop_chart(paths: PackedStringArray) -> void:
	if _sample_notice.is_valid():
		return
	if paths.size() != 1 or not _catalog or _suspended or not is_visible_in_tree() or not can_process() or $Browse.visible:
		return
	popups.close()
	_scan(paths[0])

func _scan(path: String) -> void:
	_from_packs = _shelf == PACKS or path.get_file().to_lower() == 'collection.db'
	_pack = -1
	_pack_name = ""
	_pack_kind = 0
	_pack_focus = -1
	_pack_query = ""
	_pack_keys = 0
	_return_song = Vector2i(-1, -1)
	_return_search = ""
	_return_keys = 0
	_return_shelf = 0
	_loading = true
	_filtering = false
	_builtin = path == DEMOS
	$Listen.stop()
	$Debounce.stop()
	_history.clear()
	_group = {}
	_chart = {}
	_count = 0
	info.clear()
	summary.reset()
	carousel.clear()
	bars.player.suspend()
	if _preview:
		_preview.StopPreview()
	$Surface/Bars/Footer/Start.disabled = true
	_status("select.loading")
	_catalog.Scan(ProjectSettings.globalize_path(path))

func _scanned(message: String) -> void:
	_status(message)
	_loading = false
	bars.query.clear()
	_mode = 0
	_shelf = PACKS if _from_packs else 0
	_filter(-1)

func _status(message: String) -> void:
	status.text = message
	status.visible = message != ""
	status.tooltip_text = message

func _reset() -> void:
	if _browsing() and not _pack_kind and not _mode and not bars.query.text:
		popups.toggle("Sources")
		return
	bars.query.clear()
	_mode = 0
	if _browsing():
		_pack_kind = 0
	elif _pack < 0:
		_shelf = 0
	_filter()

func _queue_filter(_text: String) -> void:
	_filtering = true
	$Debounce.start()

func _tab(index: int) -> void:
	if index == _shelf:
		if _pack >= 0:
			_close_pack()
		return
	var changed_layer := _shelf == PACKS or index == PACKS
	if index == PACKS:
		_return_song = Vector2i(_group.get("id", -1), _chart.get("index", -1))
		_return_search = bars.query.text
		_return_keys = _mode
		_return_shelf = _shelf
	elif _browsing():
		_pack_focus = _group.get("id", _pack_focus)
		_pack_query = bars.query.text
		_pack_keys = _mode
	_pack = -1
	_pack_name = ""
	_shelf = index
	if changed_layer:
		bars.query.text = _pack_query if index == PACKS else _return_search
		_mode = _pack_keys if index == PACKS else _return_keys
		bars.query.release_focus()
		_filter(_pack_focus if index == PACKS else _return_song.x, _return_song.y)
	else:
		_filter()

func _browsing() -> bool:
	return _shelf == PACKS and _pack < 0

func _pick_card(row: int) -> void:
	if _busy():
		return
	if _browsing():
		_open_pack(-1, -1, row)
	elif row == _position and _group.count > 1:
		carousel.toggle_levels()
		_layout()
	else:
		_select(row)

func _open_pack(song := -1, chart := -1, row := -1) -> void:
	if not _browsing() or _busy() or not _count:
		return
	var current: Dictionary = _catalog.Row(row) if row >= 0 and row != _position else _group
	_pack = current.id
	_pack_name = current.title
	_pack_focus = _pack
	_pack_query = bars.query.text
	_pack_keys = _mode
	bars.query.release_focus()
	bars.query.clear()
	if song < 0:
		var first: Dictionary = _catalog.PackSongs(row if row >= 0 else _position, 1)[0]
		song = first.id
		chart = first.index
	_filter(song, chart)

func _close_pack() -> void:
	if _pack < 0:
		return
	_pack = -1
	_pack_name = ""
	bars.query.release_focus()
	bars.query.text = _pack_query
	_mode = _pack_keys
	_filter(_pack_focus)

func _keys(keys: int) -> void:
	_mode = keys
	_filter()

func _sort(order: int) -> void:
	if _browsing():
		_pack_kind = order
	else:
		_order = order
	_filter()

func _filter(target := -2, chart := -1) -> void:
	if not _catalog or _loading:
		return
	$Debounce.stop()
	_filtering = true
	var browsing := _browsing()
	var option := _pack_kind if browsing else _order
	bars.pack_mode(browsing, _pack_name)
	bars.filters(_shelf, _mode, option)
	popups.choices(browsing, option)
	_target_chart = _chart.get("index", -1) if target == -2 else chart
	if target == -2:
		target = _group.get("id", -1)
	_catalog.Filter(bars.query.text, _mode, _shelf, _order, target, _pack, _pack_kind)

func _listed(count: int, selected: int) -> void:
	_filtering = not $Debounce.is_stopped()
	_count = count
	_history.clear()
	_visited.clear()
	$Surface/Bars/Search/Matches.text = str(_count) if _shelf == PACKS or not bars.query.text.is_empty() else ""
	$Surface/Bars/Footer/Start.disabled = count == 0
	$Surface/Bars/Footer/Shuffle.disabled = count < 2
	if not count:
		carousel.empty_state(_browsing(), _browsing() and not _pack_kind and not _mode and not bars.query.text)
	_position = maxi(0, selected)
	_level = maxi(0, _catalog.FindLevel(_position, _target_chart)) if selected >= 0 else 0
	_refresh()

func _select(position_index: int, difficulty := 0) -> void:
	if _busy() or not _count:
		return
	bars.query.release_focus()
	if position_index == _position:
		return
	_position = position_index
	_level = difficulty
	_refresh()

func _difficulty(value: int) -> void:
	if _busy() or not _count or _level == value:
		return
	_level = value
	_refresh()

func _song(step: int) -> void:
	if _count > 1:
		_select(posmod(_position + step, _count))
	elif _count:
		_move(step)

func _move(step: int) -> void:
	if _busy() or not _count or _browsing():
		return
	carousel.expand_levels()
	_difficulty(posmod(_level + step, _group.count))

func _random(undo: bool) -> void:
	if _busy() or _count < 2:
		return
	if undo:
		if not _history.is_empty():
			var last: Vector2i = _history.pop_back()
			_select(last.x, last.y)
		return
	if _history.size() == 50:
		_history.pop_front()
	_history.push_back(Vector2i(_position, _level))
	_visited[_position] = true
	if _visited.size() == _count:
		_visited.clear()
		_visited[_position] = true
	var index := randi_range(0, _count - 1)
	while _visited.has(index):
		index = posmod(index + 1, _count)
	_select(index)

func _like() -> void:
	if _busy() or not _count or _browsing():
		return
	_group.liked = _catalog.ToggleLike(_position)
	info.liked(_group.liked, _motion)
	if _shelf == 1:
		_filter()

func _refresh() -> void:
	_group = _catalog.Row(_position) if _count else {}
	if _builtin and not _sample_notice.is_valid() and _count and _browsing():
		_group.title = "YOKKO Originals"
	_chart = _catalog.Level(_position, _level) if _count else {}
	_layout()
	$Listen.stop()
	var restart: bool = bars.player.prepare(_chart.get("index", -1), _count)
	if _count:
		_catalog.RequestDetails(_chart.index)
		_show_art(_chart)
		if restart:
			$Listen.start()
	else:
		if _preview:
			_preview.StopPreview()
		bars.player.select(-1, -1, 0.0)
		$Cover.request(-1, null, _skin.get("background", DEFAULT), false, 0.5)

func _layout() -> void:
	var active := _group.duplicate()
	var tracks: Array = []
	if _count and _browsing():
		tracks = _catalog.PackSongs(_position, summary.LIMIT)
	elif not _chart.is_empty():
		active.index = _chart.index
		active.title = _chart.title
		active.artist = _chart.artist
	carousel.present(_catalog, _count, _position, _level, active, _skin, _motion, _thumbnail, tracks)
	if tracks:
		info.hide()
		summary.present(_group, tracks, _thumbnail, _motion)
	else:
		if summary.visible:
			summary.reset()
		info.present(_catalog, _group, _chart, _rate, _motion)

func _resize() -> void:
	if is_node_ready() and _catalog and _count and not _busy():
		_layout.call_deferred()

func _listen() -> void:
	if _count and not _suspended:
		var wave := _wave(_chart)
		bars.player.select(_chart.index, wave, _chart.length)

func _preview_tick(seconds: float) -> void:
	if _motion and not _viewing and _count:
		if info.visible:
			info.tick(seconds)
		carousel.beat(seconds * maxf(_chart.bpm, 1.0) / 60.0)

func _wave(item: Dictionary) -> int:
	if _builtin:
		var song: String = item.get("cover_title", item.title)
		if song == "Blue Signal":
			return 0
		if song == "Waterfall":
			return 1
	return -1

func _thumbnail(data: Dictionary) -> Texture2D:
	return _art(data, false)

func _art(data: Dictionary, full: bool) -> Texture2D:
	var wave := _wave(data)
	if wave >= 0:
		return BLUE if wave == 0 else WATER
	return _catalog.Cover(data.index, full)

func _show_art(data: Dictionary) -> void:
	var texture := _art(data, true)
	$Cover.request(data.index, texture, _skin.get("background", DEFAULT),
		not texture and data.get("has_art", false), data.get("focus", 0.5))

func current_cover() -> Texture2D:
	return $Cover.current()

func _cover_ready(index: int, full: bool, texture: Texture2D) -> void:
	if _suspended or _loading:
		return
	if full:
		$Cover.loaded(index, texture)
	else:
		carousel.jacket(index, texture)
		if summary.visible:
			summary.jacket(index, texture)

func _details_ready(index: int) -> void:
	if _chart.get("index") == index and not _suspended and not _filtering:
		_chart = _catalog.Level(_position, _level)
		if not _browsing():
			info.present(_catalog, _group, _chart, _rate, _motion)

func apply_menu_skin(art: Dictionary) -> void:
	_skin = art
	$Surface/Bars/Footer/Back.picture = art.get("back")
	$Surface/Bars/Footer/Back.queue_redraw()
	if _count and not _suspended:
		_layout()
		_show_art(_chart)

func _busy() -> bool:
	return _loading or _filtering or _suspended

func _back() -> void:
	if _viewing:
		_view()
	elif popups.visible:
		popups.close()
	elif bars.query.has_focus() or bars.query.text:
		bars.query.release_focus()
		bars.query.clear()
		_filter()
	elif _pack >= 0:
		_close_pack()
	elif _browsing():
		_tab(_return_shelf)
	elif not _suspended:
		back.emit()

func _confirm() -> void:
	if _browsing():
		_open_pack()
		return
	if _count and not _busy():
		bars.query.release_focus()
		chosen.emit(_chart.index, _chart)

func _mods() -> void:
	if not _suspended:
		mod_requested.emit()

func suspend_for_mods() -> String:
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
	popups.show_rate(_rate, data.get("dynamic", false))
	$Surface/Bars/Footer/Speed.set_caption("%.2f×" % _rate)
	$Surface/Bars/Footer/Mods.active = not data.codes.is_empty()
	$Surface/Bars/Footer/Codes.text = data.codes
	$Surface/Bars/Footer/Mods.tooltip_text = data.details if data.codes else tr("select.mods") % shortcuts.label("mods")
	if _count and not _busy():
		_refresh()

func suspend() -> void:
	_suspended = true
	$Listen.stop()
	bars.player.suspend()
	_catalog.KeepCovers(PackedInt32Array(), -1)
	mouse_filter = MOUSE_FILTER_IGNORE
	process_mode = Node.PROCESS_MODE_DISABLED

func resume() -> void:
	_suspended = false
	mouse_filter = MOUSE_FILTER_STOP
	process_mode = Node.PROCESS_MODE_INHERIT
	_filter()

func _view() -> void:
	popups.close()
	bars.query.release_focus()
	_viewing = not _viewing
	_update_drag()
	$Cover.frame_artwork(_viewing)
	if _focus:
		_focus.kill()
	var amount := 0.0 if _viewing else 1.0
	$Surface.show()
	$Tint.show()
	if _motion:
		_focus = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_focus.tween_property($Surface, "modulate:a", amount, 0.26)
		_focus.tween_property($Tint, "modulate:a", amount, 0.26)
		if _viewing:
			_focus.chain().tween_callback($Surface.hide)
			_focus.tween_callback($Tint.hide)
	else:
		$Surface.modulate.a = amount
		$Tint.modulate.a = amount
		$Surface.visible = not _viewing
		$Tint.visible = not _viewing
	$Glints.visible = _motion and not _viewing
	$Glints.emitting = $Glints.visible

func _update_drag() -> void:
	carousel.allow_drag(not popups.visible and not _viewing)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		if _viewing or (event.position.x > size.x * 0.30 and event.position.x < size.x * 0.54):
			_view()
		else:
			bars.query.release_focus()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or $Browse.visible or _suspended:
		return
	if _viewing and event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_LEFT:
			_view()
		get_viewport().set_input_as_handled()
		return
	if event is InputEventMouseButton and event.pressed and not popups.visible and not _viewing:
		if event.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN]:
			var step := 1 if event.button_index == MOUSE_BUTTON_WHEEL_DOWN else -1
			if info.visible and $Surface/Details/Scores.get_global_rect().has_point(event.position):
				$Surface/Details/Scores.scroll(step)
			else:
				_song(step)
			get_viewport().set_input_as_handled()
		return
	if not (event is InputEventKey and event.pressed):
		return
	if _viewing:
		if not event.echo and (event.keycode in [KEY_ESCAPE, KEY_ENTER, KEY_SPACE] or shortcuts.action(event, ["art"]) == "art"):
			_view()
	elif popups.visible:
		if event.keycode != KEY_ESCAPE:
			return
		popups.close()
	elif event.keycode == KEY_F and event.is_command_or_control_pressed():
		bars.query.grab_focus()
		bars.query.select_all()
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
				if _browsing():
					_tab(_return_shelf)
				else:
					_move(-1)
			KEY_RIGHT:
				if _browsing():
					_open_pack()
				else:
					_move(1)
			KEY_TAB: _tab(_return_shelf if _shelf == PACKS else PACKS)
			KEY_SLASH: bars.query.grab_focus()
			KEY_F11: _fullscreen()
			KEY_SPACE: bars.player.toggle()
			_:
				match shortcuts.action(event, Profile.SELECT):
					"mods": _mods()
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
						_queue_filter(bars.query.text)
					_: return
	get_viewport().set_input_as_handled()
