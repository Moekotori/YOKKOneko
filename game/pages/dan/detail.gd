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
	$Start.tooltip_text = tr($Tracks.action_label()) + "    ·    Enter"
	$Start.accessibility_name = $Start.tooltip_text
	song_selected.emit(slot, _songs[slot])

func selected_song() -> Dictionary:
	return {} if _songs.is_empty() else _songs[$Tracks.song_slot()]

func confirm_practice(slot: int, tween: Tween) -> void:
	$Tracks.confirm_practice(slot, tween)

func show_ratings(ratings: Array) -> void:
	$Tracks.show_ratings(ratings)

func _draw() -> void:
	UI.icon(self, "piano", Vector2(66, 129), 26, UI.PINK)
	draw_style_box(_goal, Rect2(60, 251, 216, 49))
	UI.icon(self, "pulse", Vector2(312, 276), 24, UI.PINK)
	UI.icon(self, "note", Vector2(66, 342), 27, UI.PINK)
	var start: float = $Setlist.position.x + _text_width($Setlist)
	var end: float = $Progress.offset_right - _text_width($Progress)
	if end - start > 54:
		draw_line(Vector2(start + 23, 343), Vector2(end - 23, 343), Color("cbd0ff55"), 1.5, true)

func _text_width(label: Label) -> float:
	return label.get_theme_font("font").get_string_size(label.text, HORIZONTAL_ALIGNMENT_LEFT, -1,
		label.get_theme_font_size("font_size")).x

func present(data: Dictionary, motion: bool, focus := -1) -> void:
	_songs = data.songs
	var edition: String = data.edition.trim_prefix("%dK " % data.keys)
	$Edition.text = "%dK    ·    %s" % [data.keys, edition]
	$Edition.tooltip_text = data.edition
	$Name.text = data.name
	if data.family == "Reform":
		$Name.text = data.series + "  " + data.rank.replace("INTRO-", "Intro ").replace("EXTRA-", "")
		if data.rank.ends_with("th") or data.rank.ends_with("st") or data.rank.ends_with("nd") or data.rank.ends_with("rd"):
			$Name.text += " Dan"
	$Name.tooltip_text = data.name
	var font: Font = $Name.get_theme_font("font")
	var width := font.get_string_size($Name.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 68).x
	$Name.add_theme_font_size_override("font_size", clampi(floori(68 * ($Name.size.x - 12) / maxf(1, width)), 32, 68))
	$Goal.text = "dan.local" if data.family == "Local" else ("dan.each" if data.independent else "dan.target")
	$Target.text = (">" if data.get("strict", false) else "") + String.num(data.target, 2).trim_suffix(".0") + "%"
	if data.get("sequential", false):
		$Goal.text = "dan.bms_gauge"
		$Target.text = "100%"
	$Target.add_theme_font_size_override("font_size", 30 if $Target.text.length() <= 4 else 23)
	$Judge.text = tr("dan.bms_rank") if data.get("sequential", false) else data.judge
	var judge_font: Font = $Judge.get_theme_font("font")
	var judge_width := judge_font.get_string_size($Judge.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 22).x
	$Judge.size.x = minf(260.0 if data.master > 0 else 340.0, judge_width + 8)
	$Master.visible = data.master > 0
	if data.master > 0:
		$Master.offset_left = $Judge.offset_right + 24
		$Master.text = "Master ≥ %s%%" % String.num(data.master, 2)
	$Halo.visible = data.can_halo
	$Halo.set_pressed_no_signal(data.halo)
	$Setlist.text = tr("dan.setlist") % data.songs.size()
	$Progress.text = _progress(data)
	if data.independent:
		$Progress.text += "     /     " + UI.clock(data.duration / 1000.0)
	$Progress.modulate = Color("90ffde") if data.count else UI.LIGHT
	$Progress.tooltip_text = $Progress.text
	queue_redraw()
	$Start.motion = motion
	$Practice.visible = data.independent
	$Practice.motion = motion
	_hint_text = _hint(data)
	if focus < 0 or focus >= _songs.size():
		focus = data.next if data.independent else -1
	$Tracks.populate(data.songs, focus, data.independent, motion, data.duration)
	show_mods(data.mods)
	show()

func _progress(data: Dictionary) -> String:
	if data.get("sequential", false):
		return tr("dan.verdict.Clear") if data.count else tr("dan.bms_continuous")
	if data.independent:
		var value := tr("dan.progress") % [data.count, data.required]
		if data.easy > 0:
			value += "    ·    Easy %d   /   Hard %d" % [data.easy, data.required]
		return value
	return tr("dan.best") % data.best if data.best >= 0 else tr("dan.continuous")

func _hint(data: Dictionary) -> String:
	if data.get("sequential", false):
		return tr("dan.bms_rule")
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
	present(data, motion, $Tracks.selected)

func _play(practice: bool) -> void:
	$Tracks.activate(practice)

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
