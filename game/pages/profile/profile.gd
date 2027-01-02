extends Node

signal closed
signal find_pattern(label: String, keys: int)
signal avatar_changed(texture: Texture2D)
signal player_name_changed(value: String)
const AvatarPicker := preload("res://pages/profile/avatar_picker.tscn")
const NameEditor := preload("res://pages/profile/name_editor.tscn")
const Plot := preload("res://components/performance_plot.gd")
const UI := preload("res://pages/song_select/palette.gd")
const Skills := preload("res://pages/profile/skills.gd")
const Rating := preload("res://components/difficulty/rating_sheet.gd")
@onready var _records_in := preload("res://components/motion/reveal.gd").new($View.items)
const RECORDS_SIZE := Vector2(1150, 926)
@onready var view := $View

func _ready() -> void:
	var picker := AvatarPicker.instantiate()
	picker.changed.connect(avatar_changed.emit)
	$View.add_header_action(picker)
	var editor := NameEditor.instantiate()
	editor.changed.connect(player_name_changed.emit)
	$View.add_header_action(editor)
	$View.dismissed.connect(editor.reset)
	$View.dismissed.connect(closed.emit)
	$View.dismissed.connect($Model.Cancel)
	$View.dismissed.connect($Backup.Cancel)
	$Backup.Finished.connect(_backed_up)
	$Model.Loaded.connect(_show)
	$Model.SkillsLoaded.connect(_offer_skills)

func open_preview(motion: bool) -> void:
	$View.present("stats.title", "avatar.hint", Vector2(960, 268), motion)

func open(motion := true, algorithm := 0, catalog: Node = null, preview: Node = null) -> void:
	$View.present("stats.title", "stats.note", RECORDS_SIZE, motion)
	$View.status("select.loading")
	$Model.ReadProfile(algorithm, catalog, preview)

func _show(data: Dictionary, warning: String) -> void:
	if not $View.visible:
		return
	$View.status(warning)
	if data.is_empty():
		if OS.has_feature("windows"):
			$View.action("profile.backup", _backup)
		return
	_records_in.play(0.42, 0.18)
	var heading: HBoxContainer = $View.row()
	$View.label(heading, "stats.rounds", UI.PINK, 25, [data.plays])
	$View.label(heading, "stats.total", UI.LIGHT, 25, [data.points])
	var seconds := floori(data.time_ms / 1000.0)
	$View.label(heading, "stats.time", Plot.MINT, 24, [seconds / 3600, seconds / 60 % 60, seconds % 60])
	if OS.has_feature("windows"):
		$View.button(heading, "profile.backup", _backup)
	if data.plays == 0:
		$View.status(warning if warning else "stats.no_scores")
		return
	if data.has("skills4"):
		_offer_skills(data, warning)
	var details: HBoxContainer = $View.row()
	$View.label(details, "stats.recent", UI.LIGHT, 22, [data.accuracy, data.combo])
	var plot := Plot.new()
	plot.curve = data.recent
	$View.items.add_child(plot)
	var titles: HBoxContainer = $View.row()
	$View.label(titles, "stats.4k", Plot.MINT, 22, [data.four_count])
	$View.label(titles, "stats.7k", UI.PINK, 22, [data.seven_count])
	var lines: HBoxContainer = $View.row()
	for mode: String in ["four", "seven"]:
		var graph := Plot.new()
		graph.curve = data[mode]
		graph.accent = Plot.MINT if mode == "four" else UI.PINK
		graph.percentage = false
		lines.add_child(graph)
	$View.paragraph($View.items, "stats.explain", UI.MUTED, 18, [data.star_system])

func _backup() -> void:
	$View.status("profile.backing_up")
	$Backup.Start()

func _backed_up(problem: String) -> void:
	$View.status(problem if problem else "profile.backed_up")
	OS.shell_open(ProjectSettings.globalize_path("user://backups"))

func _offer_skills(data: Dictionary, warning: String) -> void:
	if not $View.visible:
		return
	var keys := 7 if data.skills4.is_empty() and not data.skills7.is_empty() else 4
	for mode in [4, 7]:
		if data.has("rating%d" % mode):
			$View.action("%dK   ·   Rating   %.2f" % [mode, data["rating%d" % mode].overall],
				_rating.bind(data, warning, mode), true)
	$View.action("skills.open", _skills.bind(data, warning, keys), true)

func _rating(data: Dictionary, warning: String, keys: int) -> void:
	Rating.player($View, data["rating%d" % keys], keys, _find_pattern if find_pattern.has_connections() else Callable())
	$View.action("stats.title", _records.bind(data, warning))
	$View.action("skills.open", _skills.bind(data, warning, keys))
	var other := 7 if keys == 4 else 4
	if data.has("rating%d" % other):
		$View.action("%dK" % other, _rating.bind(data, warning, other))

func _find_pattern(label: String, keys: int) -> void:
	$View.close()
	find_pattern.emit(label, keys)

func _skills(data: Dictionary, warning: String, keys: int) -> void:
	Skills.present($View, data, keys, _find_pattern if find_pattern.has_connections() else Callable())
	$View.action("stats.title", _records.bind(data, warning))
	if data.has("rating%d" % keys):
		$View.action("rating.title", _rating.bind(data, warning, keys))
	for mode in [4, 7]:
		var button: Button = $View.action("%dK" % mode, _skills.bind(data, warning, mode), keys == mode)
		button.custom_minimum_size.x = 105
		if keys == mode:
			button.grab_focus()

func _records(data: Dictionary, warning: String) -> void:
	$View.present("stats.title", "stats.note", RECORDS_SIZE, false)
	_show(data, warning)
