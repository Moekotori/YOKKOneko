extends Control
## A single cursor follows either the keyboard or the pointer.
var motion := true
var _selected := 0
var hotkeys := ["", "", ""]
const WIDE := preload("res://assets/fonts/audiowide.ttf")
const SERIF := preload("res://assets/fonts/title-serif.ttf")
const LATIN := preload("res://assets/fonts/outfit.ttf")
const HAN := preload("res://assets/fonts/menu-sc.ttf")
@export_enum("Audiowide", "中文标题", "Outfit") var type_style := 2
var _slide: Tween
@onready var entries: Array[Button] = [$Play, $Editor, $Online]

func _ready() -> void:
	for i in entries.size():
		var row := entries[i]
		for state in ["normal", "hover", "pressed", "focus", "hover_pressed"]:
			row.add_theme_stylebox_override(state, StyleBoxEmpty.new())
		row.mouse_entered.connect(_hover.bind(i))
		row.focus_entered.connect(choose.bind(i))
		row.pressed.connect(choose.bind(i))
	apply_type(type_style)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		apply_type(type_style)

func apply_type(style: int) -> void:
	type_style = style
	var bilingual := TranslationServer.get_locale().get_slice("_", 0) != "en"
	var weight := TextServerManager.get_primary_interface().name_to_tag("wght")
	var latin := FontVariation.new()
	latin.base_font = LATIN
	latin.variation_opentype = {weight: 610.0}
	latin.spacing_glyph = 3 if style == 1 and bilingual else 0
	var han := FontVariation.new()
	han.base_font = HAN
	han.variation_opentype = {weight: 560.0}
	han.spacing_glyph = 2
	for row in entries:
		var caption := row.get_node("Caption") as HBoxContainer
		var english := caption.get_node("English") as Label
		var title := caption.get_node("Title") as Label
		title.visible = bilingual
		caption.move_child(title, 0 if style == 1 else 1)
		english.text = str(row.name) if style == 2 else row.name.to_upper()
		english.add_theme_font_override("font", WIDE if style == 0 else latin)
		english.add_theme_font_size_override("font_size", [52, 23, 56][style] if bilingual else 52)
		english.custom_minimum_size.x = 198 if style == 2 else 0
		title.add_theme_font_override("font", SERIF if style == 1 else han)
		title.add_theme_font_size_override("font_size", 51 if style == 1 else 25)
		title.modulate.a = 0.84 if style == 2 else 1.0
		english.modulate.a = 0.72 if bilingual and style == 1 else 1.0
	choose(_selected, true)

func bind_keys(profile: RefCounted) -> void:
	hotkeys = [profile.label("select"), profile.label("editor"), profile.label("online")]
	choose(_selected, true)

func _hover(index: int) -> void:
	var owner := get_viewport().gui_get_focus_owner()
	if owner != null and owner != entries[index]:
		owner.release_focus()
	choose(index)

func choose(index: int, immediate := false) -> void:
	if index == _selected and not immediate:
		return
	_selected = index
	if _slide:
		_slide.kill()
	_slide = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
	var seconds := 0.15 if motion and not immediate else 0.0
	_slide.tween_property($Cursor, "position:y", entries[index].position.y, seconds)
	for i in entries.size():
		var caption := entries[i].get_node("Caption") as Control
		var selected := i == index
		var ink := Color("#12399f") if selected else Color("#365178")
		_slide.tween_property(caption, "modulate", ink, seconds)
		var hotkey := entries[i].get_node("Hotkey") as Panel
		hotkey.visible = not OS.has_feature("mobile")
		var key := hotkey.get_node("Key") as Label
		key.text = "ENTER" if selected else hotkeys[i]
		hotkey.size.x = maxf(38.0, key.get_minimum_size().x + 24.0)
		hotkey.position.x = 562.0 - hotkey.size.x
		key.size.x = hotkey.size.x
		key.self_modulate = ink
		hotkey.self_modulate = Color("#d8eaff") if selected else Color("#e6f1fc")

func navigate(event: InputEventKey) -> bool:
	if $Logo.listening:
		if event.keycode in [KEY_UP, KEY_DOWN, KEY_ENTER, KEY_KP_ENTER]:
			$Logo.expand()
			return true
		return false
	if event.keycode in [KEY_UP, KEY_DOWN]:
		var step := 1 if event.keycode == KEY_DOWN else -1
		entries[posmod(_selected + step, entries.size())].grab_focus()
		return true
	if event.keycode in [KEY_ENTER, KEY_KP_ENTER] and not event.echo:
		entries[_selected].pressed.emit()
		return true
	return false
