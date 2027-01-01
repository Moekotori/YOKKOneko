extends BaseButton

signal challenge_requested

const UI := preload("res://pages/song_select/palette.gd")
var _body := UI.panel(Color("171931e6"), 13, Color("c4caff31"))
var _number := UI.panel(Color("424669"), 12)
var _selected := false
var _has_best := false
var _density := PackedByteArray()
var _rating: Dictionary
var _info := ""
var double_click := false

func _ready() -> void:
	_body.skew = Vector2(0.22, 0)
	_number.skew = _body.skew
	mouse_entered.connect(queue_redraw)
	mouse_exited.connect(queue_redraw)
	button_down.connect(queue_redraw)
	button_up.connect(queue_redraw)
	$Challenge.pressed.connect(challenge_requested.emit)
	$Challenge.active_color = Color("d63471")

func _gui_input(event: InputEvent) -> void:
	# Only commit a double click on a completed button release, never on press.
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed:
		double_click = event.double_click

func present(song: Dictionary, independent: bool, show_challenge: bool) -> void:
	scale = Vector2.ONE
	self_modulate = Color.WHITE
	double_click = false
	$Challenge.visible = show_challenge
	$Title.offset_right = -275 if show_challenge else -207
	$Info.offset_right = $Title.offset_right
	$Number.text = "%02d" % song.number
	$Title.text = song.title if song.title else tr("dan.untitled") % song.number
	var font: Font = $Title.get_theme_font("font")
	var width := font.get_string_size($Title.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 27).x
	var available := 427 if show_challenge else 495
	$Title.add_theme_font_size_override("font_size", clampi(floori(27 * available / maxf(width, 1)), 20, 27))
	_info = (song.skill + "    ·    " if song.skill else "") + tr("dan.notes") % song.notes
	_has_best = song.best >= 0
	var end := UI.clock(song.end / 1000.0)
	if independent or song.get("separate", false):
		$Time.text = ("%.2f%%  ·  " % song.best if song.best >= 0 else "") + end
	else:
		$Time.text = UI.clock(song.start / 1000.0) + "   –   " + end
	var bins: PackedByteArray = song.density
	var per_ms := bins.size() / maxf(1, song.duration)
	_density = bins.slice(floori(song.start * per_ms), ceili(song.end * per_ms))
	show_rating({})
	$Challenge.accessibility_name = tr("dan.start_song") + "   ·   " + $Title.text
	show()

func show_rating(rating: Dictionary) -> void:
	_rating = rating if rating else {"level": 0.0, "unit": "pending"}
	$Info.text = ("MSD    ·    " if _rating.unit == "msd" else "") + _info
	tooltip_text = $Title.text
	if _rating.unit in ["star", "msd"]:
		tooltip_text += "   ·   %s %s" % [_rating.star_system, UI.rating_text(_rating)]
	tooltip_text += "\n" + tr("dan.track_hint")
	accessibility_name = tooltip_text
	queue_redraw()

func highlight(current: bool) -> void:
	_selected = current
	$Number.add_theme_color_override("font_color", UI.INK if current else UI.LIGHT)
	$Title.add_theme_color_override("font_color", UI.INK if current else Color.WHITE)
	$Info.add_theme_color_override("font_color", Color("765269") if current else Color("bfc6e4"))
	var time_color := Color("765269") if current else UI.LIGHT
	if _has_best:
		time_color = Color("11765e") if current else Color("8dffe0")
	$Time.add_theme_color_override("font_color", time_color)
	$Challenge.active = current
	queue_redraw()

func confirm(tween: Tween) -> void:
	pivot_offset = size * 0.5
	scale = Vector2.ONE * 0.976
	self_modulate = Color(1.48, 1.24, 1.36)
	tween.tween_property(self, "scale", Vector2.ONE, 0.13).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tween.tween_property(self, "self_modulate", Color.WHITE, 0.15)

func _draw() -> void:
	_body.bg_color = Color("fff4f9") if _selected else Color("191b36ee")
	_body.border_color = Color("ffc9de") if _selected else Color("c4caff31")
	if is_pressed():
		_body.bg_color = _body.bg_color.lerp(UI.PINK, 0.28)
	elif is_hovered():
		_body.bg_color = _body.bg_color.lerp(UI.PINK, 0.1)
	_number.bg_color = UI.PINK if _selected else Color("373b5d")
	draw_style_box(_body, Rect2(13, 1, size.x - 26, size.y - 2))
	draw_style_box(_number, Rect2(13, 1, 70, size.y - 2))
	if _rating:
		UI.badge(self, Rect2(104, 56, 92, 33), _rating)
	if _density.is_empty():
		return
	var ink := Color("ec5189") if _selected else Color("a3acd6")
	var count := mini(_density.size(), 27)
	var step := 137.0 / count
	for i in count:
		var ratio := _density[floori(i * float(_density.size()) / count)] / 100.0
		var height := maxf(2, roundf(28.0 * ratio))
		var x := size.x - 184 + (i + 0.5) * step
		draw_line(Vector2(x, 35 - height * 0.5), Vector2(x, 35 + height * 0.5), ink, 2.2, true)
