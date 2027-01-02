extends Control
## The suspended song picker retains its own filters, focus and mod preferences.

signal closed
signal import_requested(identity: String, paths: PackedStringArray)
signal skins_requested(chart: Dictionary, motion: bool)
signal launch(index: int, details: Dictionary)

@onready var _header := $Frame/Header
@onready var _courses := $Frame/Courses
@onready var _detail := $Frame/Detail
@onready var _packs := $Frame/Packs
@onready var _manual := $Frame/Import
var returning := false
var _first := Vector2.ZERO
var _last := Vector2.ZERO
var _motion := false
var _focus := -1
var _practice_song := -1
var _transition: Tween
var _catalog: Node
var _downloader: Node
var _mods: Node
var _judge: Node
var _manual_scan := false
var _importing := false
var _downloaded_set := 0
var _import_message := ""

func _ready() -> void:
	$Frame/Back.pressed.connect(close)
	_header.back_requested.connect(close)
	_header.skins_requested.connect(_open_skins)
	_header.downloads_requested.connect(_packs.toggle)
	_packs.downloads_changed.connect(_header.set_downloads)
	_packs.downloads_changed.connect(_courses.download_count)
	_packs.illustration_changed.connect($Art.clear_focus)
	$Bridge.CoursesReady.connect(_loaded)
	$Bridge.RatingsReady.connect(_detail.show_ratings)
	$Bridge.CourseRatingReady.connect(_courses.show_rating)
	_packs.browse_changed.connect(_browse)
	_packs.imported.connect(_import)
	_packs.manual_requested.connect(_manual.offer)
	_packs.transfer_changed.connect(_manual.set_transferring)
	_manual.selected.connect(_import_files)
	_manual.rescan.connect(_rescan)
	$ScanProgress.timeout.connect(_progress)
	_header.width_changed.connect(_width)
	_header.filter_changed.connect(_filter)
	_courses.search_changed.connect(_filter)
	_courses.window_requested.connect(_read_window)
	_courses.selected.connect(_select)
	_detail.mod_requested.connect(_toggle)
	_detail.halo_requested.connect(_halo)
	_detail.play_requested.connect(_start)
	_detail.song_selected.connect(_select_song)
	$Art.thumbnail_ready.connect(_courses.jacket)
	resized.connect(_layout)
	_layout()

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	_first = first
	_last = last
	_layout()

func _layout() -> void:
	var available := size - _first - _last
	var zoom := maxf(0.1, minf(available.x / 1920.0, available.y / 1080.0))
	$Frame.size.x = available.x / zoom
	$Frame.scale = Vector2.ONE * zoom
	$Frame.position = _first + (available - $Frame.size * zoom) * 0.5

func bind_downloads(model: Node) -> void:
	_downloader = model

func open(catalog: Node, mods: Node, judge: Node, preview: Node, focus: int, motion: bool) -> void:
	_catalog = catalog
	_manual_scan = false
	_manual.set_available(false)
	_downloaded_set = 0
	_import_message = ""
	_mods = mods
	_judge = judge
	if _downloader:
		_packs.bind(_downloader, $Bridge, motion)
	_focus = focus
	preload("res://components/motion/preference.gd").apply(self, motion)
	_motion = motion
	$Frame/Back.motion = motion
	_header.reset(skins_requested.has_connections())
	$Audition.bind(preview, $Bridge)
	_courses.reset()
	_status("dan.scanning")
	_appear()
	$Bridge.OpenCourses(catalog, mods, judge)

func _open_skins() -> void:
	if returning or _importing or _packs.queue_open() or not skins_requested.has_connections():
		return
	# Keep the audition timer running while suspending course shortcuts and list gestures.
	set_process_input(false)
	$Frame.process_mode = Node.PROCESS_MODE_DISABLED
	skins_requested.emit(_detail.selected_song(), _motion)

func skins_closed() -> void:
	$Frame.process_mode = Node.PROCESS_MODE_INHERIT
	set_process_input(true)

func _appear() -> void:
	if _transition:
		_transition.kill()
	$Frame.process_mode = Node.PROCESS_MODE_INHERIT
	mouse_behavior_recursive = MOUSE_BEHAVIOR_INHERITED
	scale = Vector2.ONE
	modulate.a = 1.0
	$Art.bind(_catalog, _motion)
	_courses.motion = _motion
	show()
	$Frame.modulate.a = 1.0
	if _motion:
		_transition = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_transition.tween_property($Frame, "modulate:a", 1.0, 0.18).from(0.4)

func close() -> void:
	if returning or not visible or _importing or _manual.busy():
		return
	if _packs.back_to_local():
		return
	if _packs.active():
		_packs.show_queue()
		return
	_packs.release()
	_courses.set_downloads(false)
	$Bridge.CloseCourses()
	$Audition.clear()
	$Art.release()
	_hide_browser()
	_catalog = null
	_mods = null
	_judge = null
	closed.emit()

func _hide_browser() -> void:
	hide()
	_detail.clear()
	_courses.release()
	$Art.clear()

func _loaded(series: PackedStringArray, error: String) -> void:
	_importing = false
	if error:
		_status(error)
		return
	var connected := import_requested.has_connections()
	_manual.set_available(connected, connected and not _catalog.Folders().is_empty())
	var result := {}
	if _manual_scan:
		result = $Bridge.RecognizedCourses(_courses.query(), _header.keys, _header.selected_series())
		_downloaded_set = result.get("focus", 0)
		_focus = result.get("chart", -1)
		if result.get("outside", false):
			_header.reset_for_import(_downloaded_set < 0)
			_courses.reset()
	_courses.set_locked(false)
	_header.enable($Bridge.CourseSeries(_header.keys) if _downloaded_set or _manual_scan else series)
	_filter()
	if _manual_scan:
		_manual_scan = false
		_packs.restore_import(_downloaded_set, result.get("chart", -1) >= 0)
		_manual.report(result, _import_message, _catalog.DropAccepted)
	elif _downloaded_set and not $Bridge.HasCourses(_downloaded_set):
		var issue := "dan.bms_partial" if _downloaded_set < 0 else "dan.pack_invalid"
		_packs.show_problem(_import_message if _import_message else issue)
	_downloaded_set = 0

func _width(keys: int) -> void:
	_header.enable($Bridge.CourseSeries(keys))

func _rescan() -> void:
	_import_files(PackedStringArray())

func _import_files(paths: PackedStringArray) -> void:
	if _importing or returning:
		return
	_header.close_menu()
	if _packs.active():
		_packs.show_queue()
		return
	$Bridge.RememberCourses(_packs.inspecting())
	_import("@courses", 0, paths)

func _import(identity: String, set_id: int, paths := PackedStringArray()) -> void:
	_importing = true
	_manual.set_available(false)
	_manual_scan = identity == "@courses"
	_downloaded_set = set_id
	_packs.reset()
	_courses.set_downloads(false)
	$Bridge.CloseCourses()
	_courses.populate(0, -1)
	_courses.set_locked(true)
	_header.set_locked(true)
	_status("dan.scanning")
	$ScanProgress.start()
	_catalog.Scanned.connect(_scanned, CONNECT_ONE_SHOT)
	import_requested.emit(identity, paths)

func _progress() -> void:
	var count: int = _catalog.ScanCount()
	if count > 0:
		$Frame/Status.text = tr("library.scanning") % count

func _scanned(message: String) -> void:
	$ScanProgress.stop()
	$Frame/Status.text = tr("dan.scanning")
	_import_message = message
	$Bridge.OpenCourses(_catalog, _mods, _judge)

func _browse(opened: bool) -> void:
	_courses.set_downloads(opened)
	if opened:
		$Frame/Status.hide()
		$Audition.clear()
		_detail.clear()
	else:
		_courses.refresh()
		if _courses.selected_row() < 0:
			_status("dan.no_matches")

func _filter() -> void:
	if _importing:
		return
	var search: String = _courses.query()
	var keys: int = _header.keys
	var series: String = _header.selected_series()
	var found: Vector2i = $Bridge.FilterCourses(search, keys, series, _focus, _downloaded_set)
	_focus = -1
	_packs.filter(search, keys, series, found.x > 0)
	_courses.set_downloads(_packs.browsing())
	_courses.populate(found.x, found.y)
	if _packs.browsing():
		$Frame/Status.hide()
		_browse(true)
	elif not found.x:
		_status("dan.no_matches" if search or keys or series else "dan.empty")

func _read_window(first: int, limit: int) -> void:
	var rows: Array = $Bridge.ReadPage(first, limit, _courses.selected_row())
	$Art.prepare(rows)
	_courses.show_window(rows)

func _select(row: int) -> void:
	if _packs.browsing():
		return
	var data: Dictionary = $Bridge.InspectCourse(row)
	if data.is_empty():
		_status("issue.library.changed")
		return
	$Frame/Status.hide()
	_detail.present(data, _motion, _practice_song)
	_practice_song = -1

func _select_song(slot: int, song: Dictionary) -> void:
	$Art.select(song.index, song.has_art)
	$Audition.select(slot)

func _status(key: String) -> void:
	$Audition.clear()
	_detail.clear()
	$Art.clear()
	$Frame/Status.text = tr(key)
	$Frame/Status.show()

func _toggle(code: String) -> void:
	_detail.show_mods($Bridge.ToggleAllowed(code))
	_detail.show_ratings([])
	_courses.refresh_window()
	$Audition.refresh()

func _halo(active: bool) -> void:
	var data: Dictionary = $Bridge.ChooseHalo(active)
	if data.is_empty():
		_status("issue.library.changed")
	else:
		_detail.update_variant(data, _motion)

func _start(song: int, practice: bool) -> void:
	if returning or not visible or not _detail.visible:
		return
	if not _packs.select_local():
		return
	var details: Dictionary = $Bridge.StartCourse(song, practice)
	if not details.has("dan_ticket"):
		_status("issue.library.changed")
		return
	returning = true
	_practice_song = song if practice else -1
	$Audition.clear()
	$Art.release(details.index)
	if _motion:
		_depart()
	else:
		_hide_browser()
	launch.emit(details.index, details)

func _depart() -> void:
	# Reveal the live field underneath without intercepting its input.
	if _transition:
		_transition.kill()
	$Frame.process_mode = Node.PROCESS_MODE_DISABLED
	mouse_behavior_recursive = MOUSE_BEHAVIOR_DISABLED
	pivot_offset = size * 0.5
	_transition = create_tween().set_parallel().set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_IN_OUT)
	if _practice_song >= 0:
		_detail.confirm_practice(_practice_song, _transition)
	_transition.tween_property(self, "scale", Vector2.ONE * 1.035, 0.22)
	_transition.tween_property($Frame, "modulate:a", 0.0, 0.14).set_delay(0.025)
	_transition.tween_property(self, "modulate:a", 0.0, 0.17).set_delay(0.05)
	_transition.finished.connect(_hide_browser)

func next_stage(round_model: Node, retry: bool) -> Dictionary:
	return $Bridge.AdvanceCourse(round_model, retry) if returning else {}

func resume() -> void:
	if visible:
		_hide_browser()
	returning = false
	_appear()
	_courses.refresh()

func _input(event: InputEvent) -> void:
	if returning or _importing or _manual.busy() or not is_visible_in_tree() or _header.drop_down_open() or _packs.filter_open() or _packs.queue_open():
		return
	if event is InputEventPanGesture:
		if not _packs.pan(event):
			return
	elif event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_XBUTTON1:
			close()
		elif not _packs.wheel(event) and not _courses.wheel(event):
			return
	elif event is InputEventKey and event.pressed:
		if _courses.handle(event) or (not _courses.searching() and _packs.handle(event)):
			pass
		elif event.keycode == KEY_ESCAPE and not event.echo:
			close()
		elif not _detail.visible or not _detail.handle(event):
			return
	else:
		return
	get_viewport().set_input_as_handled()
