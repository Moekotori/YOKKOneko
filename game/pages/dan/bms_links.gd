extends PopupMenu
## Only fixed catalog and event pages are opened. Old table links are copy-only.

const COPY := 100
const PACKAGE_2018 := "https://nekokan.dyndns.info/~lobsak/genocide/grade.html"
const PACKAGE_2012 := "https://nekokan.dyndns.info/~lobsak/genoside/"
const SKILL := "https://stellabms.xyz/skill-simulator"
const MOCHA := "https://mocha-repository.info/songs/"
const LR2DB := "https://lr2db.congenial-spirits.com/chart/"
const GUIDES := {
	"BMS · GENOSIDE 2018": [PACKAGE_2018, "https://srdbms.otodo.net/dn3.html", PACKAGE_2012],
	"BMS · GENOSIDE 2018 発狂": [PACKAGE_2018, "https://srdbms.otodo.net/di3.html", PACKAGE_2012],
	"BMS · GENOSIDE 2018 DP": [PACKAGE_2018, PACKAGE_2012],
	"BMS · GENOSIDE 2018 DP 発狂": [PACKAGE_2018, PACKAGE_2012],
	"BMS · GENOSIDE 2012": [PACKAGE_2012, "https://srdbms.otodo.net/dn2.html"],
	"BMS · GENOSIDE 2012 発狂": [PACKAGE_2012, "https://srdbms.otodo.net/di2.html"],
	"BMS · LR2IR 2009": ["https://srdbms.otodo.net/dn1.html"],
	"BMS · LR2IR 2009 発狂": ["https://srdbms.otodo.net/di1.html"],
	"BMS · NEW GENERATION": ["https://rattoto10.jounin.jp/course.html"],
	"BMS · NEW GENERATION 通常": ["https://rattoto10.jounin.jp/course.html"],
	"BMS · Satellite v2": [SKILL],
	"BMS · Stella v4": [SKILL],
	"BMS · DP Satellite": [SKILL],
}

func _ready() -> void:
	index_pressed.connect(_choose)

func guide_label(grade: Dictionary) -> String:
	if not grade.get("built_in", false) or not GUIDES.has(grade.series):
		return ""
	return "dan.bms_package" if grade.series.contains("GENOSIDE") else "dan.bms_index"

func guide(button: Button, grade: Dictionary) -> void:
	if guide_label(grade).is_empty():
		return
	clear()
	for address: String in GUIDES[grade.series]:
		var label := address.get_slice("/", 2)
		if address == PACKAGE_2018:
			label = "GENOSIDE 2018 + Append"
		elif address == PACKAGE_2012:
			label = "GENOSIDE 2012 + Append"
		_add(label, address)
	_show_at(button)

func present(button: Button, song: Dictionary, difference: bool) -> void:
	clear()
	_add("BMS SEARCH", song.difference if difference else song.page)
	if not difference and song.event_page:
		_add("Manbow · BMS Event", song.event_page)
	var link: String = song.sabun_url if difference else song.get("work_url", "")
	if link:
		var key := "dan.bms_copy_link" if difference else "dan.bms_copy_work"
		_add(tr(key) % link.get_slice("/", 2), link, COPY)
	if difference or song.get("lookup", false):
		var md5: String = song.hash
		if md5.length() == 32 and md5.is_valid_hex_number(false):
			_add("Mocha-Repository", MOCHA + md5)
			_add("LR2DB", LR2DB + md5)
	_show_at(button)

func _add(label: String, address: String, id := -1) -> void:
	add_item(label, id)
	set_item_metadata(item_count - 1, address)
	set_item_tooltip(item_count - 1, address)

func _show_at(button: Button) -> void:
	if item_count == 1:
		_choose(0)
		return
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
		return
	for base: String in [MOCHA, LR2DB]:
		var digest := address.trim_prefix(base)
		if address.begins_with(base) and digest.length() == 32 and digest.is_valid_hex_number(false):
			OS.shell_open(address)
			return
	for pages: Array in GUIDES.values():
		if address in pages:
			OS.shell_open(address)
			return
