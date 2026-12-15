extends Control

signal applied(data: Dictionary)

const FILE := "user://mania-mods.cfg"
const GROUPS := {
	"tempo": ["HT", "DC", "DT", "NC", "WU", "WD", "AS", "MU"],
	"difficulty": ["EZ", "HR", "DA", "CL", "NF", "IG", "LG", "BG"],
	"chart": ["RD", "MR", "HO", "IN", "NR", "CS", "AD", "CN"],
	"challenge": ["FI", "HD", "CO", "FL", "SD", "PF", "AC", "NP"]
}
const Glyphs := preload("res://pages/play/mods/glyphs.gd")
const TILE := preload("res://pages/play/mods/tile.tscn")
const ACCENTS := [Color("71dafe"), Color("c5a1ff"), Color("68ecd3"), Color("ff94be"),
	Color("ffc477"), Color("8faaff"), Color("f3a4ef"), Color("9db5d6")]
const MINT := Color("68eed7")
var _items := {}
var _buttons := {}
var _selected := ""
var _group := 0
var _motion := true
var _slide: Tween
var _reveal: Tween
var _circle := Glyphs.panel(Color.TRANSPARENT, 16, Color("566580"))
var _checked := Glyphs.panel(MINT, 16)
@onready var detail := $Body/Detail
@onready var model := $Model

func _ready() -> void:
	var prefs := ConfigFile.new()
	if prefs.load(FILE) == OK:
		var value: Variant = prefs.get_value("mania", "mods", "")
		if value is String and not model.Restore(value):
			push_warning("Invalid Mod configuration")
	var home := ConfigFile.new()
	if home.load("user://home.cfg") == OK:
		_motion = home.get_value("ui", "motion", true) != false
	for item in model.Catalog():
		_items[item.code] = item
	$Body/Mark.texture = Glyphs.icon(32)
	$Body/Close.icon = Glyphs.icon(36)
	for index in GROUPS.size():
		_add_group(index)
	$Body/Reset.pressed.connect(_reset)
	$Body/Close.pressed.connect(_close)
	$Body/Done.pressed.connect(_close)
	detail.get_node("Options").changed.connect(_configure)
	detail.get_node("Options").rerolled.connect(_reroll)
	_refresh()
	_switch_tab(_group, false)

func summary() -> Dictionary:
	return model.Summary()

func open(song := "") -> void:
	$Body/Song.text = song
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
	var prefs := ConfigFile.new()
	prefs.set_value("mania", "mods", model.SerializePreferences())
	if prefs.save(FILE) != OK:
		push_warning("Could not save Mods")
	hide()
	applied.emit(summary())

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		_close()

func _input(event: InputEvent) -> void:
	if not is_visible_in_tree() or not (event is InputEventKey and event.pressed and not event.echo):
		return
	match event.keycode:
		KEY_F1, KEY_ESCAPE:
			get_viewport().set_input_as_handled()
			_close()
		KEY_PAGEUP, KEY_PAGEDOWN:
			get_viewport().set_input_as_handled()
			_switch_tab(posmod(_group + (1 if event.keycode == KEY_PAGEDOWN else -1), GROUPS.size()))

func _add_group(index: int) -> void:
	var group: String = GROUPS.keys()[index]
	var tab: Button = preload("res://pages/play/mods/tab.tscn").instantiate()
	var content: HBoxContainer = tab.get_node("Caption")
	content.get_node("Text").text = "mods." + group
	content.get_node("Icon").texture = Glyphs.icon(32 + index)
	tab.mouse_entered.connect(func() -> void:
		if _group != index:
			content.modulate = Color.WHITE
	)
	tab.mouse_exited.connect(func() -> void:
		content.modulate = MINT if _group == index else Color("9aabc7")
	)
	tab.pressed.connect(_switch_tab.bind(index))
	$Body/Tabs.add_child(tab)
	for i in GROUPS[group].size():
		var code: String = GROUPS[group][i]
		var item: Dictionary = _items[code]
		var tile: Button = TILE.instantiate()
		var color: Color = ACCENTS[i]
		item.icon = Glyphs.icon(index * 8 + i)
		item.color = color
		item.group = index
		tile.get_node("IconPlate").add_theme_stylebox_override("panel", Glyphs.panel(Color(color, 0.11), 16))
		tile.get_node("Icon").texture = item.icon
		tile.get_node("Icon").modulate = color
		tile.get_node("Name").text = "mods." + code
		tile.get_node("Code").text = code
		tile.get_node("Code").modulate = color
		tile.get_node("Tick").texture = Glyphs.icon(38)
		tile.add_theme_stylebox_override("pressed", Glyphs.panel(Color("1a3947"), 17, MINT))
		tile.add_theme_stylebox_override("hover_pressed", Glyphs.panel(Color("21505a"), 17, MINT))
		tile.tooltip_text = tr("mods.desc." + code)
		tile.pressed.connect(_toggle.bind(item.key))
		_buttons[item.key] = tile
		$Body/Grid.add_child(tile)

func _switch_tab(index: int, animate := true) -> void:
	_group = index
	var focus := get_viewport().gui_get_focus_owner()
	if focus and $Body/Grid.is_ancestor_of(focus):
		$Body/Tabs.get_child(index).grab_focus()
	for item in _items.values():
		_buttons[item.key].visible = item.group == index
	for i in GROUPS.size():
		var tab: Button = $Body/Tabs.get_child(i)
		var color := MINT if i == index else Color("9aabc7")
		tab.get_node("Caption").modulate = color
	var x := 51.0 + index * 218
	if _slide:
		_slide.kill()
	if _motion and animate:
		_slide = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_slide.tween_property($Body/Indicator, "position:x", x, 0.16)
	else:
		$Body/Indicator.position.x = x

func _toggle(key: String) -> void:
	model.ToggleMod(key)
	_selected = key
	_refresh()

func _inspect(item: Dictionary) -> void:
	_switch_tab(item.group)
	_selected = item.key
	_refresh()

func _reset() -> void:
	model.ResetMods()
	_selected = ""
	_refresh()

func _configure(name: String, value: float) -> void:
	model.Configure(_selected, name, value)
	_stats(summary())
	detail.get_node("Options").sync(model.Options(_selected))

func _reroll() -> void:
	model.Reroll()
	detail.get_node("Options").sync(model.Options(_selected))

func _stats(data: Dictionary) -> void:
	$Body/Rate.text = "%.2f×" % data.rate
	var value: float = snappedf(data.multiplier, 0.00001)
	$Body/Score.text = "×%.2f" % value if is_equal_approx(value, snappedf(value, 0.01)) else "×" + str(value)

func _refresh() -> void:
	var data := summary()
	_stats(data)
	for tag in $Body/Tags.get_children():
		$Body/Tags.remove_child(tag)
		tag.queue_free()
	var empty: bool = data.keys.is_empty()
	$Body/Reset.disabled = empty
	$Body/Empty.visible = empty
	$Body/Tags.position.y = 750 if data.keys.size() <= 10 else 725
	if _selected not in data.keys:
		_selected = "" if empty else data.keys.back()
	var current := {}
	for item in _items.values():
		var active: bool = item.key in data.keys
		var button: Button = _buttons[item.key]
		button.set_pressed_no_signal(active)
		button.get_node("Selection").add_theme_stylebox_override("panel", _checked if active else _circle)
		button.get_node("Tick").visible = active
		if active:
			_add_tag(item)
			if item.key == _selected:
				current = item
	_show_detail(current)

func _add_tag(item: Dictionary) -> void:
	var tag := Button.new()
	tag.text = item.code
	tag.tooltip_text = tr("mods." + item.code)
	tag.custom_minimum_size = Vector2(70, 44)
	tag.add_theme_font_size_override("font_size", 22)
	tag.add_theme_color_override("font_color", item.color)
	tag.add_theme_stylebox_override("normal", Glyphs.panel(Color(item.color, 0.12), 11,
		item.color if item.key == _selected else Color.TRANSPARENT))
	tag.pressed.connect(_inspect.bind(item))
	tag.mouse_default_cursor_shape = CURSOR_POINTING_HAND
	$Body/Tags.add_child(tag)

func _show_detail(item: Dictionary) -> void:
	var idle := item.is_empty()
	var options: Array = [] if idle else model.Options(item.key)
	var has_controls := not options.is_empty()
	var view: Control = detail.get_node("Editor" if has_controls else "Overview")
	detail.get_node("Overview").visible = not has_controls
	detail.get_node("Editor").visible = has_controls
	detail.get_node("Overview/Cat").visible = idle
	detail.get_node("Options").display(options, _selected == "random")
	view.get_node("Art").visible = not idle
	view.get_node("Code").visible = not idle
	view.get_node("Name").text = "mods.intro" if idle else "mods." + item.code
	view.get_node("Description").text = "mods.hint" if idle else "mods.desc." + item.code
	if not idle:
		view.get_node("Code").text = item.code
		view.get_node("Code").modulate = item.color
		view.get_node("Art").texture = item.icon
		view.get_node("Art").modulate = item.color
