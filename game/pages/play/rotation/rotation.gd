extends VBoxContainer
## Only this optional result row owns the rotation. A normal game uses the
## original result card and keeps the default retry and return shortcuts.
signal next(details: Dictionary)

const UI := preload("res://pages/song_select/palette.gd")
const Choice := preload("res://pages/play/rotation/choice.tscn")
const PatternNames := preload("res://components/difficulty/pattern_names.gd")
const COLORS := {"near": Color("83e7e3"), "weak": Color("ffabbd"), "fresh": Color("ffdc91"), "random": UI.LIGHT}
var _rows: Array = []
@onready var _choices_in := preload("res://components/motion/reveal.gd").new($Choices)

func _ready() -> void:
	$Source.Offered.connect(_present)

func visit(catalog: Node, index: int) -> void:
	$Source.Visit(catalog, index)

func clear() -> void:
	dismiss()
	$Source.Clear()

func dismiss() -> void:
	$Source.Cancel()
	_rows = []
	for item in $Choices.get_children():
		$Choices.remove_child(item)
		item.queue_free()
	hide()

func offer(catalog: Node) -> bool:
	if not $Source.Active():
		return false
	dismiss()
	show()
	$Title.text = "…"
	$Source.Offer(catalog)
	return true

func _present(rows: Array) -> void:
	_rows = rows
	if not rows.is_empty():
		_choices_in.play(0.18, 0.19)
	$Title.text = "rotation.empty" if rows.is_empty() else "rotation.next"
	for i in rows.size():
		var song: Dictionary = rows[i]
		var button := Choice.instantiate() as Button
		$Choices.add_child(button)
		var tint: Color = COLORS[song.reason]
		var reason := button.get_node("Content/Reason")
		var fields := [i + 1, StringName("rotation." + song.reason)]
		if song.focus:
			fields.append(PatternNames.key(song.focus))
		reason.display("%d    %s  ·  %s" if song.focus else "%d    %s", fields)
		reason.add_theme_color_override("font_color", tint)
		button.get_node("Content/Title").text = song.title
		var rating := ""
		if song.level > 0:
			rating = "★ %.2f   " % song.level
		elif song.source_level > 0:
			rating = "%s %.2f   " % [song.source_unit, song.source_level]
		button.get_node("Content/Info").text = "%s   %s%s" % [song.layout, rating, song.version]
		button.tooltip_text = "%s  ·  %s\n%s" % [song.title, song.artist, song.version]
		button.add_theme_stylebox_override("normal", UI.panel(Color("101f3bf7"), 21))
		button.add_theme_stylebox_override("hover", UI.panel(Color("19324d"), 21, tint, 2))
		button.add_theme_stylebox_override("focus", UI.panel(Color.TRANSPARENT, 21, tint, 2))
		button.pressed.connect(_pick.bind(i))

func _pick(index: int) -> void:
	if not is_visible_in_tree() or index < 0 or index >= _rows.size():
		return
	var choice: Dictionary = _rows[index]
	dismiss()
	next.emit(choice.merged({"rotation": true}))

func handle(event: InputEventKey) -> bool:
	if not visible or event.echo or event.get_modifiers_mask() != 0:
		return false
	var key := event.keycode - KEY_1
	if key < 0 or key >= _rows.size():
		return false
	_pick(key)
	return true
