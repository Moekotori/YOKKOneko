extends Control
## Own the tentative marks for the current difficulty. Saved rows come from the catalog.
signal changed(span: Vector2i)
signal practice_requested(value: Vector2i)
signal expanded(value: bool)

const UI := preload("res://pages/song_select/palette.gd")
const Row := preload("res://pages/song_select/start_pos_row.tscn")
const Practice := preload("res://pages/song_select/practice.gd")
const EMPTY := Vector2i(-1, -1)
const PAGE := 5
var span := EMPTY
var shortcut := "F8":
	set(value):
		shortcut = value
		if is_node_ready():
			_refresh()
var _catalog: Node
var _index := -1
var _identity := ""
var _end := 0
var _ranges: Dictionary = {}
var _page := 0
var _confirm := EMPTY
var _bar := UI.panel(Color("1b1b1ff7"), 8)
var _hover := UI.panel(Color("ffffff10"), 8)

func _ready() -> void:
	$Body.resized.connect(queue_redraw)
	$Heading.toggled.connect(_expand)
	$Heading.mouse_entered.connect(queue_redraw)
	$Heading.mouse_exited.connect(queue_redraw)
	$Save.active = true
	$Save.pressed.connect(func() -> void: save(span))
	$Body/Pages/Prev.pressed.connect(_turn.bind(-1))
	$Body/Pages/Next.pressed.connect(_turn.bind(1))
	_refresh()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_refresh()

func present(catalog: Node, chart: Dictionary) -> void:
	var index: int = chart.get("index", -1)
	var identity: String = chart.get("identity", "")
	_end = Practice.end_exclusive(chart)
	if _index == index and _identity == identity and _catalog == catalog:
		return
	_index = index
	_identity = identity
	_catalog = catalog
	_page = 0
	_confirm = EMPTY
	$Heading.button_pressed = false
	_load()
	_select(EMPTY)

func _load() -> void:
	_ranges.clear()
	if _index < 0 or not _catalog or not _catalog.has_method("PracticeRanges"):
		return
	_ranges = _catalog.PracticeRanges(_index)

func mark(ms: int) -> void:
	if ms < 0 or _index < 0:
		return
	var point := mini(ms, _end)
	if span.x < 0 or span.y >= 0:
		_select(Vector2i(point, -1))
	elif point != span.x:
		_select(Vector2i(mini(point, span.x), maxi(point, span.x)))

func is_expanded() -> bool:
	return $Heading.button_pressed

func collapse() -> void:
	$Heading.button_pressed = false

func scroll(at: Vector2, step: int) -> bool:
	if not $Body.is_visible_in_tree() or not $Body.get_global_rect().has_point(at):
		return false
	if _ranges.size() > PAGE:
		_turn(step)
	return true

func cancel() -> bool:
	if $Heading.button_pressed:
		$Heading.button_pressed = false
	elif span != EMPTY:
		_select(EMPTY)
	else:
		return false
	return true

func _select(value: Vector2i) -> void:
	span = value
	_confirm = EMPTY
	_refresh()
	changed.emit(span)

func save(value: Vector2i, title := "") -> bool:
	if value.y <= value.x or not _catalog or not _catalog.has_method("EditPractice"):
		return false
	if not _ranges.has(value) or (title and _ranges[value] != title):
		if not _catalog.EditPractice(_index, value, title, false):
			return false
		_load()
	_page = floori(float(_ranges.keys().find(value)) / PAGE)
	_select(value)
	return true

func _rename(title: String, value: Vector2i) -> void:
	if _catalog.EditPractice(_index, value, title, false):
		_load()
	_confirm = EMPTY
	_refresh()

func _remove(value: Vector2i) -> void:
	if _confirm != value:
		_confirm = value
	else:
		_confirm = EMPTY
		if _catalog.EditPractice(_index, value, "", true):
			_load()
	_refresh()

func _choose(value: Vector2i) -> void:
	_select(value)
	practice_requested.emit(value)

func _expand(open: bool) -> void:
	_confirm = EMPTY
	$Body.visible = open
	_refresh()
	expanded.emit(open)

func _turn(step: int) -> void:
	_page += step
	_confirm = EMPTY
	_refresh()

func _label(value: Vector2i) -> String:
	return UI.clock_ms(value.x) + "   –   " + (UI.clock_ms(value.y) if value.y >= 0 else "…")

func _refresh() -> void:
	var saved := span in _ranges
	$Heading/Title.text = "StartPos" + ("   %d" % _ranges.size() if _ranges else "")
	$Heading/Range.text = _label(span) if span.x >= 0 else tr("startpos.mark") % shortcut
	$Heading/Range.modulate = Color("76e5d5") if span.x >= 0 else Color("a4a5ac")
	$Save.visible = span.y >= 0 and _catalog != null and _catalog.has_method("EditPractice")
	$Heading/Range.offset_right = -146 if $Save.visible else -47
	$Save.disabled = saved
	$Save.set_icon("check" if saved else "plus")
	$Save.set_caption("startpos.saved" if saved else "startpos.save")
	queue_redraw()
	if not $Body.visible:
		return
	$Body/Hint.text = tr("startpos.help") % shortcut
	$Body/Hint.visible = _ranges.is_empty()
	var pages := maxi(1, ceili(float(_ranges.size()) / PAGE))
	_page = clampi(_page, 0, pages - 1)
	$Body/Pages.visible = pages > 1
	$Body/Pages/Count.text = "%d / %d" % [_page + 1, pages]
	$Body/Pages/Prev.disabled = _page == 0
	$Body/Pages/Next.disabled = _page == pages - 1
	for child in $Body/Rows.get_children():
		$Body/Rows.remove_child(child)
		child.queue_free()
	var spans := _ranges.keys()
	for i in range(_page * PAGE, mini((_page + 1) * PAGE, spans.size())):
		var value: Vector2i = spans[i]
		var row := Row.instantiate()
		$Body/Rows.add_child(row)
		row.present(_ranges[value], _label(value), value == span, value == _confirm)
		row.launch.connect(_choose.bind(value))
		row.rename.connect(_rename.bind(value))
		row.remove.connect(_remove.bind(value))
	$Body.size.y = 0

func _draw() -> void:
	draw_style_box(_bar, $Heading.get_rect())
	if $Heading.is_hovered():
		draw_style_box(_hover, $Heading.get_rect())
	UI.icon(self, "clock", Vector2(26, 23), 22, Color("c6c6cd"))
	UI.icon(self, "up" if $Body.visible else "down", Vector2(size.x - 23, 23), 21, UI.MUTED)
	if $Body.visible:
		draw_style_box(_bar, $Body.get_rect())
