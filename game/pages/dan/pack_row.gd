extends Control

signal requested(id: int)
signal inspected(grade: Dictionary)
const UI := preload("res://pages/song_select/palette.gd")
const Filter := preload("res://pages/song_select/filter_button.gd")
var id := 0
var _keys := PackedStringArray()
var _grade := {}
var _surface := Filter.face(Color("181b32f4"))
var _badge := Filter.face(Color("363950"))

func _ready() -> void:
	preload("res://pages/dan/choice.gd").primary($Get)
	$Get.pressed.connect(_request)
	$Contents.pressed.connect(func() -> void: inspected.emit(_grade))

func _request() -> void:
	if _grade and _keys.is_empty():
		inspected.emit(_grade)
	else:
		requested.emit(id)

func present(pack: Dictionary, series: String) -> void:
	id = pack.id
	_grade = pack if pack.has("stages") else {}
	$Contents.visible = not _grade.is_empty()
	$Keys.text = "%dK" % pack.keys if pack.keys else "BMS"
	$Keys.modulate = UI.PINK if pack.keys == 4 else UI.RANKS.A
	_keys.clear()
	if _grade:
		var titles := PackedStringArray()
		var differences := 0
		for stage: Dictionary in pack.stages:
			titles.append(stage.title)
			if stage.installed:
				continue
			if stage.difference:
				differences += 1
			elif not stage.get("manual", false):
				_keys.append(stage.key)
		$Title.text = pack.title
		var note := (tr("dan.bms_diff_count") % differences + "    ·    ") if differences else ""
		$Ranks.text = "%d / %d    ·    %s%s" % [pack.installed, pack.total, note, "  /  ".join(titles)]
		$Contents.tooltip_text = "\n".join(titles)
		$Contents.accessibility_name = tr("dan.setlist") % titles.size()
		tooltip_text = ""
		$Get.accessibility_name = (tr("dan.bms_index") if _keys.is_empty() else tr("dan.bms_get") % _keys.size()) + " " + pack.title
		show()
		return
	_keys.append(pack.key)
	$Title.text = series if series else pack.series
	$Ranks.text = pack.ranks
	if pack.installed:
		$Ranks.text += "    ·    " + tr("dan.pack_owned") % [pack.installed, pack.total]
	tooltip_text = "%s   ·   #%d" % [pack.title, id]
	$Get.accessibility_name = tr("download.get") + " " + pack.title
	show()

func update_state(states: Dictionary, saved: Dictionary) -> void:
	if _grade and _keys.is_empty():
		$Get.disabled = false
		$Get.text = "dan.bms_index"
		return
	var state := ""
	var missing := 0
	for key: String in _keys:
		if not saved.has(key):
			missing += 1
		if states.has(key) and state != "downloading":
			state = states[key]
	if missing == 0:
		state = "done"
	$Get.disabled = not state.is_empty()
	if state:
		$Get.text = "common.done" if state == "done" else "download." + state
	else:
		$Get.text = tr("dan.bms_get") % missing if _grade else "download.get"

func _draw() -> void:
	draw_style_box(_surface, Rect2(Vector2.ZERO, size))
	draw_style_box(_badge, Rect2(11, 9, 87, size.y - 18))
