extends MenuButton
## The page binds both pickers to a single download preference.
signal chosen(name: String)
const UI := preload("res://pages/song_select/palette.gd")
const Style := preload("res://pages/downloads/style.gd")
@export var open_up := true
var _names := PackedStringArray()

func _ready() -> void:
	Style.dropdown(self)
	if open_up:
		get_popup().visibility_changed.connect(_place_above)
	get_popup().index_pressed.connect(func(index: int) -> void: chosen.emit(_names[index]))

func _place_above() -> void:
	var menu := get_popup()
	if menu.visible:
		# A popup clamped against the bottom edge would select its last item on mouse-up.
		var origin := get_screen_position()
		menu.position = Vector2i(origin + Vector2(size.x - menu.size.x, -menu.size.y - 6))

func configure(names: PackedStringArray, current: String) -> void:
	_names = PackedStringArray([""])
	_names.append_array(names)
	var menu := get_popup()
	menu.clear()
	for name in _names:
		menu.add_item(name if name else "download.mirror_auto")
	present(current)

func present(current: String) -> void:
	var index := maxi(0, _names.find(current))
	Style.select_item(get_popup(), index)
	$Row/Value.text = _names[index] if index else "download.mirror_auto"
	_describe()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_describe()

func _describe() -> void:
	accessibility_name = tr("download.mirror") + " " + tr($Row/Value.text)
	queue_redraw()

func _draw() -> void:
	var hot := is_hovered() or has_focus(true) or get_popup().visible
	var color := Style.ACCENT if hot else Style.SECONDARY
	UI.icon(self, "down" if get_popup().visible == open_up else "up", Vector2(size.x - 15, size.y / 2), 17, color)
