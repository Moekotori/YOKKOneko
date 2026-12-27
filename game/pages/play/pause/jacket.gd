extends Control
## One frozen credit block. Give long artist and difficulty names the remaining width.

const TITLE_PX := 64
var _fitted_width := 0.0

func _ready() -> void:
	resized.connect(_on_resized)

func _on_resized() -> void:
	# The dock may first receive its width after the snapshot is presented.
	if size.x != _fitted_width:
		_fit_credits()

func present(snapshot: Dictionary) -> void:
	$Title.text = snapshot.title
	$Title.tooltip_text = snapshot.title
	var artist: String = snapshot.artist
	if snapshot.watch and snapshot.get("player", ""):
		$Credits/Artist.display("%s%s · %s", [artist + "   ·   " if artist else "", &"play.replay", snapshot.player])
	elif snapshot.get("automatic", false):
		$Credits/Artist.display("%s%s", [artist + "   ·   " if artist else "", &"mods.CN" if snapshot.get("cinema", false) else &"mods.AD"])
	else:
		$Credits/Artist.display(artist)
	$Credits/Keys.text = snapshot.get("layout", "%dK" % snapshot.keys)
	$Credits/Difficulty.text = snapshot.version
	$Credits/Difficulty.tooltip_text = snapshot.version
	_fit_credits()
	$Timeline.present(snapshot)
	$Performance/Accuracy/Value.text = "%.2f%%" % snapshot.accuracy if snapshot.has("accuracy") else "—"
	$Performance/Combo/Value.text = "%d×" % snapshot.get("combo", 0)
	$Performance/Misses/Value.text = str(snapshot.get("miss", 0))
	$Performance/Pauses.visible = not snapshot.watch
	$Performance/Pauses/Value.text = str(snapshot.get("pauses", 0))
	$Performance/Retries.visible = not snapshot.watch
	$Performance/Retries/Value.text = str(snapshot.get("retries", 0))

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready():
		_fit_credits.call_deferred()

func _fit_credits() -> void:
	if size.x <= 0:
		return
	_fitted_width = size.x
	_fit_title($Title.text)
	var artist: Label = $Credits/Artist
	var difficulty: Label = $Credits/Difficulty
	artist.visible = not artist.text.is_empty()
	$Credits/Divider.visible = artist.visible
	var room: float = size.x - $Credits/Keys.get_minimum_size().x - (62 if artist.visible else 15)
	var artist_width := _width(artist)
	var difficulty_width := _width(difficulty)
	var first := minf(artist_width, maxf(room * 0.48, room - difficulty_width))
	artist.custom_minimum_size.x = first
	difficulty.custom_minimum_size.x = minf(difficulty_width, room - first)

func _width(label: Label) -> float:
	return ceilf(label.get_theme_font("font").get_string_size(label.text,
		HORIZONTAL_ALIGNMENT_LEFT, -1, label.get_theme_font_size("font_size")).x) + 2

func _fit_title(title: String) -> void:
	var font: Font = $Title.get_theme_font("font")
	var width := font.get_string_size(title, HORIZONTAL_ALIGNMENT_LEFT, -1, TITLE_PX).x
	var fit := floori(TITLE_PX * (size.x - 10) / maxf(width, 1))
	var wrap := fit < 36
	var px := clampi(fit * 2, 34, 44) if wrap else mini(fit, TITLE_PX)
	if wrap:
		# A word may move in full to the next line even when the summed
		# glyph widths fit. Measure with the label's actual word wrapping.
		var flags := TextServer.BREAK_MANDATORY | TextServer.BREAK_WORD_BOUND | TextServer.BREAK_ADAPTIVE
		while px > 34 and font.get_multiline_string_size(title, HORIZONTAL_ALIGNMENT_RIGHT,
				size.x, px, -1, flags).y > 2 * font.get_height(px) + 1:
			px -= 2
	$Title.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART if wrap else TextServer.AUTOWRAP_OFF
	$Title.add_theme_font_size_override("font_size", px)
