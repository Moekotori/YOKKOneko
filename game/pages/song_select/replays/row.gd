extends Button

signal watch_requested(path: String)
signal rival_requested(path: String)
const UI := preload("res://pages/song_select/palette.gd")
var _file := ""
var _data: Dictionary

func _ready() -> void:
	%Rival.pressed.connect(func() -> void: rival_requested.emit(_file))
	pressed.connect(func() -> void:
		if not disabled and _file:
			watch_requested.emit(_file)
	)
	draw.connect(_icon)
	mouse_entered.connect(queue_redraw)
	mouse_exited.connect(queue_redraw)
	focus_entered.connect(queue_redraw)
	focus_exited.connect(queue_redraw)

func present(data: Dictionary) -> void:
	_data = data
	_file = data.file
	disabled = data.status != 0
	var title: String = data.title if data.title else data.name
	%Song.text = title
	%Game.text = data.game
	%Rules.text = data.rules
	%Original.visible = data.score >= 0
	if %Original.visible:
		%Score.text = str(data.score)
	var local: int = data.played + Time.get_time_zone_from_system().bias * 60
	%When.text = Time.get_datetime_string_from_unix_time(local, true).left(16)
	%Action.text = ["studio.watch", "replays.missing", "replays.incompatible"][data.status]
	%Rival.visible = not disabled and not data.local
	%Rival.text = "race.selected" if data.get("rival", false) else "race.choose"
	%Rival.modulate = UI.PINK if data.get("rival", false) else Color.WHITE
	%Action.modulate.a = 0.0 if %Rival.visible else 1.0
	%Action.add_theme_color_override("font_color", UI.MUTED if disabled else UI.PINK)
	_translate(data)
	show()
	queue_redraw()

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and not _data.is_empty():
		_translate(_data)

func _translate(data: Dictionary) -> void:
	%Rival.tooltip_text = tr("race.hint")
	var info := PackedStringArray()
	if data.keys:
		info.append("%dK" % data.keys)
	if data.difficulty:
		info.append(data.difficulty)
	if data.mods:
		info.append(data.mods)
	info.append(tr("replays.events") % data.events)
	%Info.text = "   ·   ".join(info)
	if %Original.visible:
		%Combo.text = tr("replays.combo") % data.combo if data.combo >= 0 else ""
	%Player.text = data.player if data.player else (tr("replays.local") if data.local else "—")
	tooltip_text = "%s   %s\n%s\n%s" % [%Song.text, %Info.text, data.name, data.hash]
	if disabled:
		tooltip_text += "\n" + tr("replays.match_hint")

func _icon() -> void:
	var point := Vector2(35, size.y * 0.5)
	var tone := UI.MUTED if disabled else UI.PINK
	draw_circle(point, 19, Color(tone, 0.12))
	UI.icon(self, "file" if disabled else "play", point, 21, tone)
	if has_focus() and not disabled:
		draw_line(Vector2(3, 19), Vector2(3, size.y - 19), tone, 3, true)
