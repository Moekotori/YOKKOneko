extends Control
## Show the actual difficulties contained in the selected osu! archive.

signal requested(id: int)
var _id := 0
var _key := ""
var _maps: Array
@onready var _list := $Scroll/Maps

func _ready() -> void:
	$Get.pressed.connect(func(): requested.emit(_id))

func present(pack: Dictionary, maps: Array) -> void:
	_id = pack.id
	_key = pack.key
	_maps = maps
	$Heading.present(pack)
	$Scroll.scroll_vertical = 0
	while _list.get_child_count() < maps.size():
		_list.add_child(preload("res://pages/dan/pack_map.tscn").instantiate())
	for item in _list.get_children():
		var i := item.get_index()
		item.visible = i < maps.size()
		if item.visible:
			var data: Dictionary = maps[i]
			item.get_node("Number").text = "%02d" % (i + 1)
			item.get_node("Version").text = data.version if data.version else "#%d" % data.id
			item.get_node("MapId").text = "#%d" % data.id if data.version else ""
			item.tooltip_text = "%s   ·   #%d" % [data.version, data.id]
	show()

func update_state(states: Dictionary, saved: Dictionary) -> void:
	if not visible:
		return
	var done := saved.has(_key)
	var state: String = states.get(_key, "")
	$Get.disabled = done or state in ["queued", "downloading"]
	$Get.set_caption("common.done" if done else "download." + (state if state else "get"))
	$Get.accessibility_name = $Get.caption
	var owned := 0
	for i in _maps.size():
		var installed: bool = done or _maps[i].installed
		_list.get_child(i).get_node("Check").visible = installed
		owned += int(installed)
	$Heading.coverage(owned, _maps.size())
