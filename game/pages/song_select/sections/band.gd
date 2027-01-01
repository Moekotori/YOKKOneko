extends VBoxContainer

signal pointed(bin: int, anchor: int, audition: bool)
signal activated
const Names := preload("res://components/difficulty/pattern_names.gd")
const Plot := preload("res://pages/song_select/sections/plot.gd")
const UI := preload("res://pages/song_select/palette.gd")
const METRICS := ["sections.heads", "sections.chords", "sections.repeats", "sections.held", "sections.tails"]
@onready var _buttons: Array[Button] = [$Head/Left, $Head/Middle, $Head/Right]
var _profile: Dictionary
var _hands := false
var _lines: Array[PackedFloat32Array] = []
var _peaks := PackedInt32Array()
var _labels: Array[String] = []
var _bin := 0
@onready var _plot_in := preload("res://components/motion/reveal.gd").new($Plot)

func present(data: Dictionary, hands: bool) -> void:
	_profile = data
	_hands = hands
	$Plot.pointed.connect(_point)
	$Head/Name.text = "sections.hands" if hands else "sections.lanes"
	_labels.assign(["sections.lhand", "", "sections.rhand"] if hands else ["sections.left", "sections.middle", "sections.right"])
	var menu: OptionButton = $Head/Metric
	for i in _buttons.size():
		_buttons[i].pressed.connect(_jump.bind(i))
		_buttons[i].add_theme_color_override("font_color", Plot.COLORS[i])
		_buttons[i].add_theme_color_override("font_hover_color", Plot.COLORS[i].lightened(.25))
	if hands:
		menu.add_item(tr("sections.pressure"))
		var axes := Names.axes(data["keys"])
		for i in axes.size():
			var label := "sections.endurance" if axes[i] == "Stamina" else String(Names.key(axes[i]))
			menu.add_item(tr(label))
			var trace: Dictionary = data.axes[i + 1]
			var available := _peak(trace.left) >= 0 or _peak(trace.right) >= 0
			menu.set_item_disabled(i + 1, not available)
			if not available:
				menu.get_popup().set_item_tooltip(i + 1, tr("sections.no_series"))
	else:
		for key in METRICS:
			menu.add_item(tr(key))
	menu.item_selected.connect(_show_metric)
	_show_metric(0)

func _peak(values: PackedFloat32Array) -> int:
	var best := 0.0
	var at := -1
	for i in values.size():
		if values[i] > best:
			best = values[i]
			at = i
	return at

func _show_metric(index: int) -> void:
	var series: Dictionary = _profile.axes[index] if _hands else _profile.lanes[index]
	$Head/Unit.text = ("sections.stamina" if index == 4 else "sections.relative") if _hands else (
		"sections.keys" if index == 3 else "sections.frequency")
	_lines.assign([series.left, series.middle, series.right])
	_peaks.clear()
	for side in _buttons.size():
		var button := _buttons[side]
		var peak := _peak(_lines[side])
		_peaks.append(peak)
		button.visible = not _lines[side].is_empty()
		button.disabled = peak < 0
		button.tooltip_text = tr("sections.peak_tip") % [
				UI.clock_ms(roundi(_profile.origin + peak * _profile.step)), _lines[side][peak]] if peak >= 0 else ""
	$Plot.set_lines(_profile, _lines)
	_plot_in.play(0.32, 0.19, 0.0 if _hands else 0.025)
	_values()
	activated.emit()

func strongest() -> int:
	var best := -1.0
	var at := -1
	for side in _buttons.size():
		var i := _peaks[side]
		if i >= 0 and _lines[side][i] > best:
			at = i
			best = _lines[side][i]
	return at

func _jump(side: int) -> void:
	var at := _peaks[side]
	if at >= 0:
		_point(at, at, true)
		focus_plot()

func _point(bin: int, anchor: int, audition: bool) -> void:
	activated.emit()
	pointed.emit(bin, anchor, audition)

func focus_plot() -> void:
	$Plot.grab_focus()

func mark(bin: int, first: int, last: int) -> void:
	_bin = bin
	$Plot.mark(bin, first, last)
	_values()

func _values() -> void:
	for i in _buttons.size():
		if not _lines[i].is_empty():
			_buttons[i].text = "%s   %.1f" % [tr(_labels[i]), _lines[i][_bin]]
