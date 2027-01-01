extends Control
## Result presentation and keyboard navigation. The page owns round transitions.
signal moment_requested(time_ms: int, practice: bool)
signal analysis_requested
signal retry_requested
signal watch_requested
signal leave_requested
signal summary_changed(visible: bool, detail: bool)

const Navigation := preload("res://pages/play/menu_navigation.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const UI := preload("res://pages/song_select/palette.gd")
var failure_heading := ""
var failed := false
var _result: Dictionary
var _watching := false
var _motion := false
var _retry_key := ""
var _player_name := ""
@onready var _retry_size: int = $Continue.get_theme_font_size("font_size")

func set_cover(texture: Texture2D) -> void:
	$Board.set_cover(texture)

func _ready() -> void:
	$BoardSwitch.pressed.connect(_switch_board)
	$Board.moment_requested.connect(moment_requested.emit)
	$Board.editing_changed.connect(_editing)
	$Continue.pressed.connect(func() -> void:
		if _result.get("history", false):
			watch_requested.emit()
		else:
			retry_requested.emit()
	)
	$Return.pressed.connect(leave_requested.emit)
	$Analysis.pressed.connect(analysis_requested.emit)
	$Inspect.pressed.connect(func() -> void:
		$Analysis.grab_focus()
		analysis_requested.emit()
	)

func clear() -> void:
	_result = {}
	$Board.clear()

func editing_layout() -> bool:
	return $Board.visible and $Board.editing

func editor_input(event: InputEvent) -> bool:
	return $Board.handle(event)

func _editing(value: bool) -> void:
	for node: Control in [$Return, $Analysis, $Continue, $Settings, $ModSummary, $BoardSwitch]:
		node.visible = not value

func _switch_board() -> void:
	if not _result.get("history", false) and $Board.layout.save(not $Board.visible) != OK:
		push_warning(tr("studio.save_error"))
	PageTurn.dissolve(self, _motion)
	_show_board(not $Board.visible)

func _show_board(value: bool) -> void:
	$Board.visible = value
	summary_changed.emit(not value, value)
	$BoardSwitch.text = "board.classic" if value else "board.open"
	for node: Control in [$Chart, $Heading, $Rank, $Score, $Metrics, $Grades, $Timing, $Inspect]:
		node.visible = not value
	$Timing.visible = not value and not _result.get("history_status", "")
	queue_redraw()

func set_player_name(value: String) -> void:
	_player_name = value

func set_track(title: String, fields: Array = []) -> void:
	# Loading may fail before the bridge has a result snapshot.
	$Track.display(title, fields)

func navigate(event: InputEventKey) -> bool:
	if failed and event.keycode in [KEY_UP, KEY_DOWN]:
		return Navigation.handle(event, [$Continue, $Return], $Analysis)
	var order: Array = [$Return, $Analysis]
	if $Continue.visible:
		order.append($Continue)
	if $BoardSwitch.visible:
		order.insert(1, $BoardSwitch)
	return Navigation.handle(event, order, $Analysis, true)

func present(r: Dictionary, watching: bool, retry_key: String, message: String, motion := false) -> void:
	preload("res://components/motion/preference.gd").apply(self, motion)
	_motion = motion
	_result = r
	_watching = watching
	_retry_key = retry_key
	$Board.cancel()
	$Board.hide()
	$BoardSwitch.visible = r.has("performance")
	var available := not r.is_empty()
	var history: bool = r.get("history", false)
	failed = available and not watching and not history and r.failure != "None"
	failure_heading = "mods.fail." + r.failure if failed and r.failure != "Health" else ""
	for node: Control in [$Chart, $Rank, $Score, $Metrics, $Grades, $Timing, $ModSummary, $Settings,
			$Inspect, $Analysis, $Continue]:
		node.visible = available
	$Track.visible = not available
	$Details.visible = not available
	$Error.visible = not available
	$Heading.visible = available
	$Details.display("" if available else message)
	queue_redraw()
	if not available:
		summary_changed.emit(false, false)
		$Score.text = ""
		return
	$Heading.text = failure_heading if failure_heading else ("replays.results" if watching else "play.results")
	$Heading.modulate = UI.PINK if failure_heading else Color.WHITE
	if history:
		$Heading.text = "select.score_details"
		$Continue.visible = r.can_watch
		$Continue.text = "studio.watch"
		$Continue.symbol = "play"
		$Analysis.text = "select.score_actions"
		$Analysis.symbol = "sliders"
		$Inspect.accessibility_name = $Analysis.text
	$Rank.present("F" if failed else r.get("grade", ""))
	$Score.text = "%07d" % r.score if r.score >= 0 else "—"
	_translate(r)
	_show_board(not history and $BoardSwitch.visible and $Board.layout.enabled)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and not _result.is_empty():
		_translate(_result)

func _translate(r: Dictionary) -> void:
	if not r.get("history", false):
		_retry_label(_watching, _retry_key)
	var performer: String = _player_name if _player_name else tr("profile.player")
	if _watching:
		performer = r.get("player", "")
	elif r.get("watched", false):
		performer = tr("mods.CN" if r.get("cinema", false) else "mods.AD")
	elif r.practice:
		var mode := "studio.practice" if r.get("from", -1) >= 0 else "results.drill"
		performer = ("NSV" if r.get("nsv", false) else tr(mode)) + "     /     " + performer
	var title: Label = $Heading
	var width := title.get_theme_font("font").get_string_size(tr(title.text), HORIZONTAL_ALIGNMENT_LEFT,
			-1, title.get_theme_font_size("font_size")).x
	if r.has("performance"):
		$Board.present(r, performer, failure_heading)
	$Chart.present(r, title.position.x + width, performer)
	$Metrics.present(r, _watching, failed)
	$Grades.present(r)
	$Timing.offset_top = $Grades.offset_bottom + 18.0
	$Timing.present(r)
	$ModSummary.text = r.mods if r.mods else tr("mods.none")
	$ModSummary.tooltip_text = $ModSummary.text
	var rate: float = r.get("rate", 1.0)
	var speed := "%s×" % String.num(rate, 4) if rate > 0 else tr("results.variable")
	var settings: Label = $Settings
	if r.get("history_status", ""):
		settings.text = r.judgement
		settings.tooltip_text = settings.text
		return
	settings.text = "%s  %s  ·  %s  ·  %s  %+d ms" % [tr("hud.rate"), speed,
		tr("results.multiplier") % String.num(r.get("multiplier", 1.0), 4), tr("offset.total"), r.get("offset_ms", 0)]
	settings.tooltip_text = settings.text
	var length := settings.get_theme_font("font").get_string_size(settings.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 20).x
	settings.add_theme_font_size_override("font_size", clampi(floori((settings.size.x - 4) * 20 / length), 16, 20))

func _draw() -> void:
	if _result.is_empty():
		return
	draw_line(Vector2(0, 865), Vector2(size.x, 865), Color("d3daff30"), 1.0)

func _retry_label(watching: bool, retry_key: String) -> void:
	var button: Button = $Continue
	var again := tr("play.rewatch") if watching else tr("play.again")
	var hint := tr("play.hold_key") % retry_key
	var label := again % hint
	var font := button.get_theme_font("font")
	var width := button.size.x - button.get_theme_stylebox("normal").get_minimum_size().x - 4
	var px := _retry_size
	button.tooltip_text = label
	if font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x > width:
		label = (again % "").strip_edges() + "\n" + hint
		while px > 14 and font.get_multiline_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x > width:
			px -= 1
	button.add_theme_font_size_override("font_size", px)
	button.text = label
