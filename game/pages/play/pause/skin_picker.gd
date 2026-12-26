extends Control
## One key mode, one explicit selection. Browsing does not change the live round.

signal requested
signal chosen(id: String)
signal closed

const UI := preload("res://pages/song_select/palette.gd")
const SkinList := preload("res://pages/skins/skin_list.gd")
var _busy := false
var _active := ""
@onready var _list: ItemList = $List

func _ready() -> void:
	$Back.pressed.connect(close)
	$Apply.pressed.connect(_apply)
	_list.item_activated.connect(func(_i: int) -> void: _apply())
	_list.item_selected.connect(_describe)
	get_viewport().size_changed.connect(queue_redraw)

func _draw() -> void:
	var viewport := get_viewport_rect().size
	var x := -global_position.x
	var y := -global_position.y
	var cut := -100.0
	draw_rect(Rect2(x, y, viewport.x, viewport.y), Color("07061c50"))
	var top := Vector2(cut + size.y * 0.085 - y * 0.17, y)
	var bottom := top + Vector2(-0.17 * viewport.y, viewport.y)
	draw_colored_polygon(PackedVector2Array([top, Vector2(viewport.x + x, y),
		Vector2(viewport.x + x, y + viewport.y), bottom]), Color("15142af9"))
	draw_line(top, bottom, UI.PINK, 5.0, true)

func open(motion: bool) -> void:
	$Apply.motion = motion
	$Back.motion = motion
	_list.clear()
	_set_busy(true)
	show()
	requested.emit()

func close() -> void:
	if _busy:
		return
	hide()
	_list.clear()
	closed.emit()

func listed(items: Array, selected: String, error: String) -> void:
	_set_busy(false)
	if error:
		_error(error)
		return
	_active = selected
	var index := 0
	_list.add_item("YOKKO Neko")
	_list.set_item_metadata(0, {"id": "", "format": tr("skins.default"), "author": ""})
	var counts := {}
	for item: Dictionary in items:
		var row := SkinList.add(_list, item, counts)
		if item.id == selected:
			index = row
	_list.set_item_custom_fg_color(index, UI.PINK)
	_list.set_item_text(index, _list.get_item_text(index) + "     ·     " + tr("play.skin_active"))
	_list.select(index)
	_list.ensure_current_is_visible()
	_list.grab_focus()
	_describe(index)

func _describe(index: int) -> void:
	var info: Dictionary = _list.get_item_metadata(index)
	$Info.modulate = UI.MUTED
	$Info.text = info.format + ("   /   " + info.author if info.author else "")
	if _list.item_count == 1:
		$Info.text = "play.skin_empty"
	$Apply.disabled = info.id == _active
	$Apply.modulate.a = 0.45 if $Apply.disabled else 1.0

func _apply() -> void:
	if _busy or $Apply.disabled or _list.get_selected_items().is_empty():
		return
	var item: Dictionary = _list.get_item_metadata(_list.get_selected_items()[0])
	_set_busy(true)
	chosen.emit(item.id)

func applied(error: String) -> void:
	_set_busy(false)
	if error:
		_describe(_list.get_selected_items()[0])
		_error(error)
		return
	close()

func _error(message: String) -> void:
	$Info.modulate = UI.PINK
	$Info.text = message
	$Back.grab_focus()

func _set_busy(value: bool) -> void:
	_busy = value
	$Back.disabled = value
	$Apply.disabled = true
	$Apply.modulate.a = 0.45
	_list.mouse_filter = MOUSE_FILTER_IGNORE if value else MOUSE_FILTER_STOP
	_list.focus_mode = FOCUS_NONE if value else FOCUS_ALL
	$Info.modulate = UI.MUTED
	$Info.text = "skins.loading"
