extends "res://pages/skins/picker.gd"
## Song selection and pause both use the chart's layout and keep edits local until Apply.

signal requested
signal preview_requested(id: String)
signal chosen(cut: float, top: int, bottom: int, center: bool, plain: bool, variant: int, mute: bool, tilt: int)
signal closed

var chart: Dictionary = {}
var _items: Array = []
var _keys := 0
var _active := ""
var _initial: Dictionary = {}

func _ready() -> void:
	super()
	%Close.pressed.connect(close)
	%Back.pressed.connect(close)
	%Apply.pressed.connect(_apply)
	browser.empty_hint = "play.skin_empty"
	browser.chosen.connect(_choose)
	list.item_activated.connect(_activate)
	display.adjusted.connect(_refresh_actions)
	direction.changed.connect(_refresh_actions)
	skin_speed.changed.connect(_refresh_actions)

func bind(model: Node, library: Node) -> void:
	model.BindPreview(library, preview)
	requested.connect(model.ListSkins)
	preview_requested.connect(model.PreviewSkin)
	chosen.connect(model.ApplySkin)
	closed.connect(model.ReleasePreview)
	model.Listed.connect(listed)
	model.Previewed.connect(previewed)
	model.Applied.connect(applied)

func open(motion := true, selected_chart := {}) -> void:
	chart = selected_chart
	_start_direction()
	%Mode.text = ""
	%Current.hide()
	_wait()
	show()
	reveal(motion)
	requested.emit()

func close() -> void:
	if _busy or hud_overlay.active():
		return
	chart = {}
	hide()
	_release()
	_items = []
	_initial = {}
	closed.emit()

func listed(items: Array, keys: int, mode: String) -> void:
	_items = items
	_keys = keys
	%Mode.text = mode

func _choose(id: String) -> void:
	if _busy:
		return
	_wait()
	preview_requested.emit(id)

func previewed(id: String, cut: float, settings: Dictionary, variants: PackedStringArray, error: String) -> void:
	if error:
		_finish(error)
		return
	var first := _initial.is_empty()
	var values := settings.merged({"cut": cut})
	if not first:
		# The sliders survive browsing, but every package has its own cover textures.
		var edited: Dictionary = display.values()
		for key in ["top", "bottom", "cut", "center", "plain", "mute", "tilt"]:
			values[key] = edited[key]
	display.configure(values, variants)
	_populate(_items, _keys, id, first, settings.get("deck", false))
	if first:
		_active = id
		_initial = display.values()
	_show_display()
	_finish("")

func _refresh_actions() -> void:
	var current: bool = not browser.active.is_empty() and browser.active.info.id == _active
	%Current.visible = current
	var unchanged: bool = current and display.values() == _initial
	var same_direction: bool = direction.selected == (scroll.direction if is_instance_valid(scroll) else 0)
	%Apply.disabled = _busy or _initial.is_empty() or (unchanged and same_direction and not skin_speed.modified())

func _activate(index: int) -> void:
	if not _busy and list.get_item_metadata(index).id == browser.active.info.id:
		_apply()

func _apply() -> void:
	if _busy or %Apply.disabled:
		return
	var d: Dictionary = display.values()
	if browser.active.info.id == _active and d == _initial:
		applied("")
		return
	_wait()
	chosen.emit(d.cut, d.top, d.bottom, d.center, d.plain, d.variant, d.mute, d.tilt)

func applied(error: String) -> void:
	if error:
		_finish(error)
	else:
		_commit_speed()
		_commit_direction()
		_busy = false
		close()

func _wait() -> void:
	_set_locked(true)
	%Back.disabled = true
	%Apply.disabled = true
	status.visible = _initial.is_empty()
	status.display("skins.loading")

func _finish(error: String) -> void:
	_set_locked(false)
	%Back.disabled = false
	status.mirror_tooltip = true
	status.display(error)
	status.visible = not error.is_empty()
	if _initial.is_empty():
		display.set_busy(true)
		%Back.grab_focus()
	else:
		browser.restore_selection()
		list.grab_focus()
	_refresh_actions()
