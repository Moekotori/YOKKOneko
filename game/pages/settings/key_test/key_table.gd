extends VBoxContainer

enum Mode { FREE, RAPID, STEADY, TRAVEL }
const Profile := preload("res://app/shortcuts.gd")
const TITLES := [
	["probe.hold", "probe.gap", "probe.shortest"],
	["probe.gap", "probe.best_chain", "probe.state"],
	["probe.hold", "probe.longest", "probe.early"]
]
var _rows: Array[HBoxContainer] = []
var _mode := Mode.FREE
var _down := 0
var _started := 0

func _ready() -> void:
	_rows.append($Lane)
	for i in range(1, Profile.WIDTHS.max()):
		var row := $Lane.duplicate() as HBoxContainer
		add_child(row)
		_rows.append(row)
	%History.add_item("probe.history", 1000)
	%History.add_item("probe.zoom", 100)
	%History.item_selected.connect(func(_index: int) -> void: _scale_traces())

func bind(probe: Node) -> void:
	probe.LaneChanged.connect(_lane)
	probe.TrialChanged.connect(_trial)
	for i in _rows.size():
		_rows[i].get_node("Trace").Bind(probe, i)

func configure(mode: Mode, bindings: PackedInt32Array, raw_mask: int) -> void:
	_mode = mode
	_down = 0
	_started = 0
	$Columns/Hold.text = TITLES[mode][0]
	$Columns/Gap.text = TITLES[mode][1]
	$Columns/Shortest.text = TITLES[mode][2]
	var spacing := 9 if bindings.size() <= 7 else (5 if bindings.size() <= 12 else 3)
	var font_size := 21 if bindings.size() <= 10 else (18 if bindings.size() <= 14 else 15)
	add_theme_constant_override("separation", spacing)
	var height := floori(420.0 / bindings.size()) - spacing
	for i in _rows.size():
		var row := _rows[i]
		row.visible = i < bindings.size()
		if not row.visible:
			continue
		row.custom_minimum_size.y = height
		for label in ["Hold", "Gap", "Shortest", "Presses"]:
			row.get_node(label).add_theme_font_size_override("font_size", font_size)
		var cap := row.get_node("Key") as Button
		cap.custom_minimum_size.y = height
		cap.text = Profile.caption(bindings[i])
		cap.add_theme_font_size_override("font_size", 15 if cap.text.length() > 6 else font_size)
		cap.mouse_filter = MOUSE_FILTER_PASS
		cap.tooltip_text = cap.text + (" · Raw Input" if raw_mask & (1 << i) else " · Godot")
		row.get_node("Shortest").theme_type_variation = &""
		_lane(i, false, 0, -1, -1, -1)
		_trial(i, 0, 0, false, false, 0, 0, false)
	_scale_traces()

func _scale_traces() -> void:
	for row in _rows:
		row.get_node("Trace").SetRange(%History.get_selected_id(), _mode == Mode.RAPID)

func release_keys() -> void:
	_down = 0
	for row in _rows:
		row.get_node("Key").theme_type_variation = &"KeyCap"
		if _mode == Mode.RAPID:
			row.get_node("Shortest").text = "—"

func _duration(ms: float) -> String:
	if ms < 0:
		return "—"
	return "%.3f ms" % ms if ms < 1000 else "%.2f s" % (ms / 1000)

func _lane(index: int, down: bool, count: int, hold: float, gap: float, shortest: float) -> void:
	var row := _rows[index]
	_down = (_down | (1 << index)) if down else (_down & ~(1 << index))
	if count > 0:
		_started |= 1 << index
	row.get_node("Key").theme_type_variation = &"KeyWaiting" if down else &"KeyCap"
	row.get_node("Presses").text = str(count)
	row.get_node("Hold").text = _duration(gap if _mode == Mode.RAPID else hold)
	if _mode == Mode.FREE:
		row.get_node("Gap").text = _duration(gap)
		row.get_node("Shortest").text = _duration(shortest)

func _trial(index: int, chain: int, best: int, rapid_complete: bool, expired: bool, longest: float,
		early: int, hold_complete: bool) -> void:
	if _mode == Mode.FREE:
		return
	var row := _rows[index]
	var down := (_down & (1 << index)) != 0
	var state := row.get_node("Shortest") as Label
	if _mode == Mode.RAPID:
		row.get_node("Gap").text = "%d / %d" % [chain, best]
		if rapid_complete:
			state.text = "probe.reached"
		elif down:
			state.text = "probe.lift"
		elif expired:
			state.text = "probe.expired"
		else:
			state.text = "probe.again" if _started & (1 << index) else "probe.waiting"
		if rapid_complete and not down:
			row.get_node("Key").theme_type_variation = &"KeyChanged"
	else:
		row.get_node("Gap").text = _duration(longest) if longest > 0 else "—"
		state.text = str(early)
		state.theme_type_variation = &"Warning" if early > 0 else &""
		if hold_complete and not down:
			row.get_node("Key").theme_type_variation = &"KeyChanged"
