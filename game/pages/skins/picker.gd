extends ColorRect

signal layout_requested(editor: Control, keys: int, skin: String)

var hud_overlay := preload("res://pages/play/hud/overlay.gd").new()
const Browser := preload("res://pages/skins/browser.gd")
const PageTurn := preload("res://components/transitions/page_turn.gd")
@onready var _entrance := preload("res://components/panel_entrance.gd").new(self, $Panel)

@onready var preview := %Preview
@onready var browser: Browser = %Browser
@onready var list: ItemList = browser.list
@onready var status: Label = %Status
@onready var display := $Panel/Display
@onready var direction := $Panel/Direction
@onready var skin_speed := $Panel/SkinSpeed
var scroll: Node
var _busy := false
var _reference_keys := 0
var _preview_keys := 0
var _motion := false
@onready var _preview_in := preload("res://components/motion/reveal.gd").new(%Preview)

func _ready() -> void:
	# The parent changes visibility before the preview inherits the new state.
	preview.visibility_changed.connect(_update_preview)
	_update_preview()
	%Pause.toggled.connect(_pause)
	%EditHud.pressed.connect(_edit_layout)
	%Compare.toggled.connect(_compare)
	%Reference.get_node("Replace").pressed.connect(_pin)
	%Reference.get_node("Backdrop/Frame/Preview").set_process(false)
	for view in ["skins.lanes", "skins.full"]:
		%View.add_item(view)
	%View.item_selected.connect(_view)
	_view(0)
	display.adjusted.connect(_show_display)
	display.overview_requested.connect(_view.bind(1))
	direction.changed.connect(_show_direction)
	skin_speed.changed.connect(_show_speed)

func _start_direction() -> void:
	direction.select(scroll.direction if is_instance_valid(scroll) else 0)
	_show_direction()

func _show_direction() -> void:
	preview.SetScrollDirection(direction.selected)

func _show_speed() -> void:
	preview.SetDemoSpeed(skin_speed.speed())

func _commit_speed() -> void:
	if is_instance_valid(scroll):
		skin_speed.commit(scroll)

func _commit_direction() -> void:
	if is_instance_valid(scroll):
		scroll.set_direction(direction.selected)

func reveal(motion: bool) -> void:
	_motion = motion
	_entrance.play(motion)

func _set_locked(value: bool) -> void:
	_busy = value
	%EditHud.visible = layout_requested.has_connections()
	%EditHud.disabled = value or browser.active.is_empty()
	%Close.disabled = value
	%Compare.disabled = value or browser.active.is_empty()
	%Reference.get_node("Replace").disabled = value
	browser.search.editable = not value
	display.set_busy(value)
	direction.set_busy(value)
	skin_speed.set_busy(value)
	list.mouse_filter = Control.MOUSE_FILTER_IGNORE if value else Control.MOUSE_FILTER_STOP
	list.focus_mode = Control.FOCUS_NONE if value else Control.FOCUS_ALL

func _edit_layout() -> void:
	if _busy or hud_overlay.active() or browser.active.is_empty() or not layout_requested.has_connections():
		return
	var editor := hud_overlay.present(self, $Panel, %EditHud, _motion)
	layout_requested.emit(editor, preview.PreviewKeys(), browser.active.info.id)

func _populate(items: Array, keys: int, id: String, reset_search: bool, deck := false) -> void:
	if _reference_keys and _reference_keys != keys:
		%Compare.button_pressed = false
	var changing: bool = not browser.active.is_empty() and (_preview_keys != keys or browser.active.info.id != id)
	_preview_keys = keys
	skin_speed.visible = is_instance_valid(scroll)
	if skin_speed.visible:
		skin_speed.configure(scroll, keys, deck, id)
		_show_speed()
	_show_direction()
	browser.populate(items, keys, id, reset_search)
	if changing and _motion:
		_preview_in.play(0.38, 0.17)
	_show_credit()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and not browser.active.is_empty():
		browser.refresh_language()
		_show_credit()

func _show_credit() -> void:
	var active: Dictionary = browser.active.info
	%Active.text = active.name
	%Active.tooltip_text = browser.active.title
	%Credit.text = browser.active.source + ("   /   " + active.author if active.author else "")
	%Credit.tooltip_text = %Credit.text

func _release() -> void:
	%Compare.button_pressed = false
	%Compare.disabled = true
	preview.ClearSkin()
	browser.reset()
	%Active.text = ""
	%Credit.text = ""
	%Pause.button_pressed = false

func _input(event: InputEvent) -> void:
	if hud_overlay.active() or not is_visible_in_tree() or browser.search.has_ime_text():
		return
	var back: bool = event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_XBUTTON1
	if event.is_action_pressed("ui_cancel") or back:
		get_viewport().set_input_as_handled()
		if _busy:
			return
		if not browser.search.text.is_empty():
			browser.search.clear()
			list.grab_focus()
		else:
			%Close.pressed.emit()
	elif event is InputEventKey and event.pressed and event.keycode == KEY_F and event.is_command_or_control_pressed():
		if not _busy:
			get_viewport().set_input_as_handled()
			browser.search.grab_focus()
			browser.search.select_all()

func _gui_input(event: InputEvent) -> void:
	if not hud_overlay.active() and _outside(event, $Panel):
		%Close.pressed.emit()

func _outside(event: InputEvent, panel: Control) -> bool:
	if _busy or not (event is InputEventScreenTouch or (event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT)):
		return false
	if not event.pressed or panel.get_rect().has_point(event.position):
		return false
	accept_event()
	return true

func _pause(paused: bool) -> void:
	preview.PauseDemo(paused)
	%Pause.icon = preload("res://assets/icons/play.svg") if paused else preload("res://assets/icons/pause.svg")
	%Pause.tooltip_text = "skins.resume" if paused else "skins.pause"
	%Pause.accessibility_name = %Pause.tooltip_text

func _update_preview() -> void:
	preview.set_process(preview.is_visible_in_tree())

func _view(index: int) -> void:
	%View.select(index)
	if _motion:
		_preview_in.play(0.38, 0.17)
	preview.FocusStage(index == 0)
	%Frame.ratio = %Frame.size.aspect() if index == 0 else 16.0 / 9.0
	%Reference.get_node("Backdrop/Frame").ratio = %Frame.ratio
	_update_preview()

func _pin() -> bool:
	if not preview.PinReference(%Reference.get_node("Backdrop/Frame/Preview")):
		return false
	_reference_keys = _preview_keys
	var title: Label = %Reference.get_node("Name")
	title.text = %Active.text
	title.tooltip_text = %Active.tooltip_text
	return true

func _compare(enabled: bool) -> void:
	if enabled and not _pin():
		%Compare.set_pressed_no_signal(false)
		return
	if not enabled:
		preview.DropReference()
		_reference_keys = 0
	if is_visible_in_tree():
		PageTurn.dissolve(self, _motion)
	%Reference.visible = enabled
	var extra: float = %Reference.size.x * 0.5 * (1 if enabled else -1)
	$Panel.offset_left -= extra
	$Panel.offset_right += extra

func _show_display() -> void:
	var d: Dictionary = display.values()
	preview.SetLayout(d.top, d.bottom, d.center, d.plain, d.variant, d.tilt)
	preview.SetCut(d.cut)
