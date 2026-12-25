extends Control

signal applied(data: Dictionary)
const Profile := preload("res://app/shortcuts.gd")
var shortcuts := Profile.new()

const FILE := "user://mania-mods.cfg"
const GROUPS := {
	"tempo": ["HT", "DC", "DT", "NC", "WU", "WD", "AS", "MU"],
	"difficulty": ["EZ", "HR", "DA", "CL", "NF", "IG", "LG", "BG"],
	"chart": ["RD", "MR", "HO", "IN", "NR", "CS", "AD", "CN"],
	"challenge": ["FI", "HD", "CO", "FL", "SD", "PF", "AC", "NP"]
}
const UI := preload("res://pages/song_select/palette.gd")
const TILE := preload("res://pages/play/mods/tile.tscn")
const ActiveTag := preload("res://pages/play/mods/active_tag.gd")
const Action := preload("res://pages/song_select/action.gd")
const ART := {
	"tempo": preload("res://pages/play/mods/art/tempo.svg"),
	"difficulty": preload("res://pages/play/mods/art/difficulty.svg"),
	"chart": preload("res://pages/play/mods/art/chart.svg"),
	"challenge": preload("res://pages/play/mods/art/challenge.svg")
}
@export var preview := false
var _items := {}
var _buttons := {}
var _selected := ""
var _group := 0
var _rate_key := ""
var _editing := ""
var _catalog := {}
var _page_tween: Tween
var _underline := UI.panel(UI.PINK, 3, Color.TRANSPARENT, 0, Color("ff6b9f5e"), 9)
var _motion := true
var _reveal: Tween
@onready var detail := $Body/Detail
@onready var model := $Model

func _ready() -> void:
	var prefs := ConfigFile.new()
	if not preview and prefs.load(FILE) == OK:
		var value: Variant = prefs.get_value("mania", "mods", "")
		if value is String and not model.Restore(value):
			push_warning("Invalid Mod configuration")
	var home := ConfigFile.new()
	if home.load("user://home.cfg") == OK:
		_motion = home.get_value("ui", "motion", true) != false
	# Keep the curved clipping edge opaque. A translucent panel shadow would also mask the buttons.
	var frame := $Body.get_theme_stylebox("panel").duplicate() as StyleBoxFlat
	frame.shadow_size = 0
	$Body.add_theme_stylebox_override("panel", frame)
	$Body/Tabs.draw.connect(_draw_tab)
	$Body/Tint.draw.connect(_draw_close_backing)
	$Body/Rate.changed.connect(_change_rate)
	$Body/Rate.pitch_changed.connect(_pitch)
	for item in model.Catalog():
		_items[item.code] = item
		_catalog[item.key] = item
	for control in [$Body/Close, $Body/Done, $Body/Reset]:
		control.motion = _motion
	for index in GROUPS.size():
		_add_group(index)
	$Body/Reset.pressed.connect(_reset)
	$Body/Close.pressed.connect(_close)
	$Body/Done.pressed.connect(_close)
	detail.get_node("Options").changed.connect(_configure)
	detail.get_node("Options").rerolled.connect(_reroll)
	_refresh()
	_switch_tab(0, false)

func summary() -> Dictionary:
	return model.Summary()

func open(song := "", cover: Texture2D = null) -> void:
	$Body/Song.text = song
	$Body/Cover.texture = cover
	$Body/Backdrop.texture = cover
	var label: Label = $Body/Song
	var width := label.get_theme_font("font").get_string_size(song, HORIZONTAL_ALIGNMENT_LEFT, -1, label.get_theme_font_size("font_size")).x
	label.tooltip_text = song if width > label.size.x else ""
	show()
	_refresh()
	if _motion:
		if _reveal:
			_reveal.kill()
		$Body.scale = Vector2.ONE * 0.965
		modulate.a = 0.0
		_reveal = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_reveal.tween_property($Body, "scale", Vector2.ONE, 0.18)
		_reveal.tween_property(self, "modulate:a", 1.0, 0.13)

func _close() -> void:
	if not visible:
		return
	var focus := get_viewport().gui_get_focus_owner()
	if focus and is_ancestor_of(focus):
		focus.release_focus()
	hide()
	$Body/Cover.texture = null
	$Body/Backdrop.texture = null
	_apply_selection()

func set_playback_rate(rate: float) -> void:
	model.SetPlaybackRate(rate)
	_apply_selection()

func _apply_selection() -> void:
	if not preview:
		var prefs := ConfigFile.new()
		prefs.set_value("mania", "mods", model.SerializePreferences())
		if prefs.save(FILE) != OK:
			push_warning("Could not save Mods")
	applied.emit(summary())

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		_close()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not (event is InputEventKey and event.pressed and not event.echo):
		return
	var editing := get_viewport().gui_get_focus_owner() is LineEdit
	var shortcut := shortcuts.action(event, ["mods"]) == "mods"
	var code := Profile.physical(event)
	var function_key := code >= KEY_F1 and code <= KEY_F35
	if code == KEY_ESCAPE or (shortcut and (not editing or function_key)):
		get_viewport().set_input_as_handled()
		_close()
		return
	if event.keycode in [KEY_PAGEUP, KEY_PAGEDOWN]:
		get_viewport().set_input_as_handled()
		var step := 1 if event.keycode == KEY_PAGEDOWN else -1
		_switch_tab(posmod(_group + step, GROUPS.size()))
	elif event.keycode in [KEY_LEFT, KEY_RIGHT, KEY_UP, KEY_DOWN]:
		var focus := get_viewport().gui_get_focus_owner()
		if not focus or not is_ancestor_of(focus):
			get_viewport().set_input_as_handled()
			$Body/Grid.get_child(_group * 8).grab_focus()

func _add_group(index: int) -> void:
	var group: String = GROUPS.keys()[index]
	var tab := Action.new()
	tab.caption = "mods." + group
	tab.kind = "segment"
	tab.font_size = 22
	tab.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	tab.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	tab.motion = _motion
	tab.pressed.connect(_switch_tab.bind(index))
	$Body/Tabs.add_child(tab)
	for i in GROUPS[group].size():
		var code: String = GROUPS[group][i]
		var item: Dictionary = _items[code]
		item.group = index
		var tile := TILE.instantiate()
		$Body/Grid.add_child(tile)
		tile.configure(code, ART[group], i, _motion)
		tile.pressed.connect(_toggle.bind(item.key))
		tile.mouse_entered.connect(_hint.bind(code))
		tile.mouse_exited.connect(_hint.bind(""))
		tile.focus_entered.connect(_hint.bind(code))
		tile.focus_exited.connect(_hint.bind(""))
		_buttons[item.key] = tile

func _draw_close_backing() -> void:
	$Body/Tint.draw_circle($Body/Close.get_rect().get_center() - $Body/Tint.position, 25, Color("0b102677"), true, -1, true)

func _draw_tab() -> void:
	var tabs := $Body/Tabs
	var width: float = tabs.size.x / GROUPS.size()
	var x := width * _group
	tabs.draw_colored_polygon(PackedVector2Array([Vector2(x+23, 0), Vector2(x+width+12, 0),
		Vector2(x+width-13, 110), Vector2(x-2, 110)]), Color("ff8caf12"))
	tabs.draw_style_box(_underline, Rect2(x + 22, 105, width - 44, 5))

func _switch_tab(index: int, animate := true) -> void:
	var previous := _group
	var focus := get_viewport().gui_get_focus_owner()
	var slot := focus.get_index() % 8 if focus and $Body/Grid.is_ancestor_of(focus) else -1
	_group = index
	for tab in $Body/Tabs.get_children():
		tab.active = tab.get_index() == index
	$Body/Tabs.queue_redraw()
	for item in _items.values():
		_buttons[item.key].visible = item.group == index
	_hint("")
	if slot >= 0:
		$Body/Grid.get_child(index * 8 + slot).grab_focus()
	elif focus and $Body/Tabs.is_ancestor_of(focus):
		if focus.has_focus(true):
			$Body/Tabs.get_child(index).grab_focus()
		else:
			focus.release_focus()
	if _page_tween:
		_page_tween.kill()
	$Body/Grid.modulate.a = 1.0
	$Body/Grid.position.x = 44.0
	if _motion and animate and previous != index:
		_page_tween = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_page_tween.tween_property($Body/Grid, "modulate:a", 1.0, 0.16).from(0.0)
		_page_tween.tween_property($Body/Grid, "position:x", 44.0, 0.22).from(60.0 if index > previous else 28.0)

func _hint(code: String) -> void:
	if code.is_empty() and not _selected.is_empty():
		code = _catalog[_selected].code
	var caption: Label = $Body/Hint/Description
	$Body/Hint/Code.text = code
	caption.position.x = 0 if code.is_empty() else 68
	caption.size.x = 954 - caption.position.x
	caption.text = "mods.hint" if code.is_empty() else "mods.desc." + code

func _toggle(key: String) -> void:
	model.ToggleMod(key)
	_selected = key
	_refresh()

func _inspect(item: Dictionary) -> void:
	_selected = item.key
	if _group != item.group:
		_switch_tab(item.group)
	_refresh()

func _reset() -> void:
	model.ResetMods()
	_selected = ""
	_refresh()

func _change_rate(value: float) -> void:
	model.SetPlaybackRate(value)
	var data := summary()
	if _rate_key != data.rate_key:
		_refresh(true)
	else:
		_stats(data)
		$Body/Rate.sync(data.rate)

func _pitch(value: float) -> void:
	if _rate_key:
		model.Configure(_rate_key, "pitch", value)
		_stats(summary())

func _configure(name: String, value: float) -> void:
	model.Configure(_editing, name, value)
	_stats(summary())
	detail.get_node("Options").sync(model.Options(_editing))

func _reroll() -> void:
	model.Reroll()
	detail.get_node("Options").sync(model.Options(_editing))

func _stats(data: Dictionary) -> void:
	$Body/Stats/Rate.text = "%.2f×" % data.rate
	var value: float = snappedf(data.multiplier, 0.00001)
	$Body/Stats/Score.text = "×%.2f" % value if is_equal_approx(value, snappedf(value, 0.01)) else "×" + str(value)

func _refresh(follow_rate := false) -> void:
	var data := summary()
	_stats(data)
	var tags := $Body/Footer/Tags
	for tag in tags.get_children():
		tags.remove_child(tag)
		tag.queue_free()
	var empty: bool = data.keys.is_empty()
	$Body/Reset.disabled = empty
	$Body/Footer/Active.text = "mods.none" if empty else "mods.active"
	_rate_key = data.rate_key
	if follow_rate:
		# Keep the slider under the pointer when a drag crosses 1x and removes HT / DT.
		_selected = _rate_key
	elif _selected not in data.keys:
		_selected = "" if empty else data.keys.back()
	var current := {}
	for item in _items.values():
		var active: bool = item.key in data.keys
		_buttons[item.key].set_active(active)
		if active:
			_add_tag(item)
			if item.key == _selected:
				current = item
	tags.position.y = 25 if tags.get_child_count() <= 10 else 3
	_hint("")
	_show_detail(current, data)

func _add_tag(item: Dictionary) -> void:
	var tag := ActiveTag.new()
	tag.code = item.code
	tag.stamp = _buttons[item.key].get_node("Art").texture
	tag.current = item.key == _selected
	tag.pressed.connect(_inspect.bind(item))
	$Body/Footer/Tags.add_child(tag)

func _show_detail(item: Dictionary, data: Dictionary) -> void:
	var options: Array = [] if item.is_empty() else model.Options(item.key)
	# Mods without settings leave the speed editor accessible, including ramps.
	_editing = _selected
	if options.is_empty() and data.dynamic:
		_editing = _rate_key
		item = _catalog[_editing]
		options = model.Options(_editing)
	var adjust_rate: bool = not data.dynamic and (options.is_empty() or _selected == _rate_key)
	detail.visible = not adjust_rate
	$Body/Rate.visible = adjust_rate
	var show_rate := not adjust_rate and _editing != _rate_key
	$Body/Stats/Rate.visible = show_rate
	$Body/Stats/RateCaption.visible = show_rate
	$Body/Stats/RateCaption.text = "mods.start" if data.dynamic else "mods.rate"
	detail.get_node("Options").display([] if adjust_rate else options, _editing == "random",
		Vector2(data.rate_min, data.rate_max))
	if adjust_rate:
		$Body/Rate.display(data, model.Options(_rate_key) if _rate_key else [])
	else:
		detail.get_node("Code").text = item.code
		detail.get_node("Name").text = "mods." + item.code
