extends Control
## Shared standings for saved scores and matched replay files.

const UI := preload("res://pages/song_select/palette.gd")
const GUEST := preload("res://pages/song_select/neko.svg")
const MINT := Color("78ffd4")
const DARK := Color("172335")
const COMBO_WIDTH := 68.0
const ACCURACY_WIDTH := 83.0
var _row: Dictionary
var _place := 0
var _name := ""
var _recording := false
var _grade := ""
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
	var x := 157.0 if _row.best and _place > 0 else 136.0
	return Rect2(x - 20, 28, 40, 40).has_point(point)

func present(row: Dictionary, place: int, motion := true) -> void:
	_row = row
	_place = place
	_recording = row.has("file")
	_grade = row.get("display_grade", row.get("grade", "—"))
	$Player.text = display_name()
	_motion = motion
	if _light:
		_light.kill()
	_surface.set_shader_parameter(&"hover", 0.0)
	_surface.set_shader_parameter(&"guest", _recording and not row.local)
	_surface.set_shader_parameter(&"grade", UI.RANKS.get(_grade, UI.LIGHT))
	_surface.set_shader_parameter(&"best", row.best)
	$Player.add_theme_color_override("font_color", MINT if row.best else Color.WHITE)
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
	var body := get_theme_font("body", "Song")
	var strong := get_theme_font("strong", "Song")
	var grade := get_theme_font("grade", "Song")
	var rank_color := DARK if _row.best else UI.MUTED
	if _place > 0:
		_digits(strong, Vector2(5, 41), "#%d" % _place, 45, 20, rank_color, HORIZONTAL_ALIGNMENT_CENTER)
	else:
		UI.icon(self, "trophy" if _row.best else "history", Vector2(28, 34), 23, rank_color)
	if _recording and not _row.local:
		if _row.player:
			_digits(strong, Vector2(69, 42), display_name().left(1).to_upper(), 44, 23, UI.LIGHT, HORIZONTAL_ALIGNMENT_CENTER)
		else:
			draw_texture_rect(GUEST, Rect2(74, 20, 34, 28), false)
	var x := 128
	if _recording and _row.rival:
		UI.icon(self, "check", Vector2(x + 8, 47), 16, MINT)
		x += 21
	if _row.best and _place > 0:
		UI.icon(self, "trophy", Vector2(x + 8, 47), 16, MINT)
		x += 21
	if not str(_row.get("replay", "")).is_empty():
		UI.icon(self, "play", Vector2(x + 8, 47), 16, UI.PINK)
		x += 21
	draw_string(body, Vector2(x, 52), _elapsed(_row.played),
			HORIZONTAL_ALIGNMENT_LEFT, 263 - x, 15, UI.MUTED)

	var mods: Label = $Mods
	var accuracy_x := mods.position.x - 12.0 - ACCURACY_WIDTH
	var combo_x := accuracy_x - 10.0 - COMBO_WIDTH
	draw_string(strong, Vector2(combo_x, 24), "COMBO", HORIZONTAL_ALIGNMENT_RIGHT, COMBO_WIDTH, 13, UI.MUTED)
	var combo := "%d×" % _row.combo if _row.combo >= 0 else "—"
	_digits(body, Vector2(combo_x, 50), combo, COMBO_WIDTH, 20, UI.LIGHT, HORIZONTAL_ALIGNMENT_RIGHT)
	var rules: String = _row.get("judgement", "")
	if rules.is_empty():
		rules = tr("select.by_source" if _recording else "select.accuracy")
	_digits(strong, Vector2(accuracy_x, 24), rules, ACCURACY_WIDTH, 13, UI.MUTED, HORIZONTAL_ALIGNMENT_RIGHT)
	if _recording:
		var source: String = "osu" if _row.game == "osu!mania" else _row.game
		_digits(body, Vector2(accuracy_x, 50), source, ACCURACY_WIDTH, 18, UI.LIGHT, HORIZONTAL_ALIGNMENT_RIGHT)
	else:
		_digits(body, Vector2(accuracy_x, 50), "%.2f%%" % _row.accuracy, ACCURACY_WIDTH, 20,
				MINT if _grade == "SS" else Color.WHITE, HORIZONTAL_ALIGNMENT_RIGHT)
	_digits(grade, Vector2(size.x - 48, 42 if _grade == "SS" else 45),
			_grade, 37, 23 if _grade == "SS" else 31, UI.RANKS.get(_grade, UI.LIGHT), HORIZONTAL_ALIGNMENT_CENTER)
	_digits(strong, Vector2(mods.position.x, 34 if mods.visible else 43), _number(_row.score), mods.size.x, 25,
			MINT if _row.best else Color.WHITE, HORIZONTAL_ALIGNMENT_RIGHT)
