extends PopupMenu
## Only fixed catalog and event pages are opened. Old table links are copy-only.

const COPY := 2

func _ready() -> void:
	index_pressed.connect(_choose)

func present(button: Button, song: Dictionary, difference: bool) -> void:
	clear()
	var page: String = song.difference if difference else song.page
	var other: String = song.sabun_url if difference else song.event_page
	if other.is_empty():
		_open(page)
		return
	add_item("BMS SEARCH")
	set_item_metadata(0, page)
	if difference:
		add_item(tr("dan.bms_copy_link") % other.get_slice("/", 2), COPY)
	else:
		add_item("Manbow · BMS Event")
	set_item_metadata(1, other)
	set_item_tooltip(1, other)
	reset_size()
	var origin := button.get_screen_position() + Vector2(button.size.x - size.x, button.size.y + 5)
	popup(Rect2i(Vector2i(origin), size))

func _choose(index: int) -> void:
	var address: String = get_item_metadata(index)
	if get_item_id(index) == COPY:
		DisplayServer.clipboard_set(address)
	else:
		_open(address)

func _open(address: String) -> void:
	if address.begins_with("https://bmssearch.net/") or address.begins_with("https://manbow.nothing.sh/event/event.cgi?"):
		OS.shell_open(address)
