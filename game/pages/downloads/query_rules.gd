extends Button
## Every example is checked against the active catalog's parser. Native buttons
## support keyboard and touch and keep the label separate from the editable term.
signal requested(example: String)
const Style := preload("res://pages/downloads/style.gd")
const Condition := preload("res://pages/downloads/query_condition.tscn")
const EXAMPLES := {
	"title=\"Blue Signal\"": ["download.rule_title", "disc"],
	"artist=\"YOKKO Originals\"": ["download.rule_artist", "note"],
	"mapper=YOKKO": ["download.rule_mapper", "pen"],
	"diff=Hard|Insane": ["download.rule_diff", "chart"],
	"-remix": ["download.rule_exclude", "x"],
	"tag=streams": ["download.rule_tag", "spark"],
	"source=anime": ["download.rule_origin", "album"],
	"genre=techno": ["download.rule_genre", "album"],
	"bpm=140-180": ["BPM", "pulse"],
	"length<=2:30": ["select.length", "clock"],
	"ln>=30%": ["download.rule_holds", "hold"],
	"songs>=10": ["download.rule_songs", "stack"],
	"installed=yes": ["download.only_installed", "folder"]
}
var _idle := Style.UI.panel(Color.TRANSPARENT, 8)
var _hot := Style.UI.panel(Color(Style.ACCENT, 0.12), 8)

func _ready() -> void:
	var panel := Style.UI.panel(Color("242130"), 14, Color("efdcff38"), 1)
	panel.set_content_margin_all(18)
	$Sheet.add_theme_stylebox_override("panel", panel)
	for box in [_idle, _hot]:
		box.content_margin_left = 46
		box.content_margin_right = 276
	pressed.connect(show_popup)
	%Close.pressed.connect($Sheet.hide)
	$Sheet.popup_hide.connect(queue_redraw)
	visibility_changed.connect(func() -> void:
		if not is_visible_in_tree():
			$Sheet.hide()
	)

func present(source: String, parser: RefCounted) -> void:
	$Sheet.hide()
	for old in %Items.get_children():
		%Items.remove_child(old)
		old.queue_free()
	visible = source != "Malody"
	if not visible:
		return
	for code: String in EXAMPLES:
		if parser.Read(source, code).problem != "":
			continue
		var button := Condition.instantiate() as Button
		button.text = EXAMPLES[code][0]
		button.get_node("Example").text = code
		button.accessibility_description = code
		for state in ["normal", "hover", "pressed", "hover_pressed"]:
			button.add_theme_stylebox_override(state, _idle if state == "normal" else _hot)
		button.draw.connect(_icon.bind(button, EXAMPLES[code][1]))
		button.pressed.connect(_choose.bind(code))
		%Items.add_child(button)

func set_motion(enabled: bool) -> void:
	%Close.motion = enabled

func is_open() -> bool:
	return $Sheet.visible

func show_popup() -> void:
	if disabled or %Items.get_child_count() == 0:
		return
	var sheet := $Sheet as PopupPanel
	sheet.reset_size()
	var origin := get_screen_position() + Vector2((size.x - sheet.size.x) * 0.5, size.y + 7.0)
	sheet.popup(Rect2i(Vector2i(origin), sheet.size))
	%Items.get_child(0).grab_focus(true)
	queue_redraw()

func _choose(code: String) -> void:
	$Sheet.hide()
	requested.emit.call_deferred(code)

func _icon(button: Button, glyph: String) -> void:
	var hot := button.is_hovered() or button.has_focus(true)
	Style.UI.icon(button, glyph, Vector2(22, button.size.y / 2), 19, Style.ACCENT if hot else Style.DIM)

func _draw() -> void:
	var color := Style.ACCENT if is_hovered() or has_focus(true) or is_open() else Style.SECONDARY
	draw_arc(size * 0.5, 14, 0, TAU, 40, color, 1.8, true)
