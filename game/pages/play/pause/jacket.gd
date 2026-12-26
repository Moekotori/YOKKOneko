extends Control
## The labels and playhead stay on the original chart timeline in practice mode.

const UI := preload("res://pages/song_select/palette.gd")
const NEKO := preload("res://pages/song_select/neko.svg")
const TITLE_PX := 84
var _ratio := 0.0

func present(snapshot: Dictionary) -> void:
	_fit_title(snapshot.title)
	$Artist.text = snapshot.artist
	if snapshot.watch and snapshot.player:
		$Artist.text += "   ·   " + tr("play.replay") % snapshot.player
	$Artist.tooltip_text = $Artist.text
	$Keys.text = snapshot.get("layout", "%dK" % snapshot.keys)
	$Keys.size.x = maxf(36.0, $Keys.get_minimum_size().x)
	$Difficulty.position.x = $Keys.get_rect().end.x + 36.0
	$Difficulty.size.x = size.x - $Difficulty.position.x
	$Difficulty.text = snapshot.version
	$Difficulty.tooltip_text = snapshot.version
	var end := maxf(0, snapshot.end)
	var elapsed := clampf(snapshot.at, 0, end)
	_ratio = elapsed / maxf(1, end)
	$Times/Elapsed.text = UI.clock(elapsed / 1000.0)
	$Times/End.text = UI.clock(end / 1000.0)
	queue_redraw()

func _fit_title(title: String) -> void:
	$Title.text = title
	$Title.tooltip_text = title
	var font: Font = $Title.get_theme_font("font")
	var width := font.get_string_size(title, HORIZONTAL_ALIGNMENT_LEFT, -1, TITLE_PX).x
	var fit := floori(TITLE_PX * ($Title.size.x - 16) / maxf(width, 1))
	var wrap := fit < 48
	var px := clampi(fit * 2, 38, 46) if wrap else mini(fit, TITLE_PX)
	$Title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART if wrap else TextServer.AUTOWRAP_OFF
	$Title.add_theme_font_size_override("font_size", px)
	$Artist.position.y = 160 if wrap else 148
	$Keys.position.y = -12 if wrap else 0
	$Difficulty.position.y = $Keys.position.y

func _draw() -> void:
	var meta: Rect2 = $Keys.get_rect()
	UI.icon(self, "piano", Vector2(16, meta.get_center().y), 34, UI.PINK)
	var separator := Vector2(meta.end.x + 18, meta.get_center().y)
	draw_line(separator - Vector2(-3,10), separator + Vector2(-3,10), Color("ffffff80"), 2, true)
	var start := Vector2(0, $Times.get_rect().get_center().y)
	var finish := Vector2(size.x - $Times.get_combined_minimum_size().x - 40, start.y)
	var head := start.lerp(finish, _ratio)
	draw_line(start, finish, Color("ffffff4a"), 5, true)
	if _ratio > 0.0:
		draw_line(start, head, UI.PINK, 5, true)
	draw_texture_rect(NEKO, Rect2(head - Vector2(20, 19), Vector2(40, 34)), false)
