extends Node

signal closed
const Plot := preload("res://components/performance_plot.gd")
const UI := preload("res://pages/song_select/palette.gd")

func _ready() -> void:
	$View.dismissed.connect(closed.emit)
	$Model.Loaded.connect(_show)

func open(motion := true, algorithm := 0) -> void:
	$View.present("stats.title", "stats.note", Vector2(1150, 864), motion)
	$View.status("select.loading")
	$Model.ReadProfile(algorithm)

func _show(data: Dictionary, warning: String) -> void:
	if not $View.visible:
		return
	$View.status(warning)
	if data.is_empty():
		return
	$View.clear_rows()
	var heading: HBoxContainer = $View.row()
	$View.label(heading, tr("stats.rounds") % data.plays, UI.PINK, 25)
	$View.label(heading, tr("stats.total") % data.points, UI.LIGHT, 25)
	var seconds := floori(data.time_ms / 1000.0)
	$View.label(heading, tr("stats.time") % [seconds / 3600, seconds / 60 % 60, seconds % 60], Plot.MINT, 24)
	if data.plays == 0:
		$View.status("stats.no_scores")
		return
	var details: HBoxContainer = $View.row()
	$View.label(details, tr("stats.recent") % [data.accuracy, data.combo])
	var plot := Plot.new()
	plot.curve = data.recent
	$View.items.add_child(plot)
	var titles: HBoxContainer = $View.row()
	$View.label(titles, tr("stats.4k") % data.four_count, Plot.MINT)
	$View.label(titles, tr("stats.7k") % data.seven_count, UI.PINK)
	var lines: HBoxContainer = $View.row()
	for mode: String in ["four", "seven"]:
		var graph := Plot.new()
		graph.curve = data[mode]
		graph.accent = Plot.MINT if mode == "four" else UI.PINK
		graph.percentage = false
		lines.add_child(graph)
	$View.label($View.row(), tr("stats.explain") % data.star_system, UI.MUTED, 18).autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
