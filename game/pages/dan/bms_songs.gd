extends Control
## A course points at independent works. Selecting a work never starts a round.
signal manual_requested
signal requested(id: int, slot: int)

const Row := preload("res://pages/dan/bms_song.tscn")
const Action := preload("res://pages/dan/pack_action.gd")
var _grade := {}
var _manual_only := false
@onready var _list := $Scroll/Rows
@onready var _arrival := preload("res://components/motion/reveal.gd").new(self)

func _ready() -> void:
	$All.pressed.connect(_all)
	$Guide.pressed.connect(func() -> void: $Links.guide($Guide, _grade))

func present(grade: Dictionary) -> void:
	$Links.hide()
	_grade = grade
	$Guide.text = $Links.guide_label(grade)
	$Guide.visible = not $Guide.text.is_empty()
	$Heading.present(grade)
	$Heading.show_info(not $Guide.visible)
	$Guide.highlight(true)
	$Scroll.scroll_vertical = 0
	while _list.get_child_count() < grade.total:
		var row := Row.instantiate()
		_list.add_child(row)
		var i := row.get_index()
		row.get_node("Get").pressed.connect(_request.bind(i))
		row.get_node("Source").pressed.connect(_visit.bind(i))
	for row in _list.get_children():
		var i := row.get_index()
		row.visible = i < grade.total
		if row.visible:
			var song: Dictionary = grade.stages[i]
			row.get_node("Number").text = "%02d" % (i + 1)
			row.get_node("Title").text = song.title
			row.get_node("Title").tooltip_text = song.title
			var level: Label = row.get_node("Level")
			level.visible = song.level > 0
			level.text = "Lv. %d" % song.level
			row.get_node("Details").offset_left = 208 if level.visible else 106
			var digest: String = ("SHA-256" if song.hash.length() == 64 else "MD5") + "  " + song.hash
			row.get_node("Details").text = song.artist if song.artist else digest.left(20) + "…"
			if song.get("missing_samples", false):
				row.get_node("Details").text = tr("dan.bms_no_audio")
			row.get_node("Details").tooltip_text = digest
	show()
	_arrival.play(0.32, 0.17)

func update_state(states: Dictionary, saved: Dictionary) -> void:
	if not visible:
		return
	var busy := false
	var missing := 0
	var differences := 0
	var manual := 0
	for row in _list.get_children():
		if not row.visible:
			continue
		var song: Dictionary = _grade.stages[row.get_index()]
		var get_button: Action = row.get_node("Get")
		if song.get("manual", false) and not song.installed:
			manual += 1
			get_button.present("dan.bms_manual", "manual")
			get_button.tooltip_text = ""
			continue
		if song.difference and not song.installed:
			differences += 1
			get_button.present("dan.bms_diff", "source")
			get_button.tooltip_text = tr("download.bms_difference")
			continue
		get_button.tooltip_text = ""
		var installed: bool = song.installed or saved.has(song.key)
		if not installed:
			missing += 1
		var state: String = states.get(song.key, "")
		busy = busy or not state.is_empty()
		if installed:
			get_button.present("common.done", "done")
		else:
			get_button.present("download." + (state if state else "get"), state)
	$Heading.coverage(_grade.total - missing - differences - manual, _grade.total, manual + differences > 0)
	_manual_only = missing == 0 and manual + differences > 0
	$All.disabled = busy or (not missing and not _manual_only)
	if _manual_only:
		$All.set_caption("dan.bms_manual")
	elif not missing:
		$All.set_caption("common.done")
	elif busy:
		$All.set_caption("download.downloading")
	else:
		$All.set_caption(tr("dan.bms_get") % missing)
	$All.accessibility_name = $All.caption

func inspected_id() -> int:
	return _grade.get("id", 0) if visible else 0

func _all() -> void:
	if _manual_only:
		manual_requested.emit()
	else:
		requested.emit(_grade.id, -1)

func _request(slot: int) -> void:
	if _grade.stages[slot].get("manual", false):
		manual_requested.emit()
	elif _grade.stages[slot].difference:
		_visit(slot, true)
	else:
		requested.emit(_grade.id, slot)

func _visit(slot: int, difference := false) -> void:
	var button: Button = _list.get_child(slot).get_node("Get" if difference else "Source")
	$Links.present(button, _grade.stages[slot], difference)

func clear() -> void:
	$Links.hide()
	_grade = {}
	hide()
