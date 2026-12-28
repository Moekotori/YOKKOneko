extends ColorRect

signal track_selected(index: int)
signal exit_requested
const TITLES := {"songs":"home.jukebox",
	"select":"home.select", "profile":"home.profile",
	"library":"home.library", "editor":"home.draft"}
@export var song_idle: StyleBox
@export var song_selected: StyleBox
var active := ""
var _origin: Control
@onready var _draft_in := preload("res://components/motion/reveal.gd").new($Sheet/editor)
@onready var _entrance := preload("res://components/panel_entrance.gd").new(self, $Sheet)

@onready var _quit_entrance := preload("res://components/panel_entrance.gd").new(self, $Quit)

func _ready() -> void:
	$Sheet/Close.pressed.connect(hide)
	$Quit.cancelled.connect(hide)
	$Quit.confirmed.connect(exit_requested.emit)
	$Sheet/songs/First.pressed.connect(_pick.bind(0))
	$Sheet/songs/Second.pressed.connect(_pick.bind(1))
	visibility_changed.connect(_restore)

func open(which: String, current: int, motion := true) -> void:
	_origin = get_viewport().gui_get_focus_owner()
	if _origin:
		_origin.release_focus()
	$Sheet.visible = which != "quit"
	$Quit.visible = which == "quit"
	if $Quit.visible:
		active = which
		show()
		$Quit.focus_cancel()
		_quit_entrance.play(motion)
		return
	_show_page(which, current)
	_highlight($Sheet/songs/First, current == 0)
	_highlight($Sheet/songs/Second, current == 1)
	show()
	_entrance.play(motion)

func _show_page(which: String, current: int) -> void:
	active = which
	var content := "songs" if which in ["select", "library"] else which
	for page in ["songs", "editor", "profile"]:
		$Sheet.get_node(page).visible = page == content
	$Sheet/Title.text = TITLES[which]
	if content == "songs":
		$Sheet/songs/Hint.text = {"select":"home.preview_hint",
			"library":"home.edit_hint", "songs":"home.listen"}[which]
		for action in [$Sheet/songs/First/Play, $Sheet/songs/Second/Play]:
			action.texture = preload("res://assets/icons/pencil.svg") if which == "library" else preload("res://assets/icons/play.svg")
	if which == "editor":
		$Sheet/editor/Grid.select(current)
		$Sheet/editor/Song.text = $Sheet/songs/First/Text.text if current == 0 else $Sheet/songs/Second/Text.text

func _restore() -> void:
	if not visible:
		if is_instance_valid(_origin):
			_origin.grab_focus.call_deferred()

func _highlight(button: Button, chosen: bool) -> void:
	button.get_node("Bg").add_theme_stylebox_override("panel", song_selected if chosen else song_idle)

func _pick(index: int) -> void:
	if active == "library":
		_show_page("editor", index)
		_draft_in.play()
		return
	track_selected.emit(index)
	hide()

func _gui_input(event: InputEvent) -> void:
	var panel: Control = $Quit if $Quit.visible else $Sheet
	if event is InputEventMouseButton and event.pressed and not panel.get_global_rect().has_point(event.position):
		hide()
		accept_event()
