extends Control
## Select a chart family and a series. The browser supplies the available series.

signal back_requested
signal skins_requested
signal downloads_requested(open: bool)
signal width_changed(keys: int)
signal filter_changed

const Bar := preload("res://pages/song_select/bar_button.gd")
const Motion := preload("res://components/motion/preference.gd")
const TabMotion := preload("res://components/tab_motion.gd")
const WIDTHS := [0, 4, 7, -1]
@onready var _tabs := [$Keys/All, $Keys/Four, $Keys/Seven, $Keys/Bms]
@onready var _mark := TabMotion.new($Keys, Vector2.ZERO)
@onready var _menu: OptionButton = $Series
var keys := 0
var _series := PackedStringArray()

func _ready() -> void:
	$Brand.active = true
	$Brand.pressed.connect(back_requested.emit)
	$Skins.pressed.connect(skins_requested.emit)
	$Downloads.toggled.connect(downloads_requested.emit)
	$Keys.draw.connect(_draw_selection)
	_mark.moved.connect($Keys.queue_redraw.unbind(1))
	for i in _tabs.size():
		_tabs[i].pressed.connect(_choose.bind(i))
	_menu.item_selected.connect(filter_changed.emit.unbind(1))
	reset(true)

func reset(show_skins: bool) -> void:
	$Skins.visible = show_skins
	$Downloads.hide()
	_select(0, false)
	_series.clear()
	_menu.clear()
	_menu.add_item("dan.series")
	set_locked(true)

func set_downloads(count: int, opened: bool) -> void:
	$Downloads.visible = count > 0 or opened
	$Downloads.set_count(count)
	$Downloads.set_pressed_no_signal(opened)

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
	for item in _tabs:
		item.active = item == tab
	_mark.move_to(Vector2(tab.position.x, tab.size.x), animate)

func _draw_selection() -> void:
	$Keys.draw_rect(Rect2(_mark.bounds.x + 18, $Keys.size.y - 2, _mark.bounds.y - 36, 2), Color("ffffffcc"))
	$Keys.draw_line(Vector2(-8, 24), Vector2(-8, 47), Bar.DIVIDER)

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
