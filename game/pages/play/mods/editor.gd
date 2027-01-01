extends ColorRect
## One expandable list of settings for the currently enabled combination.
signal configured(key: String, option: String, value: float)
signal rerolled(key: String)

const SECTION := preload("res://pages/play/mods/section.tscn")
@onready var scroll: ScrollContainer = $Pane/Scroll
@onready var _sections: VBoxContainer = $Pane/Scroll/Sections
@onready var rate := $Pane/Scroll/Sections/Rate
@onready var _entrance := preload("res://components/panel_entrance.gd").new(self, $Pane)
var sections := {}

func _ready() -> void:
	_sections.sort_children.connect(_fit)
	resized.connect(_fit)

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
		accept_event()
		collapse()

func expand(key: String, motion: bool) -> void:
	var opening := not visible
	var focus := get_viewport().gui_get_focus_owner()
	if focus and not is_ancestor_of(focus):
		focus.release_focus()
	var first: Control = sections.get(key, rate)
	if not first.visible:
		first = sections.values().front()
	_sections.move_child(first, 0)
	scroll.scroll_vertical = 0
	show()
	_fit()
	if opening:
		_entrance.play(motion)

func collapse() -> void:
	if not visible:
		return
	var focus := get_viewport().gui_get_focus_owner()
	if focus and is_ancestor_of(focus):
		focus.release_focus()
	hide()

func focus_first() -> void:
	var field := scroll.find_next_valid_focus()
	if field and is_ancestor_of(field):
		field.grab_focus()

func _fit() -> void:
	$Pane.size.y = minf(_sections.get_combined_minimum_size().y + 48, size.y - 18)

func display(data: Dictionary, settings: Dictionary, buttons: Dictionary) -> void:
	rate.visible = not data.dynamic
	if rate.visible:
		rate.display(data, settings.get(data.rate_key, []))
	for key in sections.keys():
		if not settings.has(key):
			var old: Control = sections[key]
			_sections.remove_child(old)
			old.queue_free()
			sections.erase(key)
	for key: String in settings:
		if rate.visible and key == data.rate_key:
			continue
		if sections.has(key):
			sync(key, settings[key])
			continue
		var tile = buttons[key]
		var section := SECTION.instantiate()
		_sections.add_child(section)
		sections[key] = section
		section.get_node("Header/Code").text = tile.code
		section.get_node("Header/Code").modulate = tile.accent
		section.get_node("Header/Name").text = tile.display_name
		var options := section.get_node("Options")
		options.changed.connect(func(option: String, value: float) -> void: configured.emit(key, option, value))
		options.rerolled.connect(rerolled.emit.bind(key))
		options.display(settings[key], key == "random", Vector2(data.rate_min, data.rate_max))

func sync(key: String, options: Array) -> void:
	sections[key].get_node("Options").sync(options)
