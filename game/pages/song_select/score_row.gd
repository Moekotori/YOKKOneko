extends Control
## Shared standings for saved scores and matched replay files. A recording never implies a local grade.

const UI := preload("res://pages/song_select/palette.gd")
const Table := preload("res://pages/song_select/score_table.gd")
const MINT := Table.MINT
const PLAYER_X := 116.0
const COMBO_WIDTH := 72.0
const ACCURACY_WIDTH := 90.0
var _row: Dictionary
var _place := 0
var _name := ""
var _recording := false
var _motion := true
var _light: Tween
@onready var _surface: ShaderMaterial = $Surface.material

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		queue_redraw()

func _ready() -> void:
	_surface.set_shader_parameter(&"rect_size", $Surface.size)
	_surface.set_shader_parameter(&"mint", MINT)

func set_avatar(texture: Texture2D) -> void:
	_surface.set_shader_parameter(&"portrait", texture)

func set_player_name(value: String) -> void:
	_name = value
	$Player.text = display_name()

func display_name() -> String:
	if not _recording or _row.local:
		return tr("take.partial") if _row.get("failed", false) else _name
	return _row.player if _row.player else str(_row.name).get_basename()

func playback_path() -> String:
	return path_for(_row)

static func path_for(row: Dictionary) -> String:
	if row.has("file"):
		return row.file
	return "@local:" + row.replay if row.get("replay", "") else ""

func over_play(point: Vector2) -> bool:
	if _recording:
		return point.x >= size.x - 60
	if not _row.get("replay", ""):
		return false
	var x := PLAYER_X + 8 + (21 if _row.best and _place > 0 else 0)
	return Rect2(x - 20, 28, 40, 40).has_point(point)

func present(row: Dictionary, place: int, motion := true) -> void:
	_row = row
	_place = place
	_recording = row.has("file")
	$Player.text = display_name()
	_motion = motion
	if _light:
		_light.kill()
	_surface.set_shader_parameter(&"hover", 0.0)
	_surface.set_shader_parameter(&"guest", _recording and not row.local)
	_surface.set_shader_parameter(&"best", row.best)
	$Player.add_theme_color_override("font_color", MINT if row.best else Color.WHITE)
	var grade: Label = $Grade
	grade.visible = not _recording
	if grade.visible:
		grade.text = row.grade
		grade.self_modulate = UI.RANKS.get(row.grade, UI.LIGHT)
		var px := 28 if row.grade == "SS" else 34
		if grade.get_theme_font_size("font_size") != px:
			grade.add_theme_font_size_override("font_size", px)
	$Mods.text = row.get("mods", "")
	$Mods.visible = not $Mods.text.is_empty()
	show()
	queue_redraw()

func enable_motion(enabled: bool, hovered: bool) -> void:
	_motion = enabled
	if not enabled:
		highlight(hovered)

func highlight(active: bool, pressed := false) -> void:
	if _light:
		_light.kill()
	var target := 1.0 if pressed else 0.70 if active else 0.0
	if _motion and visible:
		_light = create_tween().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
		_light.tween_property(_surface, "shader_parameter/hover", target, 0.05 if pressed else 0.17)
	else:
		_surface.set_shader_parameter(&"hover", target)

func _elapsed(timestamp: int) -> String:
	if timestamp <= 0:
		return "—"
	var elapsed := maxi(0, int(Time.get_unix_time_from_system()) - timestamp)
	if elapsed < 60:
		return tr("select.now")
	for unit in [[31536000, "select.years"], [2592000, "select.months"], [86400, "select.days"], [3600, "select.hours"], [60, "select.minutes"]]:
		if elapsed >= unit[0]:
			return tr(unit[1]) % floori(elapsed / float(unit[0]))
	return ""

func _number(value: int) -> String:
	if value < 0:
		return "—"
	var s := str(value)
	var cut := s.length() - 3
	while cut > 0:
		s = s.insert(cut, ",")
		cut -= 3
	return s

func _digits(font: Font, origin: Vector2, text: String, width: float, px: int,
		tone: Color, align := HORIZONTAL_ALIGNMENT_LEFT) -> void:
	# Keep every digit of a perfect score and long combos, including on scaled viewports.
	var natural := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x
	var scale_x := minf(1.0, width / maxf(natural, 1.0))
	var offset := (width - natural * scale_x) * (0.5 if align == HORIZONTAL_ALIGNMENT_CENTER else 1.0)
	if align != HORIZONTAL_ALIGNMENT_LEFT:
		origin.x += offset
	draw_set_transform(origin, 0, Vector2(scale_x, 1))
	draw_string(font, Vector2.ZERO, text, HORIZONTAL_ALIGNMENT_LEFT, -1, px, tone)
	draw_set_transform(Vector2.ZERO)

func _draw() -> void:
	if _row.is_empty():
		return
	var body := Table.TYPE
	var rank_color := MINT if _row.best else Table.MUTED
	if _place > 0:
		_digits(body, Vector2(6, 39), "#%d" % _place, 48, 17, rank_color, HORIZONTAL_ALIGNMENT_CENTER)
	else:
		UI.icon(self, "trophy" if _row.best else "history", Vector2(30, 32), 21, rank_color)
	if _recording and not _row.local:
		_digits(body, Vector2(62, 39), display_name().left(1).to_upper(), 40, 20, UI.LIGHT, HORIZONTAL_ALIGNMENT_CENTER)
	var x := PLAYER_X
	if _recording and _row.rival:
		UI.icon(self, "check", Vector2(x + 8, 46), 15, MINT)
		x += 21
	if _row.best and _place > 0:
		UI.icon(self, "trophy", Vector2(x + 8, 46), 15, MINT)
		x += 21
	if not str(_row.get("replay", "")).is_empty():
		UI.icon(self, "play", Vector2(x + 8, 46), 16, UI.PINK)
		x += 21
	draw_string(body, Vector2(x, 51), _elapsed(_row.played),
			HORIZONTAL_ALIGNMENT_LEFT, 243 - x, 14, Table.MUTED)

	var combo := "%d×" % _row.combo if _row.combo >= 0 else "—"
	_digits(body, Vector2(Table.COMBO_END - COMBO_WIDTH, 39), combo, COMBO_WIDTH, 18,
			Color("c2c2c8"), HORIZONTAL_ALIGNMENT_RIGHT)
	var accuracy := Vector2(Table.ACCURACY_END - ACCURACY_WIDTH, 39)
	if _recording:
		_digits(body, accuracy, _row.game, ACCURACY_WIDTH, 17, UI.LIGHT, HORIZONTAL_ALIGNMENT_RIGHT)
		UI.icon(self, "play", Vector2(size.x - 30, 32), 22, MINT)
	else:
		_digits(body, accuracy, "%.2f%%" % _row.accuracy, ACCURACY_WIDTH, 18,
				MINT if _row.grade == "SS" else Color("e4e4e8"), HORIZONTAL_ALIGNMENT_RIGHT)
	var mods: Label = $Mods
	_digits(body, Vector2(Table.SCORE_END - mods.size.x, 30 if mods.visible else 40), _number(_row.score),
			mods.size.x, 21, MINT if _row.best else Color.WHITE, HORIZONTAL_ALIGNMENT_RIGHT)
