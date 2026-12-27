extends ColorRect

signal track_selected(index: int)
signal exit_requested
const TITLES := {"songs":"home.jukebox", "quit":"home.quit_title",
	"select":"home.select", "profile":"home.profile",
	"library":"home.library", "editor":"home.draft"}
var active := ""
var _origin: Control
@onready var _entrance := preload("res://components/panel_entrance.gd").new(self, $Sheet)

func _ready() -> void:
	$Sheet/Close.pressed.connect(hide)
	$Sheet/quit/Cancel.pressed.connect(hide)
	$Sheet/quit/Confirm.pressed.connect(exit_requested.emit)
	$Sheet/songs/First.pressed.connect(_pick.bind(0))
	$Sheet/songs/Second.pressed.connect(_pick.bind(1))
	visibility_changed.connect(_restore)

func open(which: String, current: int, motion := true) -> void:
	_origin = get_viewport().gui_get_focus_owner()
	if _origin:
		_origin.release_focus()
	_show_page(which, current)
	_highlight($Sheet/songs/First, current == 0)
	_highlight($Sheet/songs/Second, current == 1)
	show()
	_entrance.play(motion)

func _show_page(which: String, current: int) -> void:
	active = which
	var content := "songs" if which in ["select", "library"] else which
	for page in ["songs", "quit", "editor", "profile"]:
		$Sheet.get_node(page).visible = page == content
	$Sheet/Title.text = TITLES[which]
	if content == "songs":
		$Sheet/songs/Hint.text = {"select":"home.preview_hint",
			"library":"home.edit_hint", "songs":"home.listen"}[which]
		for action in [$Sheet/songs/First/Play, $Sheet/songs/Second/Play]:
			action.modulate = Color.WHITE if which == "library" else Color("#172d77")
			action.texture = preload("res://assets/icons/pencil.svg") if which == "library" else preload("res://assets/icons/play.svg")
	if which == "editor":
		$Sheet/editor/Grid.select(current)
		$Sheet/editor/Song.text = $Sheet/songs/First/Text.text if current == 0 else $Sheet/songs/Second/Text.text

func _restore() -> void:
	if not visible:
		if is_instance_valid(_origin):
			_origin.grab_focus.call_deferred()

func _highlight(button: Button, chosen: bool) -> void:
	var source := $Sheet/quit/Confirm/Bg if chosen else $Sheet/quit/Cancel/Bg
	button.get_node("Bg").add_theme_stylebox_override("panel", source.get_theme_stylebox("panel"))

func _pick(index: int) -> void:
	if active == "library":
		_show_page("editor", index)
		return
	track_selected.emit(index)
	hide()

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.pressed and not $Sheet.get_global_rect().has_point(event.position):
		hide()
		accept_event()
