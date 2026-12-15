extends Control

signal chosen(index: int, details: Dictionary)
signal back
signal mod_requested
var _rate := 1.0

const DEMOS := "res://assets/audio"
const BLUE := preload("res://assets/home/blue-signal.png")
const WATER := preload("res://assets/home/waterfall-cute.png")
const DEFAULT := preload("res://assets/home/seaside.png")
const PAGE := 4
var _catalog: Node
var _index := 0
var _count := 0
var _mode := 0
var _loading := false
var _builtin := false
var _base: StyleBox
var _active: StyleBox
var _skin: Dictionary = {}

func apply_menu_skin(art: Dictionary) -> void:
	_skin = art
	$Back.icon = art.get("back")
	$Back.expand_icon = true
	$Back.add_theme_constant_override("icon_max_width", 72)
	_base = $Rows/Row.get_theme_stylebox("disabled")
	_active = $Query.get_theme_stylebox("focus")
	if art.has("row"):
		var normal := StyleBoxTexture.new()
		normal.texture = art.row
		normal.modulate_color = Color(0.52, 0.62, 0.76, 0.94)
		_base = normal
		var selected := normal.duplicate() as StyleBoxTexture
		selected.modulate_color = Color.WHITE
		_active = selected
	if _count:
		_refresh()

func _ready() -> void:
	_base = $Rows/Row.get_theme_stylebox("normal")
	_active = $Query.get_theme_stylebox("focus")
	for i in range(1, PAGE):
		$Rows.add_child($Rows/Row.duplicate())
	for i in PAGE:
		$Rows.get_child(i).pressed.connect(_pick.bind(i))
	$ModButton.pressed.connect(mod_requested.emit)
	$Mode.pressed.connect(_cycle)
	$Query.text_changed.connect(_filter)
	$Prev.pressed.connect(_move.bind(-PAGE))
	$Next.pressed.connect(_move.bind(PAGE))
	$Start.pressed.connect(_confirm)
	$Demo.pressed.connect(_scan.bind(DEMOS))
	$Back.pressed.connect(back.emit)
	$File.pressed.connect(_browse.bind(false))
	$Folder.pressed.connect(_browse.bind(true))
	$Browse.file_selected.connect(_scan)
	$Browse.dir_selected.connect(_scan)

func bind(catalog: Node) -> void:
	_catalog = catalog
	_catalog.Scanned.connect(_scanned)
	_scan(DEMOS)

func _browse(folder: bool) -> void:
	$Browse.file_mode = FileDialog.FILE_MODE_OPEN_DIR if folder else FileDialog.FILE_MODE_OPEN_FILE
	$Browse.filters = PackedStringArray() if folder else PackedStringArray(["*.osu,*.osz ; osu!mania"])
	$Browse.title = tr("select.browse") if folder else tr("select.file")
	$Browse.popup_centered()

func _scan(path: String) -> void:
	_loading = true
	_builtin = path == DEMOS
	$Status.text = "select.loading"
	$Start.disabled = true
	_catalog.Scan(ProjectSettings.globalize_path(path))

func _scanned(message: String) -> void:
	_loading = false
	$Query.clear()
	_mode = 0
	$Mode.text = "select.all"
	$Status.text = message
	$Status.tooltip_text = message
	_filter()

func suspend_for_mods() -> String:
	var focus := get_viewport().gui_get_focus_owner()
	if focus and is_ancestor_of(focus):
		focus.release_focus()
	process_mode = Node.PROCESS_MODE_DISABLED
	return $Title.text

func show_mods(data: Dictionary) -> void:
	process_mode = Node.PROCESS_MODE_INHERIT
	_rate = data.rate
	$ModButton.text = "MODS    F1" if not data.codes else "MODS   ×%d    F1" % data.keys.size()
	$Level.tooltip_text = data.details
	$ModButton.tooltip_text = data.details
	if _catalog and not _loading:
		_refresh()

func _cycle() -> void:
	_mode = 4 if _mode == 0 else (7 if _mode == 4 else 0)
	$Mode.text = "select.all" if not _mode else "%dK" % _mode
	_filter()

func _filter(_text := "") -> void:
	if _loading or not _catalog:
		return
	_count = _catalog.Filter($Query.text, _mode)
	_index = 0
	_refresh()

func _pick(i: int) -> void:
	_move(i - _index % PAGE)

func _move(step: int) -> void:
	if _loading or not _count:
		return
	_index = clampi(_index + step, 0, _count - 1)
	_refresh()

func _refresh() -> void:
	var first := _index - _index % PAGE
	$Prev.disabled = first == 0
	$Next.disabled = first + PAGE >= _count
	$Start.disabled = _count == 0
	$Total.text = "%d    /    %d" % [_index + 1 if _count else 0, _count]
	for i in PAGE:
		var row: Button = $Rows.get_child(i)
		var j := first + i
		row.visible = j < _count
		if not row.visible:
			continue
		var m: Dictionary = _catalog.Row(j)
		row.add_theme_stylebox_override("normal", _active if _index == j else _base)
		row.add_theme_color_override("font_color", _skin.get("active" if _index == j else "inactive", Color.WHITE))
		row.text = "  %dK     %s\n           %s    /    %s" % [m.keys, m.title, m.artist, m.version]
		row.tooltip_text = row.text
		if _index != j:
			continue
		$Title.text = m.title
		$Artist.text = tr("select.artist") % [m.artist, m.creator]
		$Level.text = "%dK    /    %s" % [m.keys, m.version]
		$Stats.text = tr("select.stats") % [roundi(m.bpm * _rate), m.count]
		if $ModButton.tooltip_text:
			$Stats.text += "    /    %.2f×" % _rate
		$Keys.text = "D    F    J    K" if m.keys == 4 else "S   D   F   SPACE   J   K   L"
		$Cover.texture = (BLUE if m.title == "Blue Signal" else WATER) if _builtin else DEFAULT
	if not _count:
		$Title.text = tr("select.empty")
		$Cover.texture = DEFAULT
		for item in [$Artist, $Level, $Stats, $Keys]:
			item.text = ""

func _confirm() -> void:
	if _count and not _loading:
		$Query.release_focus()
		chosen.emit(_index, _catalog.Row(_index))

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or $Browse.visible:
		return
	if event is InputEventMouseButton and event.pressed:
		if event.button_index == MOUSE_BUTTON_WHEEL_UP:
			_move(-1)
		elif event.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			_move(1)
		return
	if not (event is InputEventKey and event.pressed):
		return
	var focused := get_viewport().gui_get_focus_owner()
	if focused is LineEdit and focused != $Query:
		return
	match event.keycode:
		KEY_F1:
			if not event.echo:
				mod_requested.emit()
		KEY_ESCAPE:
			if $Query.has_focus():
				$Query.release_focus()
			else:
				back.emit()
		KEY_UP: _move(-1)
		KEY_DOWN: _move(1)
		KEY_PAGEUP: _move(-PAGE)
		KEY_PAGEDOWN: _move(PAGE)
		KEY_ENTER, KEY_KP_ENTER:
			if not event.echo:
				_confirm()
		_: return
	get_viewport().set_input_as_handled()
