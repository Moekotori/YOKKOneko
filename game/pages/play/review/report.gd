extends VBoxContainer
## Full result subpage. Tool dialogs may come and go without resetting the cursor.

signal page_changed
signal moment_requested(time_ms: int, practice: bool)
signal section_requested(index: int, practice: bool)

const PageTurn := preload("res://components/transitions/page_turn.gd")
const UI := preload("res://pages/song_select/palette.gd")
const Action := preload("res://pages/play/results/action.gd")
const OffsetPage := preload("res://pages/play/review/offset_plot.tscn")
const SYMBOLS := {
	"scatter.title": "scatter", "trial.title": "sliders", "studio.watch": "play",
	"take.export": "download", "take.failed": "download", "studio.correct": "clock",
}
const IssueText := preload("res://components/issue_text.gd")
@onready var actions: HFlowContainer = $Footer/Actions
var _motion := false
var _origin: Control
var _offsets: Control
var _plot_origin: Control

func set_cover(texture: Texture2D) -> void:
	$Header/Cover.texture = texture

func _ready() -> void:
	$Footer/Back.pressed.connect(close)
	%History.moment_requested.connect(moment_requested.emit)
	%Misses.chosen.connect(section_requested.emit)
	%Misses.draw.connect(_rule.bind(%Misses))
	$Footer.draw.connect(func() -> void:
		$Footer.draw_line(Vector2.ZERO, Vector2(size.x, 0), Color("d3daff30")))

func _rule(section: Control) -> void:
	section.draw_line(Vector2(24, -6), Vector2(section.size.x - 24, -6), Color("ffffff1c"))

func present(result: Dictionary, motion: bool) -> void:
	_leave_offsets(false)
	_motion = motion
	if not visible:
		_origin = get_viewport().gui_get_focus_owner()
		PageTurn.section(self, motion, true)
		show()
		page_changed.emit()
	var track := PackedStringArray()
	for field in ["title", "layout", "version", "judgement"]:
		if result.get(field, "") and not (field == "version" and result[field] == result.get("layout", "")):
			track.append(result[field])
	track.append("%s  %s" % [result.get("star_system", "YOKKO"), UI.rating_text(UI.score_rating(result))])
	$Header/Track.text = "   ·   ".join(track).replace("\n", " ")
	$Header/Accuracy.text = "%.2f%%" % result.accuracy
	if result.get("momo", false):
		$Header/Note.display("")
	elif result.practice or result.watched or result.get("failure", "None") != "None":
		$Header/Note.display("studio.unsigned")
	elif result.previous >= 0:
		$Header/Note.display("studio.comparison",
			[result.previous, result.score - result.previous, result.accuracy - result.personal])
	else:
		$Header/Note.display("studio.first")
	%History.visible = result.has("performance")
	%Curve.visible = not %History.visible
	if %History.visible:
		%History.present(result)
	else:
		%Curve.curve = result.curve
		%Curve.queue_redraw()
	var sections: PackedInt32Array = result.get("sections", PackedInt32Array())
	%Misses.visible = not sections.is_empty()
	if %Misses.visible:
		%Misses.present(sections, result.end, result.review)
	%ReplayComparison.visible = not result.get("comparison", {}).is_empty()
	%Compare.visible = %ReplayComparison.visible
	if %Compare.visible:
		%ReplayComparison.present(result.comparison)
	%Timing.present(result)
	status("")
	if result.get("score_warning", "") and result.warning:
		status("studio.save_warnings", [IssueText.new(result.score_warning), IssueText.new(result.warning)])
	elif result.get("score_warning", ""):
		status("%s · %s", [&"studio.score_failed", IssueText.new(result.score_warning)])
	elif result.warning:
		status("studio.trace_error", [IssueText.new(result.warning)])
	%Scroll.scroll_vertical = 0
	$Footer/Back.grab_focus()

func open_offsets(data: RefCounted) -> void:
	if _offsets or not visible:
		return
	PageTurn.section(self, _motion, true)
	_plot_origin = get_viewport().gui_get_focus_owner()
	%Scroll.hide()
	$Status.hide()
	$Footer.hide()
	$Header/Title.text = "scatter.title"
	_offsets = OffsetPage.instantiate()
	add_child(_offsets)
	_offsets.back_requested.connect(back)
	_offsets.present(data)

func back() -> void:
	if _offsets:
		PageTurn.section(self, _motion, false)
		_leave_offsets(true)
	else:
		close()

func _leave_offsets(restore_focus: bool) -> void:
	if not _offsets:
		return
	remove_child(_offsets)
	_offsets.queue_free()
	_offsets = null
	$Header/Title.text = "studio.report"
	%Scroll.show()
	$Footer.show()
	$Status.visible = not $Status.text.is_empty()
	if restore_focus:
		if is_instance_valid(_plot_origin) and _plot_origin.is_visible_in_tree():
			_plot_origin.grab_focus()
		else:
			$Footer/Back.grab_focus()
	_plot_origin = null

func action(caption: String, handler: Callable, _highlight := false, fields: Array = []) -> Button:
	var button := Action.new()
	button.symbol = SYMBOLS.get(caption, "trophy")
	actions.add_child(button)
	if fields.is_empty():
		button.text = caption
	else:
		button.display(caption, fields)
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	button.custom_minimum_size = Vector2(168, 70)
	if handler.is_valid():
		button.pressed.connect(handler)
	return button

func status(message: String, fields: Array = []) -> void:
	$Status.display(message, fields)
	$Status.visible = not _offsets and not message.is_empty()

func clear_actions() -> void:
	for child in actions.get_children():
		actions.remove_child(child)
		child.queue_free()

func close(animate := true) -> void:
	if not visible:
		return
	if animate:
		PageTurn.section(self, _motion, false)
	_leave_offsets(false)
	hide()
	page_changed.emit()
	if is_instance_valid(_origin) and _origin.is_visible_in_tree():
		_origin.grab_focus()
	_origin = null
	clear_actions()
	%History.present({})
	%Curve.curve = PackedFloat64Array()
	%Timing.clear()
