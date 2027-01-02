extends Control

signal dismissed
signal source_selected(index: int)
signal search_requested(folder: String)
signal browse(path: String)
signal mount(paths: PackedStringArray)
signal add_requested
signal download_requested
signal remove_requested(path: String)

const Row := preload("res://pages/library/source_row.tscn")
const Source := preload("res://pages/library/source.gd")
const Overview := preload("res://pages/library/overview.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
var _sources: Array[Source] = []
var _merged := {}
var _selected := -1
var _manual := false

func _ready() -> void:
	%Back.pressed.connect(close)
	%Scan.pressed.connect(_search.bind(""))
	%Locate.pressed.connect(func() -> void: $ClientFolder.popup_centered())
	$ClientFolder.dir_selected.connect(_search)
	%Refresh.pressed.connect(_open.bind("@rebuild"))
	%All.pressed.connect(_open.bind("@all"))
	%Add.pressed.connect(func() -> void:
		close()
		add_requested.emit())
	%Download.pressed.connect(func() -> void:
		close()
		download_requested.emit())
	%Detail.browse.connect(_browse)
	%Detail.remove_requested.connect(_remove)
	%Discovery.mount.connect(func(paths: PackedStringArray) -> void:
		close()
		mount.emit(paths))
	set_sources([], "@builtin")
	set_available([])

func fit_safe_area(first: Vector2, last: Vector2, header_height: float) -> void:
	offset_top = first.y + header_height
	$Safe.offset_left = first.x
	$Safe.offset_right = -last.x
	$Safe.offset_bottom = -last.y

func enable_discovery(enabled: bool) -> void:
	%Scan.visible = enabled
	%Locate.visible = enabled

func _search(folder: String) -> void:
	_manual = true
	%Discovery.searching()
	%Scan.disabled = true
	search_requested.emit(folder)

func present() -> void:
	%Detail.cancel()
	if _selected >= 0:
		%Rows.get_child(_selected).selected = false
		_selected = -1
		_show_overview()
	show()
	_transition(true)
	%Scroll.scroll_vertical = 0

func _transition(entering: bool) -> void:
	if is_visible_in_tree():
		var region := get_global_transform_with_canvas() * Rect2(Vector2.ZERO, size)
		PageTurn.section(self, true, entering, region)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		for row in %Rows.get_children():
			row.refresh()
		if _selected >= 0:
			%Detail.display(_sources[_selected], _selected)
		else:
			_show_overview()

func close() -> void:
	if visible:
		_transition(false)
		hide()
		%Detail.set_cover(null)
		dismissed.emit()

func set_sources(paths: PackedStringArray, current: String, merged := {}) -> void:
	_manual = false
	_merged = merged
	%Detail.set_cover(null)
	%Detail.cancel()
	for child in %Rows.get_children():
		%Rows.remove_child(child)
		child.queue_free()
	_sources.clear()
	_selected = -1
	%Count.text = "%02d" % paths.size()
	%All.disabled = paths.is_empty()
	%Columns.visible = not paths.is_empty()
	for i in paths.size():
		var source := Source.new(paths[i], current == "@all" or paths[i] == current)
		_sources.append(source)
		var row := Row.instantiate()
		%Rows.add_child(row)
		row.bind(source, i)
		row.pressed.connect(_select.bind(i))
		row.activated.connect(_open.bind(paths[i]))
	_show_overview()
	%Discovery.searching()

func _show_overview() -> void:
	var item := Source.new("", false) if _sources.is_empty() else Overview.build(_sources, _merged)
	%Detail.display(item, -1)

func update_source(index: int, data: Dictionary) -> void:
	var source := _sources[index]
	source.summary.merge(data, true)
	if not data:
		source.summary.charts = -1
	%Rows.get_child(index).refresh()
	if index == _selected:
		%Detail.display(source, index)
	elif _selected < 0:
		_show_overview()

func set_available(locations: Array[Dictionary]) -> void:
	%Scan.disabled = false
	%Discovery.populate(locations, %Scan.visible)
	if _manual:
		%Scroll.ensure_control_visible.call_deferred(%Discovery)
	_manual = false

func selected_index() -> int:
	return _selected

func set_cover(index: int, texture: Texture2D) -> void:
	if index == _selected:
		%Detail.set_cover(texture)

func _select(index: int) -> void:
	if index == _selected:
		return
	%Detail.cancel()
	if _selected >= 0:
		%Rows.get_child(_selected).selected = false
	%Detail.set_cover(null)
	%Detail.display(_sources[index], index)
	_selected = index
	source_selected.emit(index)
	var row: Control = %Rows.get_child(index)
	row.selected = true
	_reveal_selection.call_deferred()

func _reveal_selection() -> void:
	if _selected >= 0:
		%Scroll.ensure_control_visible(%Rows.get_child(_selected))

func _browse() -> void:
	if not _sources.is_empty():
		_open(_sources[_selected].path if _selected >= 0 else "@all")

func _open(path: String) -> void:
	close()
	browse.emit(path)

func _remove() -> void:
	if _selected < 0:
		return
	var path := _sources[_selected].path
	close()
	remove_requested.emit(path)

func _unhandled_key_input(event: InputEvent) -> void:
	if not is_visible_in_tree() or $ClientFolder.visible or not event is InputEventKey or not event.pressed:
		return
	if event.keycode == KEY_ESCAPE:
		get_viewport().set_input_as_handled()
		if not event.echo and not %Detail.cancel():
			close()
