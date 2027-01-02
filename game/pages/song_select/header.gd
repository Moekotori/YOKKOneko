extends Control
## Keep shelf navigation and file actions together. Reserve the right side for chart and system controls.

signal shelf_requested(index: int)

const UI := preload("res://pages/song_select/palette.gd")
const BarButton := preload("res://pages/song_select/bar_button.gd")
const TabMotion := preload("res://components/tab_motion.gd")
@onready var _tabs := [$All, $Favourites, $Recent]
@onready var _navigation := [$All, $Favourites, $Recent, $Dan]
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
	$Offset.accessibility_name = tr("offset.entry") % _offset_text
	var back := "select.back_groups" if _grouped else "select.back_collections"
	$PackBack.tooltip_text = tr(back) + "\n" + $PackBack/Name.text

func select_shelf(index: int, animate: bool) -> void:
	for i in _tabs.size():
		_tabs[i].active = i == index
	# Grouped lists are selected in the filter strip and have no matching shelf tab.
	if index >= _tabs.size():
		_mark.move_to(Vector2.ZERO, false)
		return
	var tab: Control = _tabs[index]
	_mark.move_to(Vector2(tab.position.x, tab.size.x), animate)

func settle() -> void:
	_mark.settle()

func set_actions(stars: bool, profile: bool, timing: bool) -> void:
	$Rating.visible = stars
	$Profile.disabled = not profile
	$Profile.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND if profile else Control.CURSOR_ARROW
	$Offset.visible = timing
	_fit()

func set_timing_offset(ms: int) -> void:
	$Offset.active_color = BarButton.ACCENT
	$Offset.active = ms != 0
	_offset_text = "%+d" % ms if ms else "0"
	$Offset.set_caption(_offset_text + " ms")
	$Offset.accessibility_name = tr("offset.entry") % _offset_text

func clear_rating() -> void:
	if $Rating.size.x != 196:
		$Rating.offset_left = $Rating.offset_right - 196
		_fit()
	$Rating.active = false
	$Rating.set_caption("studio.star_system")
	$Rating.tooltip_text = "studio.star_system"

func show_rating(chart: Dictionary, tooltip: String) -> void:
	var mania: bool = chart.star_system == "osu!mania"
	var width := 132.0 if mania else 196.0
	if not $Rating.visible or $Rating.size.x != width:
		$Rating.show()
		$Rating.offset_left = $Rating.offset_right - width
		_fit()
	$Rating.active_color = UI.Difficulty.accent(UI.color_level(chart))
	$Rating.active = true
	$Rating.set_caption("%s %s" % ["osu" if mania else chart.star_system, UI.rating_text(chart)])
	$Rating.tooltip_text = tr("studio.star_system") + "\n" + tooltip

func set_downloads(enabled: bool) -> void:
	if $Downloads.visible != enabled:
		$Downloads.visible = enabled
		_fit()

func set_dan(enabled: bool) -> void:
	$Dan.visible = enabled
	_fit()

func set_pack(name_text: String, dynamic: bool) -> void:
	if _grouped == dynamic and $PackBack/Name.text == name_text:
		return
	_grouped = dynamic
	$PackBack.visible = not name_text.is_empty()
	$PackBack/Name.text = name_text
	_update_labels()
	_fit()

func _fit() -> void:
	var right: Control = $Rating if $Rating.visible else $Volume
	$Offset.offset_right = right.offset_left - 4
	$Offset.offset_left = $Offset.offset_right - (54 if size.x < 1480 else 116)
	var edge: float = size.x + ($Offset.offset_left if $Offset.visible else right.offset_left)
	var available: float = edge - 48.0 - $Open.size.x
	if $Downloads.visible:
		available -= $Downloads.size.x
	if $PackBack.visible:
		available -= 140 if size.x >= 1700 else 60
	var total := _measure_navigation(18, 38)
	if available - total < 320:
		total = _measure_navigation(17, 20)
	if available - total < 236:
		total = _measure_navigation(0, 0)
	var plate := clampf(available - total, 150, minf(roundf(size.x * 0.285), 560))
	$Brand.position.x = plate - $Brand.size.x
	$Profile.size.x = $Brand.position.x
	var x := plate + 16 + roundf(maxf(0, available - total - plate) * 0.5)
	for tab: BarButton in _navigation:
		if not tab.visible:
			continue
		tab.position.x = x
		if tab.active:
			_mark.move_to(Vector2(x, tab.size.x), false)
		x += tab.size.x
	$Open.position.x = x + 16
	$Downloads.position.x = $Open.offset_right
	if $PackBack.visible:
		var pack := $PackBack
		pack.position.x = ($Downloads.offset_right if $Downloads.visible else $Open.offset_right) + 8
		var title: Label = $PackBack/Name
		var width := title.get_theme_font("font").get_string_size(title.text,
			HORIZONTAL_ALIGNMENT_LEFT, -1, title.get_theme_font_size("font_size")).x
		pack.size.x = clampf(width + 62, 54, maxf(54, edge - pack.position.x - 8))
		title.visible = pack.size.x >= 105
	queue_redraw()

func _measure_navigation(px: int, padding: int) -> float:
	var total := 0.0
	for tab: BarButton in _navigation:
		if not tab.visible:
			continue
		tab.font_size = px if px else 18
		tab.size.x = tab.label_width() + tab.pixels + BarButton.GAP + padding if px else 56
		total += tab.size.x
	return total

func extend_background(first: Vector2, last: Vector2) -> void:
	_first = first
	_last = last
	queue_redraw()

func _draw() -> void:
	var h := size.y
	var start := -_first
	var plate: float = $Brand.offset_right
	draw_rect(Rect2(start, Vector2(size.x + _last.x, h) - start), BarButton.BASE)
	draw_rect(Rect2(start, Vector2(plate, h) - start), BarButton.PAPER)
	draw_circle(Vector2(plate - 76, 13), 13, Color("88e5ef"), true, -1, true)
	draw_circle(Vector2(plate - 14, 57), 14, Color("ffecad"), true, -1, true)
	if _mark.bounds.y > 0:
		draw_rect(Rect2(_mark.bounds.x + 18, h - 2, _mark.bounds.y - 36, 2), Color("ffffffcc"))
	for x in [$Open.position.x - 8, size.x + $Volume.offset_left - 4]:
		draw_line(Vector2(x, 24), Vector2(x, h - 24), BarButton.DIVIDER)
