extends HBoxContainer
## All Mods stay on the board. Search only changes which rows take up space.
signal requested(key: String)
signal inspected(code: String)

const COLUMN := preload("res://pages/play/mods/group.tscn")
const TILE := preload("res://pages/play/mods/tile.tscn")
const ART := {
	"tempo": preload("res://pages/play/mods/art/tempo.svg"),
	"difficulty": preload("res://pages/play/mods/art/difficulty.svg"),
	"chart": preload("res://pages/play/mods/art/chart.svg"),
	"challenge": preload("res://pages/play/mods/art/challenge.svg")
}
const ACCENTS := {
	"tempo": Color("67e8c1"), "difficulty": Color("ff88ae"),
	"chart": Color("82caff"), "challenge": Color("c4a2ff")
}
var buttons := {}
var _filtering := false
@onready var _reveal := preload("res://components/motion/reveal.gd").new(self)

func bind(groups: Dictionary, items: Dictionary) -> void:
	for group: String in groups:
		var column := COLUMN.instantiate()
		add_child(column)
		column.configure(group, ACCENTS[group])
		var keys: VBoxContainer = column.get_node("Keys")
		var codes: Array = groups[group]
		for i in codes.size():
			var code: String = codes[i]
			var key: String = items[code].key
			var tile := TILE.instantiate()
			keys.add_child(tile)
			tile.configure(code, items[code].display_name, ART[group], i, ACCENTS[group])
			tile.pressed.connect(requested.emit.bind(key))
			tile.mouse_entered.connect(inspected.emit.bind(code))
			tile.mouse_exited.connect(inspected.emit.bind(""))
			tile.focus_entered.connect(inspected.emit.bind(code))
			tile.focus_exited.connect(inspected.emit.bind(""))
			buttons[key] = tile

func reveal(motion: bool) -> void:
	for column in get_children():
		column.reveal(motion)

func filter(active: bool, matches: Array[String], first: String) -> void:
	if _filtering != active:
		_filtering = active
		_reveal.play(0.58, 0.14)
	for column in get_children():
		var any := false
		for tile in column.get_node("Keys").get_children():
			var matched: bool = not active or tile.code in matches
			tile.show_match(matched, tile.code == first)
			any = any or matched
		column.visible = any

func _visible_keys(group: int) -> Array:
	return get_child(group).get_node("Keys").get_children().filter(
		func(tile: BaseButton) -> bool: return tile.visible)

func focus_group(step: int) -> void:
	var focus := get_viewport().gui_get_focus_owner()
	var in_group: bool = focus and is_ancestor_of(focus)
	var start := focus.get_parent().get_parent().get_index() if in_group else 0
	var slot := _visible_keys(start).find(focus) if in_group else 0
	for offset in range(1, get_child_count() + 1):
		var keys := _visible_keys(posmod(start + step * offset, get_child_count()))
		if not keys.is_empty():
			keys[mini(slot, keys.size() - 1)].grab_focus()
			return
