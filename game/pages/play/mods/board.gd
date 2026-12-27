extends HBoxContainer
## Reuse each column and key when changing views or narrowing the search.
signal requested(key: String)
signal inspected(code: String)

const COLUMN := preload("res://pages/play/mods/group.tscn")
const TILE := preload("res://pages/play/mods/tile.tscn")
const COMMON := ["HT", "DT", "NC", "EZ", "DA", "NF", "RD", "MR", "AD", "FI", "HD", "FL"]
const ART := {
	"tempo": preload("res://pages/play/mods/art/tempo.svg"),
	"difficulty": preload("res://pages/play/mods/art/difficulty.svg"),
	"chart": preload("res://pages/play/mods/art/chart.svg"),
	"challenge": preload("res://pages/play/mods/art/challenge.svg")
}
const ACCENTS := {
	"tempo": Color("70dfc0"), "difficulty": Color("ff91a6"),
	"chart": Color("85c6ff"), "challenge": Color("c1a4fc")
}
var buttons := {}
var show_all := false

func is_common(code: String) -> bool:
	return code in COMMON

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

func filter(active: bool, matches: Array[String], first: String) -> bool:
	var expanded := show_all or active
	for column in get_children():
		var any := false
		column.set_spacious(not expanded or (active and matches.size() <= 3))
		for tile in column.get_node("Keys").get_children():
			var matched: bool = not active or tile.code in matches
			tile.visible = matched and (expanded or is_common(tile.code))
			tile.show_match(matched, tile.code == first, active)
			any = any or tile.visible
		column.visible = any
	return expanded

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
