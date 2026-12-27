extends VBoxContainer
## Always offer the shortest way out of a failed or empty query.
signal retry
signal next
signal reset
signal edit
const Style := preload("res://pages/downloads/style.gd")
const UI := preload("res://pages/song_select/palette.gd")
var _action: Signal

func _ready() -> void:
	%Recover.pressed.connect(func() -> void: _action.emit())
	var base := UI.panel(Color(Style.ACCENT, 0.12), 8)
	base.content_margin_left = 20
	base.content_margin_right = 20
	%Recover.add_theme_stylebox_override("normal", base)
	var hover := base.duplicate() as StyleBoxFlat
	hover.bg_color = Color(Style.ACCENT, 0.21)
	%Recover.add_theme_stylebox_override("hover", hover)
	%Recover.add_theme_stylebox_override("pressed", hover)

func present(problem: String, more: bool, filtered: bool) -> void:
	show()
	%Message.text = Style.problem_key(problem) if problem else ("download.more" if more else "download.empty")
	var glyph := "search"
	%Recover.visible = problem != "loading"
	if problem == "loading":
		glyph = "clock"
	elif problem in ["network", "timeout", "busy"] or %Message.text == "download.service":
		glyph = "pulse"
		_action = retry
		%Recover.text = "download.retry"
	elif more:
		_action = next
		%Recover.text = "download.next"
	elif filtered:
		glyph = "sliders"
		_action = reset
		%Recover.text = "download.reset_filters"
	else:
		_action = edit
		%Recover.text = "download.edit_search"
	%Symbol.present(glyph)
