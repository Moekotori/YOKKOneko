extends Control
## Keep shelf navigation and file actions together. Reserve the right side for chart and system controls.

signal shelf_requested(index: int)

const UI := preload("res://pages/song_select/palette.gd")
const Action := preload("res://pages/song_select/action.gd")
const TabMotion := preload("res://components/tab_motion.gd")
@onready var _tabs := [$All, $Favourites, $Recent, $Collections]
@onready var _tab_width: float = $All.size.x
@onready var _mark := TabMotion.new(self, Vector2($All.position.x, $All.size.x))
var _first := Vector2.ZERO
var _last := Vector2.ZERO
var _offset_text := "0"
var _grouped := false

func _ready() -> void:
	for i in _tabs.size():
		_tabs[i].pressed.connect(shelf_requested.emit.bind(i))
	$All.active = true
	_mark.moved.connect(queue_redraw.unbind(1))
	resized.connect(_fit)
	_update_labels()
	_fit()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_update_labels()
		_fit()

func _update_labels() -> void:
	$Offset.set_caption(tr("offset.entry") % _offset_text)
	var back := "select.back_groups" if _grouped else "select.back_collections"
	$PackBack.tooltip_text = tr(back) + "\n" + $PackBack/Name.text

func select_shelf(index: int, animate: bool) -> void:
	for i in _tabs.size():
		_tabs[i].active = i == index
	var tab: Control = _tabs[index]
	_mark.move_to(Vector2(tab.position.x, tab.size.x), animate)

func settle() -> void:
	_mark.settle()

func set_actions(stars: bool, profile: bool, timing: bool) -> void:
	$Rating.visible = stars
	$Profile.visible = profile
	$Offset.visible = timing
	_fit()

func set_timing_offset(ms: int) -> void:
	$Offset.active = ms != 0
	_offset_text = "%+d" % ms if ms else "0"
	$Offset.set_caption(tr("offset.entry") % _offset_text)

func clear_rating() -> void:
	$Rating.active = false
	$Rating.set_caption("studio.star_system")
	$Rating.tooltip_text = "studio.star_system"

func show_rating(chart: Dictionary, tooltip: String) -> void:
	if not $Rating.visible:
		$Rating.show()
		_fit()
	$Rating.active_color = UI.Difficulty.accent(UI.color_level(chart))
	$Rating.active = true
	$Rating.set_caption("%s %s" % [chart.star_system, UI.rating_text(chart)])
	$Rating.tooltip_text = tr("studio.star_system") + "\n" + tooltip

func set_downloads(enabled: bool) -> void:
	if $Downloads.visible != enabled:
		$Downloads.visible = enabled
		_fit()

func set_dan(enabled: bool) -> void:
	$Dan.visible = enabled
	$Dan.active_color = UI.PINK
	$Dan.active = true
	_fit()

func set_pack(name_text: String, dynamic: bool) -> void:
	if _grouped == dynamic and $PackBack/Name.text == name_text:
		return
	_grouped = dynamic
	$Collections.tooltip_text = "select.group_by" if dynamic else "select.collections_hint"
	$Collections.accessibility_name = "select.group_by" if dynamic else "select.collections"
	$PackBack.visible = not name_text.is_empty()
	$PackBack/Name.text = name_text
	_update_labels()
	_fit()

func _settings_edge() -> float:
	if $Offset.visible:
		return size.x + $Offset.offset_left
	if $Rating.visible:
		return size.x + $Rating.offset_left
	return size.x + $Volume.offset_left

func _fit() -> void:
	var right: Control = $Rating if $Rating.visible else $Volume
	$Offset.offset_right = right.offset_left - 4
	$Offset.offset_left = $Offset.offset_right - (165 if size.x < 1800 else 185)
	var edge := _settings_edge()
	var x := roundf($Brand.offset_right - size.y * Action.SLOPE * 0.5)
	var room: float = edge - x - 40 - $Open.size.x
	if $Downloads.visible:
		room -= $Downloads.size.x
	if $PackBack.visible:
		room -= 160
	if $Dan.visible:
		var compact := room < 112 + 54 * _tabs.size()
		$Dan.size.x = 60 if compact else 112
		$Dan.set_caption("" if compact else "dan.short")
		room -= $Dan.size.x
	var icon_width := clampf(floorf(room / _tabs.size()), 54, _tab_width)
	for tab in _tabs:
		tab.position.x = x
		tab.size.x = icon_width
		if tab.active:
			_mark.move_to(Vector2(x, tab.size.x), false)
		x += tab.size.x
	$Open.position.x = x + 23
	$Downloads.position.x = $Open.offset_right
	$Dan.position.x = $Downloads.offset_right if $Downloads.visible else $Open.offset_right
	if $PackBack.visible:
		var pack := $PackBack
		pack.position.x = ($Dan.offset_right if $Dan.visible else $Dan.position.x) + 8
		var title: Label = $PackBack/Name
		var width := title.get_theme_font("font").get_string_size(title.text,
			HORIZONTAL_ALIGNMENT_LEFT, -1, title.get_theme_font_size("font_size")).x
		pack.size.x = clampf(width + 62, 54, maxf(54, edge - pack.position.x - 8))
		title.visible = pack.size.x >= 105
	queue_redraw()

func extend_background(first: Vector2, last: Vector2) -> void:
	_first = first
	_last = last
	queue_redraw()

func _draw() -> void:
	var h := size.y
	draw_rect(Rect2(-_first.x, -_first.y, size.x + _first.x + _last.x, h + _first.y), Color("101327f2"))
	draw_line(Vector2(-_first.x, h), Vector2(size.x + _last.x, h), Color("d3d7ff24"), 1.0)
	var cut := Vector2(h * Action.SLOPE, -h)
	var start := Vector2(_mark.bounds.x - cut.x * 0.5, h)
	var end := start + Vector2(_mark.bounds.y, 0)
	var blush := Color(UI.PINK, 0.24)
	var clear := Color(UI.PINK, 0.035)
	draw_polygon(PackedVector2Array([start, start + cut, end + cut, end]),
			PackedColorArray([blush, clear, clear, blush]))
	var lip := cut * (4.0 / h)
	draw_colored_polygon(PackedVector2Array([start, start + lip, end + lip, end]), UI.PINK)
	for x in [$Open.position.x - 12, size.x - 191]:
		draw_line(Vector2(x, 21), Vector2(x, h - 21), Color("d5d2ff38"), 1.4)
	if $Rating.visible or $Offset.visible:
		var x: float = size.x + $Volume.offset_left - 9
		draw_line(Vector2(x, 21), Vector2(x, h - 21), Color("d5d2ff38"), 1.4)
	var avatar: Vector2 = $Avatar.get_rect().get_center()
	draw_arc(avatar, 22.5, 0, TAU, 56, Color("ff94b9"), 2.0, true)
