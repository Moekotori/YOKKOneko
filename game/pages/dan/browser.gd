extends Control
## The suspended song picker retains its own filters, focus and mod preferences.

signal closed
signal launch(index: int, details: Dictionary)

@onready var _courses := $Frame/Courses
@onready var _detail := $Frame/Detail
var returning := false
var _first := Vector2.ZERO
var _last := Vector2.ZERO
var _motion := false
var _focus := -1
var _practice_song := -1
var _transition: Tween
var _catalog: Node

func _ready() -> void:
	$Frame/Back.pressed.connect(close)
	$Frame/Brand.pressed.connect(close)
	$Bridge.CoursesReady.connect(_loaded)
	_courses.filter_changed.connect(_filter)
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

func open(catalog: Node, mods: Node, judge: Node, preview: Node, focus: int, motion: bool) -> void:
	_catalog = catalog
	_focus = focus
	_motion = motion
	$Frame/Back.motion = motion
	$Frame/Brand.motion = motion
	$Audition.bind(preview, $Bridge)
	_courses.reset()
	_status("dan.scanning")
	_appear()
	$Bridge.OpenCourses(catalog, mods, judge)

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
	if returning or not visible:
		return
	$Bridge.CloseCourses()
	$Audition.clear()
	$Art.release()
	_hide_browser()
	_catalog = null
	closed.emit()

func _hide_browser() -> void:
	hide()
	_detail.clear()
	_courses.release()
	$Art.clear()

func _loaded(series: PackedStringArray, error: String) -> void:
	if error:
		_status(error)
		return
	_courses.enable(series)
	_filter("", 0, "")

func _filter(search: String, keys: int, series: String) -> void:
	var found: Vector2i = $Bridge.FilterCourses(search, keys, series, _focus)
	_focus = -1
	_courses.populate(found.x, found.y)
	if not found.x:
		_status("dan.no_matches" if search or keys or series else "dan.empty")

func _read_window(first: int, limit: int) -> void:
	var rows: Array = $Bridge.ReadPage(first, limit)
	$Art.prepare(rows)
	_courses.show_window(rows)

func _select(row: int) -> void:
	var data: Dictionary = $Bridge.InspectCourse(row)
	if data.is_empty():
		_status("issue.library.changed")
		return
	$Frame/Status.hide()
	if _practice_song >= 0 and _practice_song < data.songs.size():
		data.next = _practice_song
	_practice_song = -1
	_detail.present(data, _motion)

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

func resume() -> void:
	if visible:
		_hide_browser()
	returning = false
	_appear()
	_courses.refresh()

func _input(event: InputEvent) -> void:
	if returning or not is_visible_in_tree() or _courses.drop_down_open():
		return
	if event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_XBUTTON1:
			close()
		elif not _courses.wheel(event):
			return
	elif event is InputEventKey and event.pressed:
		if _courses.handle(event):
			pass
		elif event.keycode == KEY_ESCAPE and not event.echo:
			close()
		elif not _detail.visible or not _detail.handle(event):
			return
	else:
		return
	get_viewport().set_input_as_handled()
