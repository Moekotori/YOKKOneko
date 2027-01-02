extends Control
## A course points at independent works. Selecting a work never starts a round.
signal manual_requested
signal back
signal requested(id: int, slot: int)

const Row := preload("res://pages/dan/bms_song.tscn")
const Choice := preload("res://pages/dan/choice.gd")
const Filter := preload("res://pages/song_select/filter_button.gd")
var _grade := {}
var _manual_only := false
@onready var _list := $Scroll/Rows
@onready var _arrival := preload("res://components/motion/reveal.gd").new(self)

func _ready() -> void:
	$Back.pressed.connect(back.emit)
	Choice.primary($All)
	$All.pressed.connect(_all)
	$Guide.toggle_mode = false
	$Guide.pressed.connect(func() -> void: $Links.guide($Guide, _grade))

func present(grade: Dictionary) -> void:
	$Links.hide()
	_grade = grade
	$Guide.text = $Links.guide_label(grade)
	$Guide.visible = not $Guide.text.is_empty()
	$Hint.offset_right = -225 if $Guide.visible else 0
	$Title.text = grade.title
	$Title.tooltip_text = grade.title
	$Scroll.scroll_vertical = 0
	while _list.get_child_count() < grade.total:
		var row := Row.instantiate()
		_list.add_child(row)
		var i := row.get_index()
		row.add_theme_stylebox_override("panel", Filter.face(Color("181b32f4")))
		row.get_node("Get").pressed.connect(_request.bind(i))
		row.get_node("Source").pressed.connect(_visit.bind(i))
		Choice.primary(row.get_node("Get"))
		row.get_node("Source").toggle_mode = false
	for row in _list.get_children():
		var i := row.get_index()
		row.visible = i < grade.total
		if row.visible:
			var song: Dictionary = grade.stages[i]
			row.get_node("Number").text = "%02d" % (i + 1)
			row.get_node("Title").text = song.title
			row.get_node("Title").tooltip_text = song.title
			var level := "Lv. %d    ·    " % song.level if song.level else ""
			var digest: String = ("SHA-256" if song.hash.length() == 64 else "MD5") + "  " + song.hash
			row.get_node("Details").text = level + (song.artist if song.artist else digest.left(20) + "…")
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
		var get_button: Button = row.get_node("Get")
		if song.get("manual", false) and not song.installed:
			manual += 1
			get_button.disabled = false
			get_button.text = "dan.bms_manual"
			get_button.tooltip_text = ""
			continue
		if song.difference and not song.installed:
			differences += 1
			get_button.disabled = false
			get_button.text = "dan.bms_diff"
			get_button.tooltip_text = tr("download.bms_difference")
			continue
		get_button.tooltip_text = ""
		var installed: bool = song.installed or saved.has(song.key)
		if not installed:
			missing += 1
		var state: String = states.get(song.key, "")
		busy = busy or not state.is_empty()
		get_button.disabled = installed or not state.is_empty()
		get_button.text = "common.done" if installed else "download." + (state if state else "get")
	$All.text = tr("dan.bms_get") % missing if missing else tr("common.done")
	_manual_only = missing == 0 and manual + differences > 0
	if _manual_only:
		$All.text = "dan.bms_manual"
	$All.disabled = busy or missing + manual + differences == 0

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
