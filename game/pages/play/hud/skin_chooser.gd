extends Control
## Preview selection is local to this editor. Only the HUD draft is saved.
signal loading
signal updated(id: String)
signal copy_requested

var catalog: Array = []
var busy := false
var motion := true

var _bound := false
var _keys := 0
var _items: Array = []
var _active := ""
var _chosen := {}
var _ready_to_pick := false
var _plain := false
var _failed := false
@onready var browser := $Drop/Browser
@onready var _entrance := preload("res://components/panel_entrance.gd").new($Outside, $Drop)

func _ready() -> void:
	$Model.Listed.connect(_listed)
	$Model.Presented.connect(_presented)
	$Select.pressed.connect(_toggle)
	$Copy.pressed.connect(copy_requested.emit)
	$Outside.gui_input.connect(_outside)
	$Drop/Current.pressed.connect(_choose.bind("active"))
	browser.chosen.connect(_choose)
	browser.list.item_clicked.connect(_clicked)
	$Select.disabled = true
	$Copy.disabled = true

func bind(library: Node, field: Control, round_source: Node) -> void:
	_bound = library != null
	if _bound:
		$Model.Bind(library, field, round_source)

func switch_mode(keys: int, requested: Variant = null) -> void:
	if not _bound:
		return
	if keys == _keys:
		if requested != null and requested != _chosen.get(keys):
			_choose(requested)
		return
	dismiss()
	_keys = keys
	_ready_to_pick = false
	_items = []
	_choose(_chosen.get(keys, "active") if requested == null else requested)

func _listed(items: Array, active: String) -> void:
	catalog = items
	_items = items.filter(func(item: Dictionary) -> bool: return _keys in item.keys)
	_active = active
	_ready_to_pick = true
	browser.populate(_items, _keys, active, true)

func _presented(id: String, plain: bool, failed: bool) -> void:
	busy = false
	_chosen[_keys] = id
	_plain = plain
	_failed = failed
	browser.populate(_items, _keys, id, false)
	$Select.disabled = not _ready_to_pick
	$Copy.disabled = not _ready_to_pick
	$Drop/Current.disabled = id == _active
	_caption()
	updated.emit(id)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _ready_to_pick:
		browser.refresh_language()
		_caption()

func _caption() -> void:
	var current: Dictionary = browser.active.info
	# Keep the duplicate number from the list. The format already has its own caption.
	$Select/Name.text = browser.active.title.trim_prefix("[%s]  " % browser.active.source)
	$Select/Name.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
	var label := tr("hud.skin_preview")
	if not current.id.is_empty():
		label += "    /    " + str(browser.active.source)
	if _plain:
		label += "    /    " + tr("skins.plain")
	$Select/Caption.text = tr("hud.skin_error") if _failed else label
	$Select/Caption.modulate = Color("ffc582") if _failed else Color("ababaf")
	$Select.tooltip_text = browser.active.title + "    ·    " + tr("hud.skin")
	$Select.accessibility_name = label + "   " + $Select/Name.text

func _choose(id: String) -> void:
	dismiss()
	busy = true
	$Select.disabled = true
	$Copy.disabled = true
	loading.emit()
	$Select/Name.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_INHERIT
	$Select/Name.text = "skins.loading"
	$Model.ShowSkin(_keys, id)

func _toggle() -> void:
	if is_open():
		dismiss()
		return
	$Outside.show()
	$Drop.show()
	_entrance.play(motion)
	browser.populate(_items, _keys, _chosen.get(_keys, _active), true)
	if not OS.has_feature("mobile"):
		browser.search.grab_focus()

func is_open() -> bool:
	return $Drop.visible

func dismiss() -> void:
	$Outside.hide()
	$Drop.hide()

func _outside(event: InputEvent) -> void:
	if event.is_pressed() and (event is InputEventMouseButton or event is InputEventScreenTouch):
		accept_event()
		dismiss()

func _clicked(index: int, _at: Vector2, button: int) -> void:
	if button == MOUSE_BUTTON_LEFT and browser.list.get_item_metadata(index).id == _chosen.get(_keys):
		dismiss()
