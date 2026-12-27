extends OptionButton
## A session-only conversion. The bridge owns exclusivity with IN / HO.
signal changed(key: String)

var _items: Array = []
var _active := ""

func bind(rows: Array) -> void:
	_items = rows
	clear()
	add_item("drill.off")
	for item: Dictionary in rows:
		add_item("drill." + item.code)
	item_selected.connect(_picked)
	var popup := get_popup()
	popup.add_theme_font_size_override("font_size", 23)
	popup.add_theme_constant_override("v_separation", 20)
	popup.add_theme_constant_override("h_separation", 15)
	_translate()

func _picked(index: int) -> void:
	var key: String = "" if index == 0 else _items[index - 1].key
	if key != _active:
		changed.emit(key if key else _active)

func present(key: String) -> void:
	_active = key
	var at := 0
	for i in _items.size():
		if _items[i].key == key:
			at = i + 1
	select(at)
	modulate = Color("ffa1c4") if at else Color.WHITE
	_translate()

func hint() -> String:
	return "" if selected <= 0 else "drill.desc." + current_code()

func current_code() -> String:
	return "" if selected <= 0 else str(_items[selected - 1].code)

func _translate() -> void:
	tooltip_text = tr("drill.explain")
	for i in _items.size():
		set_item_tooltip(i + 1, tr("drill.desc." + str(_items[i].code)))

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_translate()
