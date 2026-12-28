extends VBoxContainer

signal selected(index: int, rate: float)
const Row := preload("res://pages/song_select/goals/goal_row.tscn")
const IssueText := preload("res://components/issue_text.gd")
const PAGE_SIZE := 5
var _sheet: Control
var _draft: Dictionary
var _all: Array = []
var _page := 0

const Reveal := preload("res://components/motion/reveal.gd")
@onready var _rows_in := Reveal.new($Rows)
@onready var _editor_in := Reveal.new($Editor)
@onready var _empty_in := Reveal.new($Empty)

func open(sheet: Control, catalog: Node, index: int, motion: bool) -> void:
	_sheet = sheet
	sheet.present("goals.title", "goals.hint", Vector2(1280, 652), motion)
	sheet.items.add_child(self)
	sheet.dismissed.connect(_dismiss, CONNECT_ONE_SHOT)
	_draft = $Source.Bind(catalog, index)
	$Source.Loaded.connect(_loaded)
	$Source.Located.connect(_located)
	$Editor.submitted.connect(_save)
	$Editor.cancelled.connect(_edit.bind(_draft))
	$Editor.edit(_draft)
	for key in ["goals.all", "goals.open", "goals.done", "goals.here"]:
		$Controls/Status.add_item(tr(key))
	$Controls/Status.set_item_disabled(3, _draft.is_empty())
	for key in ["goals.by_priority", "goals.by_gap", "goals.by_age"]:
		$Controls/Order.add_item(tr(key))
	$Controls/Status.item_selected.connect(_filter)
	$Controls/Order.item_selected.connect(_filter)
	$Controls/Pages/Back.pressed.connect(_turn.bind(-1))
	$Controls/Pages/Next.pressed.connect(_turn.bind(1))
	$Controls/Pages.hide()
	$Source.Refresh()

func _dismiss() -> void:
	$Source.Cancel()
	queue_free()

func _loaded(rows: Array, error: String) -> void:
	_all = rows
	if not error.is_empty():
		_sheet.status("%s", [IssueText.new(error)])
	_display()

func _edit(goal: Dictionary) -> void:
	_sheet.status("")
	$Editor.edit(goal)
	_editor_in.play(0.50, 0.14)
	_sheet.reveal_item($Editor)

func _save(id: String, rate: float, target: float, priority: int) -> void:
	if not $Source.Store(id, rate, target, priority):
		_sheet.status("goals.duplicate")
		return
	_edit(_draft)
	_page = 0
	$Controls/Status.select(0)
	$Source.Refresh()

func _remove(id: String) -> void:
	if $Source.Remove(id):
		_edit(_draft)
		$Source.Refresh()

func _located(index: int, rate: float) -> void:
	if index < 0:
		_sheet.status("goals.dynamic" if index == -2 else "goals.missing")
		return
	_sheet.close()
	selected.emit(index, rate)

func _filter(_index: int) -> void:
	_page = 0
	_display()

func _turn(delta: int) -> void:
	_page += delta
	_display()

func _display() -> void:
	var rows: Array = []
	var done := 0
	for goal: Dictionary in _all:
		var achieved: bool = goal.achieved >= 0
		if achieved:
			done += 1
		match $Controls/Status.selected:
			1 when achieved: continue
			2 when not achieved: continue
			3 when goal.chart != _draft.chart or goal.lanes != _draft.lanes: continue
		rows.append(goal)
	match $Controls/Order.selected:
		1: rows.sort_custom(_nearer)
		2: rows.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return a.created < b.created)
	var pages := maxi(1, ceili(float(rows.size()) / PAGE_SIZE))
	_sheet.fit_height(464 + 94 * clampi(_all.size(), 2, PAGE_SIZE))
	_page = clampi(_page, 0, pages - 1)
	$Controls/Count.text = tr("goals.count") % [done, _all.size()]
	$Controls/Pages.visible = pages > 1
	$Controls/Pages/Back.disabled = _page == 0
	$Controls/Pages/Next.disabled = _page + 1 >= pages
	$Controls/Pages/Page.text = "%d / %d" % [_page + 1, pages]
	for old in $Rows.get_children():
		$Rows.remove_child(old)
		old.queue_free()
	$Empty.visible = rows.is_empty()
	(_empty_in if rows.is_empty() else _rows_in).play(0.32)
	$Empty.text = "goals.empty" if _all.is_empty() else "goals.no_match"
	for i in range(_page * PAGE_SIZE, mini(rows.size(), (_page + 1) * PAGE_SIZE)):
		var row := Row.instantiate()
		$Rows.add_child(row)
		row.present(rows[i])
		row.selected.connect($Source.Locate)
		row.edit_requested.connect(_edit)
		row.removed.connect(_remove)

func _nearer(a: Dictionary, b: Dictionary) -> bool:
	if (a.achieved >= 0) != (b.achieved >= 0):
		return a.achieved < 0
	if (a.best < 0) != (b.best < 0):
		return a.best >= 0
	return a.remaining < b.remaining
