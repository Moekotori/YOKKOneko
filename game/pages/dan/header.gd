extends Control
## Select a chart family and a series. The browser supplies the available series.

signal back_requested
signal skins_requested
signal downloads_requested(open: bool)
signal width_changed(keys: int)
signal filter_changed

const UI := preload("res://pages/song_select/palette.gd")
const Action := preload("res://pages/song_select/action.gd")
const Motion := preload("res://components/motion/preference.gd")
const TabMotion := preload("res://components/tab_motion.gd")
const WIDTHS := [0, 4, 7, -1]
@onready var _tabs := [$Keys/All, $Keys/Four, $Keys/Seven, $Keys/Bms]
@onready var _mark := TabMotion.new($Keys, Vector2.ZERO)
@onready var _menu: OptionButton = $Series
var keys := 0
var _series := PackedStringArray()

func _ready() -> void:
	$Brand.pressed.connect(back_requested.emit)
	$Skins.pressed.connect(skins_requested.emit)
	$Title/Toggle.toggled.connect(downloads_requested.emit)
	$Keys.draw.connect(_draw_selection)
	_mark.moved.connect($Keys.queue_redraw.unbind(1))
	for i in _tabs.size():
		_tabs[i].pressed.connect(_choose.bind(i))
	_menu.item_selected.connect(filter_changed.emit.unbind(1))
	reset(true)
	_fit_title()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_fit_title()

func _fit_title() -> void:
	var title: Label = $Title/Heading
	var font := title.get_theme_font("font")
	var label := tr(title.text)
	var px := 30
	while px > 20 and font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x > 202:
		px -= 1
	title.add_theme_font_size_override("font_size", px)

func reset(show_skins: bool) -> void:
	$Skins.visible = show_skins
	$Title/Toggle.hide()
	_select(0, false)
	_series.clear()
	_menu.clear()
	_menu.add_item("dan.series")
	set_locked(true)

func set_downloads(count: int, opened: bool) -> void:
	$Title/Toggle.visible = count > 0
	$Title/Toggle.set_count(count)
	$Title/Toggle.set_pressed_no_signal(opened)

func set_locked(locked: bool) -> void:
	_menu.disabled = locked
	for tab in _tabs:
		tab.disabled = locked

func drop_down_open() -> bool:
	return _menu.get_popup().visible

func close_menu() -> void:
	_menu.get_popup().hide()

func reset_for_import(bms: bool) -> void:
	_select(WIDTHS.find(-1) if bms else 0, false)
	_menu.select(0)

func _choose(index: int) -> void:
	_select(index, Motion.of(self).enabled)
	width_changed.emit(keys)
	filter_changed.emit()

func _select(index: int, animate: bool) -> void:
	keys = WIDTHS[index]
	var tab: BaseButton = _tabs[index]
	tab.button_pressed = true
	_mark.move_to(Vector2(tab.position.x, tab.size.x), animate)

func _draw_selection() -> void:
	var h: float = $Keys.size.y
	var shift := h * Action.SLOPE * 0.5
	var start := Vector2(_mark.bounds.x - shift, h)
	var end := start + Vector2(_mark.bounds.y, 0)
	var cut := Vector2(shift * 2, -h)
	var bright := Color(UI.PINK, 0.28)
	var fade := Color(UI.PINK, 0.02)
	$Keys.draw_polygon(PackedVector2Array([start, start + cut, end + cut, end]),
		PackedColorArray([bright, fade, fade, bright]))
	var lip := cut * (4.0 / h)
	$Keys.draw_colored_polygon(PackedVector2Array([start, start + lip, end + lip, end]), UI.PINK)

func enable(series: PackedStringArray) -> void:
	var current := selected_series()
	_menu.clear()
	_menu.add_item("dan.series")
	_series = series
	for name_text in series:
		var label := name_text.trim_prefix("BMS · ") if keys == -1 else name_text
		if label.length() > 55:
			_menu.add_item(label.left(54) + "…")
			_menu.set_item_tooltip(_menu.item_count - 1, name_text)
		else:
			_menu.add_item(label)
	_menu.select(_series.find(current) + 1)
	set_locked(false)

func selected_series() -> String:
	return _series[_menu.selected - 1] if _menu.selected > 0 else ""
