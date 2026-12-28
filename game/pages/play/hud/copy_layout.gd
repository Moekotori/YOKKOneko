extends Control
## Audition a source layout on the target artwork. The editor owns the draft.
signal preview_changed
signal finished(confirmed: bool)

const Draft := preload("res://pages/play/hud/draft.gd")
const Profiles := preload("res://app/hud_profiles.gd")
const SkinList := preload("res://pages/skins/skin_list.gd")

var _draft: Draft
var _catalog: Array
var _source := {}
var _mode := 4
var _comparing := false
@onready var _choices_in := preload("res://components/motion/reveal.gd").new($Panel/Browser)
@onready var browser := $Panel/Browser
@onready var _modes := {4: $Panel/Modes/Four, 7: $Panel/Modes/Seven, 0: $Panel/Modes/Other}

var can_copy: bool:
	get: return _draft != null and browser.list.item_count > 0 and _source != _draft.current
var preview: Dictionary:
	get: return _draft.current if _comparing or not browser.list.item_count else _source

func _ready() -> void:
	browser.empty_hint = ""
	browser.chosen.connect(_pick)
	browser.search.text_changed.connect(_search_changed.unbind(1))
	$Compare.button_down.connect(_compare.bind(true))
	$Compare.button_up.connect(_compare.bind(false))
	for mode: int in _modes:
		_modes[mode].pressed.connect(_switch.bind(mode))

func open(draft: Draft, items: Array, target: String) -> void:
	_draft = draft
	_catalog = items
	$Route/Target/Name.text = target
	$Route/Target/Name.tooltip_text = target
	show()
	_switch(draft.mode)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _draft:
		var id: String = browser.active.get("info", {}).get("id", "")
		var query: String = browser.search.text
		_switch(_mode)
		_pick(id)
		browser.search.text = query
		browser.search.text_changed.emit(query)

func dismiss() -> void:
	hide()
	browser.reset()
	_draft = null
	_catalog = []
	_source = {}

func copy() -> void:
	if can_copy:
		_draft.copy_from(browser.active.info.id, _mode)

func handle(event: InputEvent, code: Key) -> bool:
	if browser.search.has_ime_text():
		return false
	if code == KEY_ESCAPE:
		finished.emit(false)
	elif code == KEY_F and event.is_command_or_control_pressed():
		browser.search.grab_focus()
		browser.search.select_all()
	elif code in [KEY_ENTER, KEY_KP_ENTER] and not browser.search.has_focus() and can_copy and not event.is_echo():
		finished.emit(true)
	else:
		return false
	return true

func _switch(mode: int) -> void:
	if mode != _mode:
		_choices_in.play()
	_mode = mode
	_modes[mode].set_pressed_no_signal(true)
	$Route/Target/Caption.text = tr("hud.copy_target") + "    /    " + tr(_modes[_draft.mode].text)
	$Route/Source/Caption.text = tr("hud.copy_source") + "    /    " + tr(_modes[mode].text)
	var edited: Array[Dictionary] = []
	var defaults: Array[Dictionary] = []
	var counts := {}
	var builtin := {"id": "", "name": "YOKKO Neko", "format": tr("skins.default"), "author": ""}
	for item: Dictionary in [builtin] + _catalog:
		if item.id and not _supports_group(item.keys, mode):
			continue
		var title := SkinList.title_for(item, counts, true)
		if item.id == _draft.skin and mode == _draft.mode:
			continue
		if _draft.has_layout(item.id, mode):
			edited.append({"info": item, "title": "●  " + title})
		else:
			defaults.append({"info": item, "title": title})
	browser.show_choices(edited + defaults)
	$Panel/Empty.visible = browser.active.is_empty()
	$Panel/Legend.visible = not edited.is_empty()
	_preview()

static func _supports_group(keys: PackedInt32Array, mode: int) -> bool:
	for key in keys:
		if Profiles.group(key) == mode:
			return true
	return false

func _pick(id: String) -> void:
	if browser.select_id(id):
		_preview()

func _search_changed() -> void:
	var list: ItemList = browser.list
	if list.item_count and list.get_selected_items().is_empty():
		browser.select_id(list.get_item_metadata(0).id)
	_preview()

func _preview() -> void:
	var empty: bool = not browser.list.item_count
	_source = {} if empty else _draft.source_layout(browser.active.info.id, _mode)
	$Route/Source/Name.text = "—" if empty else browser.active.title.trim_prefix("●  ")
	$Route/Source/Name.tooltip_text = $Route/Source/Name.text
	$Compare.disabled = not can_copy
	$Summary.text = "" if empty else tr("hud.copy_stats") % [_source.size(), _source.get(Profiles.AREA, {}).get("scale", 100)]
	if not empty and not can_copy:
		$Summary.text = "hud.copy_same"
	elif not empty and _source.is_empty():
		$Summary.text = "hud.copy_default"
	_compare(false)

func _compare(held: bool) -> void:
	_comparing = held
	$Compare.text = "hud.copy_original" if held else "hud.compare"
	$Route/Source.modulate.a = .42 if held else 1.0
	preview_changed.emit()
