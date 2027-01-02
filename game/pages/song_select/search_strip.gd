extends Control
## Present the current filters without putting generated search terms in the text field.

signal options_requested

const UI := preload("res://pages/song_select/palette.gd")
const Action := preload("res://pages/song_select/action.gd")
const ButtonFace := preload("res://pages/song_select/filter_button.gd")
const FORMATS := preload("res://pages/song_select/navigation.gd").FORMATS
const Mania := preload("res://app/mania_bindings.gd")
const SCRATCH := {0: "select.scratch_any", 1: "select.with_scratch", 2: "select.no_scratch"}
const ORDER := {0: "select.title", 1: "select.by_artist", 2: "BPM", 3: "select.length",
	4: "select.difficulty", 5: "select.by_mapper", 6: "select.by_source", 7: "select.by_added",
	8: "select.by_ranked", 9: "select.by_played", 10: "select.by_submitted"}
const GROUPS := {0: "select.none", 3: "select.collections", 5: "select.by_artist", 6: "select.by_mapper",
	7: "select.by_added", 8: "select.difficulty", 9: "select.by_status", 10: "BPM",
	11: "select.by_source", 12: "select.by_played", 13: "select.title", 14: "select.by_length",
	15: "select.by_ranked", 16: "select.by_grade", 17: "select.by_keys", 18: "select.favourites"}

var _base := UI.panel(Color("121425ef"), 0)
var _field := ButtonFace.face(Color("282b40"))
var _focus := ButtonFace.face(Color("202338"), UI.PINK)
var _right := 0.0
var _count := -1
@onready var query: LineEdit = $Query
@onready var _action: Action = $Query/Action
@onready var _focus_in := preload("res://components/motion/reveal.gd").new(self, queue_redraw)
@onready var stars := $Stars
@onready var sort_button: ButtonFace = $Sort
@onready var group_button: ButtonFace = $Group
@onready var key_button: ButtonFace = $Keys
@onready var scratch_button: ButtonFace = $Scratch
@onready var filter_button: ButtonFace = $Filters
@onready var format_button: ButtonFace = $Format
@onready var _group_left: float = $Group.offset_left
@onready var _field_right: float = $Query.offset_right

func _ready() -> void:
	_base.corner_radius_bottom_left = 12
	_action.pressed.connect(_activate_query)
	query.text_changed.connect(_sync_action.unbind(1))
	sort_button.items = ORDER.duplicate()
	group_button.items = GROUPS
	key_button.items = {0: "select.filter_all"}
	for width: int in Mania.WIDTHS:
		key_button.items[width] = "%dK" % width
	scratch_button.items = SCRATCH
	scratch_button.compact_items = {0: "select.scratch", 1: "select.scratch_on", 2: "select.scratch_off"}
	format_button.items = {0: "select.filter_all"}
	for id in range(1, FORMATS.size()):
		format_button.items[id] = FORMATS[id]
	query.focus_entered.connect(_focus_changed)
	query.focus_exited.connect(_focus_changed)
	stars.interacted.connect(query.release_focus)
	$Options.pressed.connect(options_requested.emit)

func _activate_query() -> void:
	query.grab_focus()
	if not query.text.is_empty():
		query.clear()

func _sync_action() -> void:
	var empty := query.text.is_empty()
	var glyph := "search" if empty else "x"
	if _action.glyph != glyph:
		_action.set_icon(glyph)
		_action.accessibility_name = query.placeholder_text if empty else "download.clear_range"

func _focus_changed() -> void:
	_action.active = query.has_focus()
	var start := 1.0 - _focus_in.amount
	_focus_in.finish()
	_focus_in.play(start, 0.14)
	queue_redraw()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_show_count()

func select_sort(order: int, preserve_order: bool) -> void:
	sort_button.items[0] = "select.source_order" if preserve_order else "select.title"
	sort_button.select(order)

func select_scratch(value: int, available: bool) -> void:
	scratch_button.visible = available
	scratch_button.select(value)
	stars.offset_right = (scratch_button.offset_left if available else filter_button.offset_left) - 6

func pack_mode(browsing: bool, grouping: int) -> void:
	group_button.select(grouping)
	$Options.visible = not browsing
	sort_button.visible = not browsing
	group_button.offset_left = sort_button.offset_left if browsing else _group_left
	query.offset_right = $Options.offset_right if browsing else _field_right
	var hint := "select.find_group" if grouping > 3 else "select.find_collection"
	query.placeholder_text = hint if browsing else "select.find"
	if query.text.is_empty():
		_action.accessibility_name = query.placeholder_text
	query.tooltip_text = hint if browsing else "select.search"
	queue_redraw()

func listed(count: int) -> void:
	_count = count
	# Restoring a saved query assigns text without emitting text_changed.
	_sync_action()
	# A filter with no matches still needs a way back into the range editor.
	$Options.disabled = count <= 0 and query.text.is_empty() and filter_button.selected == 0
	_show_count()

func _show_count() -> void:
	var matches: Label = $Query/Matches
	matches.text = tr("select.result_count") % _count if _count >= 0 else ""
	matches.add_theme_color_override("font_color", UI.PINK if _count == 0 else Color("ffdc83"))

func extend_background(right: float) -> void:
	_right = right
	queue_redraw()

func _draw() -> void:
	var skew := ButtonFace.SLOPE
	draw_set_transform_matrix(Transform2D(Vector2.RIGHT, Vector2(-skew, 1), Vector2(size.y * skew, 0)))
	draw_style_box(_base, Rect2(0, 0, size.x + _right, size.y))
	draw_set_transform(Vector2.ZERO)
	var field := query.get_rect()
	var strength := _focus_in.amount if query.has_focus() else 1.0 - _focus_in.amount
	draw_style_box(_field, field)
	if strength > 0.0:
		_focus.bg_color.a = strength
		_focus.border_color.a = strength
		draw_style_box(_focus, field)
