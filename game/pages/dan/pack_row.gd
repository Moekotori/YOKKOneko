extends "res://pages/song_select/song_card.gd"
## A row tracks chart coverage separately from the queue's package state.

signal requested(id: int)
const Art := preload("res://pages/dan/artwork.gd")
var _badge := UI.panel(Color("48c7ff"), 7)
var id := 0
var _keys := PackedStringArray()
var _grade := false
var _installed := 0
var _owned := 0
var _total := 0
var _inspect_only := false

func _ready() -> void:
	super._ready()
	$Get.pressed.connect(_request)
	$Progress.draw.connect(_draw_coverage)

func _request() -> void:
	if _inspect_only:
		pressed.emit()
	else:
		requested.emit(id)

func present(pack: Dictionary, series: String, index := 0, selected := false, motion := false) -> void:
	id = pack.id
	_grade = pack.has("stages")
	_total = pack.total
	_installed = pack.installed
	_keys.clear()
	var key_name := "%dK" % pack.keys if pack.keys else "BMS"
	if _grade and pack.keys:
		key_name = "BMS " + key_name
	var title: String = series if series else pack.get("series", "")
	var detail: String = pack.get("ranks", "")
	var titles := PackedStringArray()
	if _grade:
		var differences := 0
		for stage: Dictionary in pack.stages:
			titles.append(stage.title)
			if stage.installed:
				continue
			if stage.difference:
				differences += 1
			elif not stage.get("manual", false):
				_keys.append(stage.key)
		title = pack.title.trim_prefix("BMS · ")
		detail = tr("dan.bms_diff_count") % differences if differences else tr("download.songs") % _total
	else:
		_keys.append(pack.key)
	var data := {"id": id, "index": id, "title": title, "count": 0,
		"artist": key_name + "   ·   " + detail}
	configure(index, data, selected, Art.package_art(pack), motion, false)
	$Get.accessibility_description = pack.title
	$Get.highlight(selected)
	tooltip_text = pack.title + "\n" + ("\n".join(titles) if _grade else data.artist)
	accessibility_name = tooltip_text
	show()

func update_state(states: Dictionary, saved: Dictionary) -> void:
	var state := ""
	var missing := 0
	for key: String in _keys:
		if saved.has(key):
			continue
		missing += 1
		if states.has(key) and state != "downloading":
			state = states[key]
	# A single osu! archive covers the entire pack. BMS stages can also
	# require manual files, which a successful download cannot satisfy.
	_owned = _installed
	if _grade:
		_owned += _keys.size() - missing
	elif not missing:
		_owned = _total
	$Coverage.text = "%d / %d" % [_owned, _total]
	$Coverage.tooltip_text = tr("dan.pack_owned") % [_owned, _total]
	$Coverage.add_theme_font_size_override("font_size", 19 if _total < 10 else 16)
	$Progress.queue_redraw()
	_inspect_only = _grade and not missing and _owned < _total
	if _inspect_only:
		$Get.present("dan.bms_index", "source")
	elif not missing:
		$Get.present("common.done", "done")
	elif state:
		$Get.present("download." + state, state)
	else:
		$Get.present(tr("dan.bms_get") % missing if _grade else "download.get")

func _draw_coverage() -> void:
	_badge.bg_color = UI.RANKS.A if _owned == _total else Color("48e4dc") if _owned else Color("4ac5ff")
	$Progress.draw_style_box(_badge, Rect2(Vector2.ZERO, $Progress.size))
	UI.icon($Progress, "check" if _owned == _total else "stack", Vector2(18, 15), 20, Color("0c3046"))
