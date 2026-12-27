extends BaseButton

signal challenge_requested

const UI := preload("res://pages/song_select/palette.gd")
var _body := UI.panel(Color("171931e6"), 10)
var _number := UI.panel(Color("424669"), 9)
var _selected := false
var _density := PackedByteArray()

func _ready() -> void:
	_body.skew = Vector2(0.22, 0)
	_number.skew = _body.skew
	mouse_entered.connect(_hover.bind(true))
	mouse_exited.connect(_hover.bind(false))
	button_down.connect(queue_redraw)
	button_up.connect(queue_redraw)
	$Challenge.pressed.connect(challenge_requested.emit)

func _hover(inside: bool) -> void:
	$Number.visible = not inside
	queue_redraw()

func present(song: Dictionary, independent: bool, show_challenge: bool) -> void:
	scale = Vector2.ONE
	self_modulate = Color.WHITE
	$Number.visible = true
	$Challenge.visible = show_challenge
	$Title.offset_right = -275 if show_challenge else -207
	$Info.offset_right = $Title.offset_right
	$Number.text = "%02d" % song.number
	$Title.text = song.title if song.title else tr("dan.untitled") % song.number
	var font: Font = $Title.get_theme_font("font")
	var width := font.get_string_size($Title.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 27).x
	var available := 427 if show_challenge else 495
	$Title.add_theme_font_size_override("font_size", clampi(floori(27 * available / maxf(width, 1)), 20, 27))
	$Info.text = (song.skill + "    ·    " if song.skill else "") + tr("dan.notes") % song.notes
	$Time.modulate = Color("8dffe0") if song.best >= 0 else UI.LIGHT
	var end := UI.clock(song.end / 1000.0)
	if independent:
		$Time.text = ("%.2f%%  ·  " % song.best if song.best >= 0 else "") + end
	else:
		$Time.text = UI.clock(song.start / 1000.0) + "   –   " + end
	var bins: PackedByteArray = song.density
	var per_ms := bins.size() / maxf(1, song.duration)
	_density = bins.slice(floori(song.start * per_ms), ceili(song.end * per_ms))
	tooltip_text = tr("dan.practice") + "   ·   " + $Title.text
	accessibility_name = tooltip_text
	$Challenge.accessibility_name = tr("dan.start_song") + "   ·   " + $Title.text
	show()

func highlight(current: bool) -> void:
	_selected = current
	$Number.add_theme_color_override("font_color", UI.INK if current else UI.LIGHT)
	queue_redraw()

func confirm(tween: Tween) -> void:
	pivot_offset = size * 0.5
	scale = Vector2.ONE * 0.976
	self_modulate = Color(1.48, 1.24, 1.36)
	tween.tween_property(self, "scale", Vector2.ONE, 0.13).set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
	tween.tween_property(self, "self_modulate", Color.WHITE, 0.15)

func _draw() -> void:
	_body.bg_color = Color("393047ef") if _selected else Color("171931e5")
	if is_pressed():
		_body.bg_color = _body.bg_color.lerp(UI.PINK, 0.28)
	elif is_hovered():
		_body.bg_color = _body.bg_color.lightened(0.08)
	_number.bg_color = UI.PINK if _selected else Color("3a3e5bed")
	draw_style_box(_body, Rect2(13, 1, size.x - 26, size.y - 2))
	draw_style_box(_number, Rect2(13, 1, 70, size.y - 2))
	if not $Number.visible:
		UI.icon(self, "play", Vector2(50, size.y * 0.5), 31, UI.INK if _selected else UI.PINK)
	if _density.is_empty():
		return
	var ink := UI.PINK if _selected else Color("959dca")
	var count := mini(_density.size(), 35)
	for i in count:
		var ratio := _density[floori(i * float(_density.size()) / count)] / 100.0
		var height := maxf(2, roundf(32.0 * ratio))
		var step := 137.0 / count
		draw_rect(Rect2(size.x - 184 + i * step, 35 - height * 0.5, minf(4, step - 1.5), height), ink)
