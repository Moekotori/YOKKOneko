extends VBoxContainer
## Shares the report header and cover. Selection and filters live only on this page.
signal back_requested

const Graph := preload("res://pages/play/review/offset_graph.gd")
const Reveal := preload("res://components/motion/reveal.gd")
const LABELS := ["scatter.hits", "FAST", "LATE", "scatter.mean", "scatter.spread", "UR"]
const LEGEND := ["FAST", "0 ms", "LATE", "MISS"]
const LEGEND_ORDER := [0, 2, 1, 3]
const MUTED := Color("aaadb4")
const LINE := Color("ffffff1c")
var _data: RefCounted
var _values: Array[Label] = []
@onready var graph: Graph = %Graph
@onready var lane: OptionButton = %Lane
@onready var kind: OptionButton = %Kind
@onready var _dots_in := Reveal.new(graph)
@onready var _stats_in := Reveal.new(%Stats)

func _ready() -> void:
	$Footer/Back.pressed.connect(back_requested.emit)
	$Footer.draw.connect(_rule.bind($Footer))
	%Stats.draw.connect(_rule.bind(%Stats))
	%Reset.pressed.connect(graph.reset)
	graph.selected.connect(_summarize)
	for field: OptionButton in [lane, kind]:
		field.item_selected.connect(_filter)
		field.add_theme_font_override("font", get_theme_font("body", "Song"))
		for state in ["normal", "hover", "pressed", "focus"]:
			field.add_theme_stylebox_override(state, get_theme_stylebox(state, "Button"))
	for title in LABELS:
		var column := VBoxContainer.new()
		column.size_flags_horizontal = SIZE_EXPAND_FILL
		column.size_flags_vertical = SIZE_EXPAND_FILL
		column.alignment = BoxContainer.ALIGNMENT_CENTER
		column.add_theme_constant_override("separation", 6)
		%Stats.add_child(column)
		var caption := Label.new()
		caption.text = title
		caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		caption.add_theme_color_override("font_color", MUTED)
		caption.add_theme_font_size_override("font_size", 19)
		column.add_child(caption)
		var value := Label.new()
		value.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		value.add_theme_font_size_override("font_size", 32)
		value.add_theme_font_override("font", get_theme_font("strong", "Song"))
		column.add_child(value)
		_values.append(value)
	_values[1].add_theme_color_override("font_color", Graph.INKS[0])
	_values[2].add_theme_color_override("font_color", Graph.INKS[1])
	for i in LEGEND.size():
		var entry := Label.new()
		entry.text = LEGEND[i]
		entry.size_flags_vertical = SIZE_SHRINK_CENTER
		entry.add_theme_font_size_override("font_size", 19)
		entry.add_theme_color_override("font_color", Color("e1e3e7"))
		$Footer/Legend.add_child(entry)
		entry.draw.connect(_dot.bind(entry, Graph.INKS[LEGEND_ORDER[i]]))

func _rule(row: Control) -> void:
	row.draw_line(Vector2.ZERO, Vector2(row.size.x, 0), LINE)

func _dot(label: Label, color: Color) -> void:
	label.draw_circle(Vector2(-15, label.size.y * 0.5), 5, color, true, -1, true)

func present(data: RefCounted) -> void:
	_data = data
	kind.item_count = 3
	lane.item_count = _data.Lanes + 1
	_translate_filters()
	kind.select(0)
	lane.select(0)
	kind.set_item_disabled(2, not _data.HasTails)
	kind.visible = _data.HasTails
	graph.present(data)
	$Footer/Back.grab_focus()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _data:
		_translate_filters()

func _translate_filters() -> void:
	kind.set_item_text(0, tr("scatter.edges"))
	kind.set_item_text(1, tr("scatter.head"))
	kind.set_item_text(2, tr("scatter.tail"))
	lane.set_item_text(0, tr("scatter.lanes"))
	for i in _data.Lanes:
		lane.set_item_text(i + 1, tr("scatter.lane") % (i + 1))

func _filter(_index: int) -> void:
	graph.filter(lane.selected - 1, kind.selected)
	_dots_in.play(0.60)
	_stats_in.play(0.55)

func _summarize(first: int, last: int) -> void:
	%RangeLabel.text = "%s   –   %s" % [Graph.timestamp(first), Graph.timestamp(last)]
	%Reset.disabled = first == _data.FirstMs and last == _data.LastMs
	var stats: Dictionary = _data.Measure(first, last, lane.selected - 1, kind.selected)
	var values := [str(stats.count), str(stats.early), str(stats.late), "%+.2f ms" % stats.mean,
		"%.2f ms" % stats.spread, "%.1f" % stats.ur]
	for i in _values.size():
		_values[i].text = values[i] if i < 3 or stats.count else "—"
