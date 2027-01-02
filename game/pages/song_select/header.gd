extends Control
## Keep shelf navigation next to the profile. Reserve the right side for chart and system controls.

signal shelf_requested(index: int)
signal sources_requested

const BarButton := preload("res://pages/song_select/bar_button.gd")
const TabMotion := preload("res://components/tab_motion.gd")
@onready var _tabs := [$All, $Favourites, $Recent]
@onready var _navigation := [$All, $Favourites, $Recent, $Dan, $Library]
@onready var _mark := TabMotion.new(self, Vector2($All.position.x, $All.size.x))
var _first := Vector2.ZERO
var _last := Vector2.ZERO
var _offset_text := "0"
var _grouped := false
var _navigation_end := 0.0
var _source_hint := ""

func _ready() -> void:
	for i in _tabs.size():
		_tabs[i].pressed.connect(_press_tab.bind(i))
	$All.active = true
	_mark.moved.connect(queue_redraw.unbind(1))
	$Profile.resized.connect(_place_navigation)
	$Analysis.visibility_changed.connect(_fit)
	$Analysis.minimum_size_changed.connect(_fit)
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

func _press_tab(index: int) -> void:
	if index == 0 and $All.active:
		sources_requested.emit()
	else:
		shelf_requested.emit(index)

func set_source_hint(hint: String) -> void:
	_source_hint = hint
	$All.tooltip_text = _source_hint if $All.active else "select.library"

func select_shelf(index: int, animate: bool) -> void:
	for i in _tabs.size():
		_tabs[i].active = i == index
	$All.tooltip_text = _source_hint if $All.active else "select.library"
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
	var label := _offset_text + " ms"
	if $Offset.caption != label:
		$Offset.set_caption(label)
		_fit()
	$Offset.accessibility_name = tr("offset.entry") % _offset_text

func rating_progress(done: int, total: int) -> void:
	$Analysis.present(done, total)

func clear_rating() -> void:
	if $Rating.size.x != 196:
		$Rating.offset_left = $Rating.offset_right - 196
		_fit()
	$Rating.set_caption("studio.star_system")
	$Rating.tooltip_text = "studio.star_system"

func show_rating(chart: Dictionary, tooltip: String) -> void:
	var label: String = "osu" if chart.star_system == "osu!mania" else chart.star_system
	if not $Rating.visible or $Rating.caption != label:
		$Rating.set_caption(label)
		$Rating.show()
		var width: float = $Rating.pixels + BarButton.GAP + $Rating.label_width() + 32
		$Rating.offset_left = $Rating.offset_right - width
		_fit()
	$Rating.tooltip_text = tr("studio.star_system") + "\n" + tooltip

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
	var offset_width := 54.0
	if size.x >= 1480:
		offset_width = maxf(104, $Offset.pixels + BarButton.GAP + $Offset.label_width() + 28)
	$Offset.offset_left = $Offset.offset_right - offset_width
	_navigation_end = size.x + ($Offset.offset_left if $Offset.visible else right.offset_left) - 16
	if $Analysis.visible:
		$Analysis.size.x = $Analysis.get_combined_minimum_size().x
		$Analysis.position.x = _navigation_end - $Analysis.size.x
		_navigation_end = $Analysis.position.x - 8
	var available := _navigation_end - 8
	if $PackBack.visible:
		available -= 140 if size.x >= 1700 else 62
	var total := _measure_navigation(18, 50 if size.x >= 1700 else 38)
	if available - total < 320:
		total = _measure_navigation(17, 20)
	if available - total < 236:
		total = _measure_navigation(0, 0)
	var previous: float = $Profile.size.x
	$Profile.fit_width(clampf(available - total, 80, 420))
	if previous == $Profile.size.x:
		_place_navigation()

func _place_navigation() -> void:
	# Follow the rendered nickname, including edits made while the page is open.
	var x: float = $Profile.offset_right + 8
	for tab: BarButton in _navigation:
		if not tab.visible:
			continue
		tab.position.x = x
		if tab.active:
			_mark.move_to(Vector2(x, tab.size.x), false)
		x += tab.size.x
	if $PackBack.visible:
		var pack := $PackBack
		pack.position.x = x + 8
		var title: Label = $PackBack/Name
		var width := title.get_theme_font("font").get_string_size(title.text,
			HORIZONTAL_ALIGNMENT_LEFT, -1, title.get_theme_font_size("font_size")).x
		pack.size.x = clampf(width + 62, 54, maxf(54, _navigation_end - pack.position.x))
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
	draw_rect(Rect2(start, Vector2(size.x + _last.x, h) - start), BarButton.BASE)
	if _mark.bounds.y > 0:
		draw_rect(Rect2(_mark.bounds.x + 18, h - 2, _mark.bounds.y - 36, 2), Color("ffffffcc"))
	for x in [$Profile.offset_right + 4, size.x + $Volume.offset_left - 4]:
		draw_line(Vector2(x, 24), Vector2(x, h - 24), BarButton.DIVIDER)
