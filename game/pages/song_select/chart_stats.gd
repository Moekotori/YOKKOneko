extends Control
## Difficulty-specific row below the artist. OD and HP always come from the chart.

const UI := preload("res://pages/song_select/palette.gd")
const TYPE := preload("res://pages/song_select/bar_type.tres")
const GAP := 18.0
var _strip := UI.panel(Color("1b1b1ff7"), 8)
var _chart: Dictionary
var _rate := 1.0
var _judge_family := ""
var _judge_level := ""
var _manual := false
var _metrics: Array
var _metrics_width := 0.0
var _metrics_x := 0.0
var _metrics_scale := 1.0

func set_judgement(data: Dictionary) -> void:
	if _judge_family == data.get("family", "") and _judge_level == data.get("difficulty", "") \
			and _manual == (not data.get("automatic", true)):
		return
	_judge_family = data.get("family", "")
	_judge_level = data.get("difficulty", "")
	_manual = not data.get("automatic", true)
	if not _chart.is_empty():
		_layout()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and not _chart.is_empty():
		_measure(_chart, _rate)

func present(chart: Dictionary, rate: float) -> void:
	_chart = chart
	_rate = rate
	$SV.visible = chart.get("has_sv", false)
	$Version.offset_left = $SV.get_rect().end.x + 12.0 if $SV.visible else $SV.offset_left
	var layout: String = chart.get("layout", "%dK" % chart.keys)
	var version: String = chart.version
	if version == layout or (chart.get("format") in ["BMS", "BMSON", "PMS"] and version == "Level " + chart.get("play_level", "")):
		version = ""
	$Version.text = "%s · %s" % [layout, version] if version else layout
	_measure(chart, rate)

func _measure(chart: Dictionary, rate: float) -> void:
	var time := UI.clock(roundf(chart.length / rate)) if chart.length > 0 else "–"
	var bpm := String.num(chart.bpm * rate, 1).trim_suffix(".0") if chart.bpm > 0 else "–"
	_metrics = [["clock", time, ""], ["pulse", bpm, "BPM"],
		["", str(chart.taps) if chart.taps >= 0 else "–", tr("select.tap")],
		["", str(chart.holds) if chart.holds >= 0 else "–", tr("select.hold")]]
	var font := TYPE
	_metrics_width = 0.0
	for stat in _metrics:
		stat.append(_metrics_width)
		if stat[0]:
			_metrics_width += 29
		_metrics_width += font.get_string_size(stat[1], HORIZONTAL_ALIGNMENT_LEFT, -1, 20).x
		if stat[2]:
			stat.append(_metrics_width + 6)
			_metrics_width += 6 + font.get_string_size(stat[2], HORIZONTAL_ALIGNMENT_LEFT, -1, 15).x
		_metrics_width += GAP
	_metrics_width -= GAP
	_layout()

func _number(value: float) -> String:
	return String.num(value, 2).trim_suffix(".0")

func _parameters() -> String:
	var fields := PackedStringArray()
	var source: String = _chart.get("format", "")
	var level: String = _chart.get("play_level", "").strip_edges()
	if level.length() > 12 or "\n" in level or "\r" in level:
		level = ""
	match source:
		"osu!mania":
			if _chart.get("od", -1) >= 0:
				var od := "OD " + _number(_chart.od)
				if _manual and _judge_family == "Osu":
					od += " → " + _judge_level.trim_prefix("OD")
				fields.append(od)
			if _chart.get("hp", -1) >= 0:
				fields.append("HP " + _number(_chart.hp))
		"BMS", "BMSON", "PMS":
			if _chart.get("rank", -1) >= 0:
				fields.append("RANK " + _number(_chart.rank) + ("%" if _chart.get("rank_percent", false) else ""))
			if _chart.get("total", -1) > 0:
				fields.append("TOTAL " + _number(_chart.total) + ("%" if source == "BMSON" else ""))
			if level:
				fields.append("LV " + level)
		"Etterna":
			if level:
				fields.append("METER " + level)
			if _judge_family == source:
				fields.append(_judge_level)
		"Quaver", "Malody":
			if _judge_family == source:
				fields.append("JUDGE " + _judge_level)
			if _chart.get("nps", 0) > 0:
				fields.append("NPS " + String.num(_chart.nps, 1))
	if _manual and not (_judge_family == source and source in ["Etterna", "Malody", "Quaver"]):
		if _judge_family == "Osu":
			if source != "osu!mania" or _chart.get("od", -1) < 0:
				fields.insert(0, _judge_level)
		else:
			var name := "BMS" if _judge_family == "Bms" else _judge_family
			fields.insert(0, name + " " + _judge_level)
	if fields.is_empty() and _chart.holds >= 0 and _chart.taps >= 0 and _chart.taps + _chart.holds > 0:
		fields.append("LN %.1f%%" % (100.0 * _chart.holds / (_chart.taps + _chart.holds)))
	return "   ".join(fields)

func _fit(label: Label, limit: float) -> void:
	var font := label.get_theme_font("font")
	var px := label.get_theme_font_size("font_size")
	var natural := font.get_string_size(label.text, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	label.offset_right = label.offset_left + minf(natural + 3, limit)
	label.tooltip_text = label.text if natural > limit else ""

func _layout() -> void:
	var version: Label = $Version
	var params: Label = $Parameters
	params.text = _parameters()
	params.visible = not params.text.is_empty()
	_fit(params, 350)
	var width := params.size.x + GAP if params.visible else 0.0
	var available := size.x - version.position.x - GAP * 3 - width
	_fit(version, clampf(available - _metrics_width, 100, 258))
	params.position.x = version.get_rect().end.x + GAP
	_metrics_x = params.position.x + width + GAP
	_metrics_scale = minf(1.0, (size.x - GAP - _metrics_x) / _metrics_width)
	queue_redraw()

func _draw() -> void:
	if _chart.is_empty():
		return
	var mid := size.y * 0.5
	var end := _metrics_x + _metrics_width * _metrics_scale + GAP
	draw_style_box(_strip, Rect2(0, 0, end, size.y))
	UI.badge(self, Rect2(10, mid - 16, 94, 32), _chart, false)
	var edge := _metrics_x - GAP
	draw_line(Vector2(edge, mid - 10), Vector2(edge, mid + 10), Color("ffffff38"), 1.0)
	draw_set_transform(Vector2(_metrics_x, mid), 0, Vector2.ONE * _metrics_scale)
	var font := TYPE
	for stat in _metrics:
		var x: float = stat[3]
		if stat[0]:
			UI.icon(self, stat[0], Vector2(x + 11, 0), 20, Color("adaeb5"))
			x += 29
		draw_string(font, Vector2(x, 7), stat[1], HORIZONTAL_ALIGNMENT_LEFT, -1, 20)
		if stat[2]:
			draw_string(font, Vector2(stat[4], 6), stat[2], HORIZONTAL_ALIGNMENT_LEFT, -1, 15, Color("a4a5ac"))
