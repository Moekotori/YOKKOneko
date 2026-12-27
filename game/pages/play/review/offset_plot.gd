extends VBoxContainer

const UI := preload("res://pages/song_select/palette.gd")
const Graph := preload("res://pages/play/review/offset_graph.gd")
const LABELS := ["scatter.hits", "scatter.early", "scatter.late", "scatter.mean", "scatter.spread", "UR"]
var _data: RefCounted
var _values: Array[Label] = []
@onready var graph: Graph = $Graph
@onready var lane: OptionButton = $Controls/Lane
@onready var kind: OptionButton = $Controls/Kind

func _ready() -> void:
	$Controls/Reset.pressed.connect(graph.reset)
	graph.selected.connect(_summarize)
	lane.item_selected.connect(_filter)
	kind.item_selected.connect(_filter)
	for title: String in LABELS:
		var column := VBoxContainer.new()
		column.size_flags_horizontal = SIZE_EXPAND_FILL
		$Stats.add_child(column)
		var caption := Label.new()
		caption.text = title
		caption.add_theme_color_override("font_color", UI.MUTED)
		caption.add_theme_font_size_override("font_size", 18)
		column.add_child(caption)
		var value := Label.new()
		value.add_theme_font_size_override("font_size", 26)
		value.add_theme_color_override("font_color", UI.LIGHT)
		column.add_child(value)
		_values.append(value)
	_values[1].add_theme_color_override("font_color", Graph.INKS[0].lightened(0.15))
	_values[2].add_theme_color_override("font_color", UI.PINK)
	resized.connect(_fit)
	_fit()

func _fit() -> void:
	$Stats.columns = 3 if size.x < 875 else 6

func present(data: RefCounted) -> void:
	_data = data
	kind.clear()
	kind.add_item(tr("scatter.edges"))
	kind.add_item(tr("scatter.head"))
	kind.add_item(tr("scatter.tail"))
	kind.set_item_disabled(2, not _data.HasTails)
	kind.visible = _data.HasTails
	lane.clear()
	lane.add_item(tr("scatter.lanes"))
	for i in _data.Lanes:
		lane.add_item(tr("scatter.lane") % (i + 1))
	graph.present(data)

func _filter(_index: int) -> void:
	graph.filter(lane.selected - 1, kind.selected)

func _summarize(first: int, last: int) -> void:
	$Controls/RangeLabel.text = "%s   –   %s" % [Graph.timestamp(first), Graph.timestamp(last)]
	$Controls/Reset.disabled = first == _data.FirstMs and last == _data.LastMs
	var stats: Dictionary = _data.Measure(first, last, lane.selected - 1, kind.selected)
	var values := [str(stats.count), str(stats.early), str(stats.late), "%+.2f ms" % stats.mean,
		"%.2f ms" % stats.spread, "%.1f" % stats.ur]
	for i in _values.size():
		_values[i].text = values[i] if i < 3 or stats.count else "—"
