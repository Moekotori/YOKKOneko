extends PanelContainer
## Build actions for the clicked record, independent of recycled ranking cards.

signal dismissed
signal score_requested(row: Dictionary)
signal watch_requested(path: String)
signal removal_requested(row: Dictionary)
signal notice(message: String, fields: Array)

const Tuning := preload("res://app/play_tuning.gd")
const ScoreRow := preload("res://pages/song_select/score_row.gd")
const Actions := preload("res://pages/song_select/score_details.gd")
const UI := preload("res://pages/song_select/palette.gd")
const ICONS := {
	"select.score_details": "chart", "studio.watch": "play", "take.mods": "sliders",
	"take.export": "folder", "race.choose": "trophy", "race.selected": "check",
	"select.delete_record": "x",
}
@onready var actions := Actions.new(self)

func _ready() -> void:
	hidden.connect(_clear)
	visibility_changed.connect(func() -> void:
		if is_visible_in_tree():
			$Items.get_child(0).grab_focus()
	)

func prepare(row: Dictionary, index: int, catalog: Node, point: Vector2, tuning: Tuning = null) -> void:
	var details := action("select.score_details", _choose.bind(score_requested, row))
	var path := ScoreRow.path_for(row)
	if path:
		action("studio.watch", _choose.bind(watch_requested, path))
	actions.add_actions(row, index, catalog, tuning)
	var remove := action("select.delete_record", _choose.bind(removal_requested, row))
	remove.add_theme_color_override("font_color", Color("ff91a3"))
	remove.add_theme_color_override("icon_normal_color", Color("ff91a3"))
	reset_size()
	var bounds := get_parent_control().get_global_rect().grow(-12.0)
	var origin := point + Vector2(5, 5)
	if origin.y + size.y > bounds.end.y:
		origin.y = point.y - size.y - 5
	global_position = origin.clamp(bounds.position, bounds.end - size)
	var last: Button = $Items.get_child(-1)
	details.focus_neighbor_top = details.get_path_to(last)
	last.focus_neighbor_bottom = last.get_path_to(details)

func action(caption: String, handler: Callable) -> Button:
	var button := Button.new()
	button.theme_type_variation = &"ChoiceRow"
	button.custom_minimum_size = Vector2(218, 46)
	button.alignment = HORIZONTAL_ALIGNMENT_LEFT
	button.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	button.text = caption
	var cell := UI.ICONS.find(ICONS[caption])
	var icon := AtlasTexture.new()
	icon.atlas = UI.SHEET
	icon.region = Rect2(cell % 8 * 72, floori(cell / 8.0) * 72, 72, 72)
	button.icon = icon
	if handler.is_valid():
		button.pressed.connect(handler)
	$Items.add_child(button)
	return button

func _choose(request: Signal, value: Variant) -> void:
	close()
	request.emit(value)

func status(message: String, fields: Array) -> void:
	close()
	notice.emit(message, fields)

func close() -> void:
	dismissed.emit()

func _clear() -> void:
	for button in $Items.get_children():
		$Items.remove_child(button)
		button.queue_free()
