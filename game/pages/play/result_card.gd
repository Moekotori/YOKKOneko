extends Control
## Result presentation and keyboard navigation. The page owns round transitions.
signal moment_requested(time_ms: int, practice: bool)
signal analysis_requested
signal retry_requested
signal watch_requested
signal leave_requested
signal view_changing

const Navigation := preload("res://pages/play/menu_navigation.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
const UI := preload("res://pages/song_select/palette.gd")
var failure_heading := ""
var failed := false
var _result: Dictionary
var _watching := false
var _motion := false
var _player_name := ""
@onready var export_button: Button = $Export

func set_cover(texture: Texture2D) -> void:
	$Chart.set_cover(texture)
	$Board.set_cover(texture)

func _ready() -> void:
	$BoardSwitch.pressed.connect(_switch_board)
	$Board.moment_requested.connect(moment_requested.emit)
	$Board.editing_changed.connect(_update_footer)
	$Continue.pressed.connect(func() -> void:
		if _result.get("history", false):
			watch_requested.emit()
		else:
			retry_requested.emit()
	)
	$Return.pressed.connect(leave_requested.emit)
	$Analysis.pressed.connect(analysis_requested.emit)
	for area: BaseButton in [$Inspect, $InspectScore]:
		area.pressed.connect(_inspect)
		$Analysis.link_area(area)

func _inspect() -> void:
	$Analysis.grab_focus()
	analysis_requested.emit()

func clear() -> void:
	_result = {}
	$Board.clear()

func editing_layout() -> bool:
	return $Board.visible and $Board.editing

func editor_input(event: InputEvent) -> bool:
	return $Board.handle(event)

func _update_footer(editing: bool) -> void:
	if editing:
		view_changing.emit()
	var show_actions := not editing and not _result.is_empty()
	var history: bool = _result.get("history", false)
	$Return.visible = not editing
	$Settings.visible = show_actions
	$ModSummary.visible = show_actions
	$RivalNotice.visible = show_actions and _result.has("rival_notice")
	$BoardSwitch.visible = show_actions and _result.has("performance")
	$Analysis.visible = show_actions and not history
	export_button.visible = show_actions and history and _result.can_watch
	$Continue.visible = show_actions and (not history or _result.can_watch)

func back_to_summary() -> bool:
	if not $Board.visible:
		return false
	_switch_board()
	return true

func _switch_board() -> void:
	view_changing.emit()
	if not _result.get("history", false) and $Board.layout.save(not $Board.visible) != OK:
		push_warning(tr("studio.save_error"))
	PageTurn.section(self, _motion, not $Board.visible)
	_show_board(not $Board.visible)

func _show_board(value: bool) -> void:
	$Board.visible = value
	$BoardSwitch.text = "board.classic" if value else "board.open"
	for node: Control in [$Chart, $Heading, $Rank, $Score, $Metrics, $Grades]:
		node.visible = not value
	for area: Control in [$Inspect, $InspectScore]:
		area.visible = not value and not _result.get("history", false)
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
	var order: Array = [$Return]
	for button: Button in [$BoardSwitch, $Analysis, export_button, $Continue]:
		if button.visible:
			order.append(button)
	var fallback := $Analysis if $Analysis.visible else ($Continue if $Continue.visible else $Return)
	return Navigation.handle(event, order, fallback, true)

func present(r: Dictionary, watching: bool, message: String, motion := false) -> void:
	preload("res://components/motion/preference.gd").apply(self, motion)
	_motion = motion
	_result = r
	_watching = watching
	$Board.cancel()
	$Board.hide()
	var available := not r.is_empty()
	var history: bool = r.get("history", false)
	failed = available and not watching and not history and r.failure != "None"
	failure_heading = "mods.fail." + r.failure if failed and r.failure != "Health" else ""
	for node: Control in [$Chart, $Rank, $Score, $Metrics, $Grades, $Timing, $Inspect, $InspectScore]:
		node.visible = available
	_update_footer(false)
	$Track.visible = not available
	$Details.visible = not available
	$Error.visible = not available
	$Heading.visible = available
	$Details.display("" if available else message)
	queue_redraw()
	if not available:
		$Score.text = ""
		return
	$Heading.text = failure_heading if failure_heading else ("replays.results" if watching else "play.results")
	$Heading.modulate = UI.PINK if failure_heading else Color.WHITE
	if history:
		$Heading.text = "select.score_details"
	$Continue.text = "studio.watch" if history else ("play.rewatch" if watching else "play.again")
	$Continue.symbol = "play" if history else "retry"
	$Rank.present("F" if failed else r.get("grade", ""))
	var points: int = r.o2_score if r.get("o2_score", -1) >= 0 else r.score
	$Score.text = "%07d" % points if points >= 0 else "—"
	$Score.add_theme_font_size_override("font_size", 104 if $Score.text.length() <= 7 else 85)
	_translate(r)
	_show_board(not history and $BoardSwitch.visible and $Board.layout.enabled)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and not _result.is_empty():
		_translate(_result)

func _translate(r: Dictionary) -> void:
	var performer: String = _player_name if _player_name else tr("profile.player")
	if _watching:
		performer = r.get("player", "")
	elif r.get("momo", false):
		performer = ""
	elif r.get("watched", false):
		performer = tr("mods.CN" if r.get("cinema", false) else "mods.AD")
	elif r.practice:
		var mode := "studio.practice" if r.get("from", -1) >= 0 else "results.drill"
		performer = ("NSV" if r.get("nsv", false) else tr(mode)) + "     /     " + performer
	if r.has("performance"):
		$Board.present(r, performer, failure_heading)
	$Chart.present(r, performer)
	$Metrics.present(r, _watching, failed)
	$Grades.present(r)
	$Timing.offset_top = $Grades.offset_bottom + 18.0
	$Timing.present(r)
	$ModSummary.text = r.mods if r.mods else tr("mods.none")
	$ModSummary.tooltip_text = $ModSummary.text
	$RivalNotice.text = tr("race.skipped") + "\n" + tr(r.rival_notice) if r.has("rival_notice") else ""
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
