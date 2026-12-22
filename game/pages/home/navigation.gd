extends Control
## A single cursor follows either the keyboard or the pointer.
var motion := true
var _selected := 0
var hotkeys := ["", "", ""]
const WIDE := preload("res://assets/fonts/audiowide.ttf")
const SERIF := preload("res://assets/fonts/title-serif.ttf")
const LATIN := preload("res://assets/fonts/outfit.ttf")
const HAN := preload("res://assets/fonts/han.ttf")
@export_enum("Audiowide", "中文标题", "Outfit") var type_style := 0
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
		row.get_node("Caption").pivot_offset = Vector2(0, row.size.y * 0.5)
	apply_type(type_style)
	choose(0, true)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		apply_type(type_style)

func apply_type(style: int) -> void:
	type_style = style
	var latin := FontVariation.new()
	latin.base_font = LATIN
	latin.variation_opentype = {TextServerManager.get_primary_interface().name_to_tag("wght"): 780.0}
	latin.spacing_glyph = 3 if style == 1 else -2
	var bilingual := TranslationServer.get_locale().get_slice("_", 0) != "en"
	for row in entries:
		var caption := row.get_node("Caption") as HBoxContainer
		var english := caption.get_node("English") as Label
		var title := caption.get_node("Title") as Label
		title.visible = bilingual
		caption.move_child(title, 0 if style == 1 else 1)
		english.text = row.name.to_upper() if style != 2 else str(row.name)
		english.add_theme_font_override("font", WIDE if style == 0 else latin)
		english.add_theme_font_size_override("font_size", 52 if not bilingual and style == 1 else [52, 23, 70][style])
		title.add_theme_font_override("font", SERIF if style == 1 else HAN)
		title.add_theme_font_size_override("font_size", 51 if style == 1 else 29)
		title.modulate.a = 1.0 if style == 1 else 0.88
		english.modulate.a = 0.74 if bilingual and style == 1 else 1.0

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
		var ink := Color("#102970") if selected else Color("#345482")
		_slide.tween_property(caption, "position:x", 89.0 if selected else 64.0, seconds)
		_slide.tween_property(caption, "scale", Vector2.ONE * (1.0 if selected else 0.79), seconds)
		_slide.tween_property(caption, "modulate", ink, seconds)
		var hotkey := entries[i].get_node("Hotkey") as Panel
		hotkey.visible = not OS.has_feature("mobile")
		hotkey.size.x = 86 if selected else maxi(42, hotkeys[i].length() * 13 + 12)
		hotkey.position.x = 562 - hotkey.size.x
		var key := hotkey.get_node("Key") as Label
		key.text = "ENTER" if selected else hotkeys[i]
		key.size.x = hotkey.size.x
		key.modulate = Color("#12285c") if selected else Color("#405779")
		hotkey.modulate = Color.WHITE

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
