extends Control
## Challenge parameters are read-only. The bridge returns a fresh allowed mod
## selection after every toggle and rechecks it before a round starts.

signal play_requested(song: int, practice: bool)
signal mod_requested(code: String)
signal halo_requested(active: bool)
signal song_selected(slot: int, song: Dictionary)

const UI := preload("res://pages/song_select/palette.gd")
const Filter := preload("res://pages/song_select/filter_button.gd")
var _goal := Filter.face(UI.PINK)
var _songs: Array
var _hint_text := ""

func _ready() -> void:
	$Practice.pressed.connect(_play.bind(true))
	$Start.pressed.connect(_play.bind(false))
	$Mods.mod_requested.connect(mod_requested.emit)
	$Halo.toggled.connect(halo_requested.emit)
	$Tracks.chosen.connect(_select_song)
	$Tracks.play_requested.connect(play_requested.emit)

func _select_song(slot: int) -> void:
	song_selected.emit(slot, _songs[slot])

func confirm_practice(slot: int, tween: Tween) -> void:
	$Tracks.confirm_practice(slot, tween)

func _draw() -> void:
	UI.icon(self, "piano", Vector2(67, 213), 27, UI.LIGHT)
	draw_style_box(_goal, Rect2(60, 251, 216, 49))
	UI.icon(self, "pulse", Vector2(313, 276), 24, UI.PINK)
	UI.icon(self, "note", Vector2(66, 367), 25, UI.PINK)

func present(data: Dictionary, motion: bool) -> void:
	_songs = data.songs
	var edition: String = data.edition.trim_prefix("%dK " % data.keys)
	$Edition.text = "%dK     /     %s" % [data.keys, edition]
	$Edition.tooltip_text = data.edition
	$Name.text = data.name
	if data.family == "Reform":
		$Name.text = data.series + "  " + data.rank.replace("INTRO-", "Intro ").replace("EXTRA-", "")
		if data.rank.ends_with("th") or data.rank.ends_with("st") or data.rank.ends_with("nd") or data.rank.ends_with("rd"):
			$Name.text += " Dan"
	$Name.tooltip_text = data.name
	var font: Font = $Name.get_theme_font("font")
	var width := font.get_string_size($Name.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 68).x
	$Name.add_theme_font_size_override("font_size", clampi(floori(68 * 892 / maxf(1, width)), 34, 68))
	$Goal.text = "dan.local" if data.family == "Local" else ("dan.each" if data.independent else "dan.target")
	$Target.text = String.num(data.target, 2).trim_suffix(".0") + "%"
	$Target.add_theme_font_size_override("font_size", 30 if $Target.text.length() <= 4 else 23)
	$Judge.text = data.judge + ("    /    Score V2" if data.sv2 else "")
	var judge_font: Font = $Judge.get_theme_font("font")
	var judge_width := judge_font.get_string_size($Judge.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 22).x
	$Judge.size.x = minf(340.0, judge_width + 8)
	$Master.visible = data.master > 0
	if data.master > 0:
		$Master.offset_left = $Judge.offset_right + 24
		$Master.text = "Master ≥ %s%%" % String.num(data.master, 2)
	$Halo.visible = data.can_halo
	$Halo.set_pressed_no_signal(data.halo)
	$Setlist.text = tr("dan.setlist") % data.songs.size()
	$Progress.text = _progress(data) + "     /     " + UI.clock(data.duration / 1000.0)
	$Progress.modulate = Color("90ffde") if data.count else UI.LIGHT
	$Progress.tooltip_text = $Progress.text
	$Start.motion = motion
	$Start.set_caption("dan.start_song" if data.independent else "dan.start")
	$Start.accessibility_name = $Start.caption
	$Practice.motion = motion
	_hint_text = _hint(data)
	$Tracks.populate(data.songs, data.next, data.independent)
	show_mods(data.mods)
	show()

func _progress(data: Dictionary) -> String:
	if data.independent:
		var value := tr("dan.progress") % [data.count, data.required]
		if data.easy > 0:
			value += "    ·    Easy %d   /   Hard %d" % [data.easy, data.required]
		return value
	return tr("dan.best") % data.best if data.best >= 0 else tr("dan.continuous")

func _hint(data: Dictionary) -> String:
	if not data.ready:
		return tr("dan.prerequisite")
	if data.independent:
		return tr("dan.missing") % data.missing if data.missing else tr("dan.independent")
	if data.expected > data.songs.size():
		return tr("dan.partial")
	return ""

func show_mods(state: Dictionary) -> void:
	if state:
		$Mods.present(state)
		$Hint.text = _hint_text if _hint_text else (tr("dan.excluded") % state.excluded if state.excluded else "")
		$Hint.tooltip_text = $Hint.text

func clear() -> void:
	hide()
	_songs = []
	$Tracks.clear()

func update_variant(data: Dictionary, motion: bool) -> void:
	data.next = $Tracks.selected
	present(data, motion)

func _play(practice: bool) -> void:
	play_requested.emit($Tracks.selected, practice)

func handle(event: InputEventKey) -> bool:
	if get_viewport().gui_get_focus_owner() is LineEdit:
		return false
	if event.keycode in [KEY_LEFT, KEY_RIGHT]:
		$Tracks.move(1 if event.keycode == KEY_RIGHT else -1)
	elif event.keycode in [KEY_ENTER, KEY_KP_ENTER] and not event.echo:
		_play(event.shift_pressed)
	else:
		return false
	return true
