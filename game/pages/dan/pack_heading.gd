extends Control
## Package metadata follows the course header without inventing play requirements.
const UI := preload("res://pages/song_select/palette.gd")
const Filter := preload("res://pages/song_select/filter_button.gd")
var _tag := Filter.face(UI.PINK)

func present(pack: Dictionary) -> void:
	var grade := pack.has("stages")
	var series: String = pack.get("series", "").trim_prefix("BMS · ")
	var keys := "%dK    ·    " % pack.keys if pack.keys else ""
	$Edition.text = keys + ("BMS" if grade else series)
	$Name.text = pack.title.trim_prefix("BMS · ")
	if not grade and pack.title.begins_with("Dan ~ " + series + " ~ "):
		$Name.text = series + "  " + pack.title.trim_prefix("Dan ~ " + series + " ~ ")
	$Name.tooltip_text = pack.title
	var font: Font = $Name.get_theme_font("font")
	var width := font.get_string_size($Name.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 68).x
	$Name.add_theme_font_size_override("font_size", clampi(floori(68 * ($Name.size.x - 12) / maxf(1, width)), 32, 68))
	$Format.text = series if grade and series else ("BMS" if grade else "osu!   ·   #%d" % pack.id)
	$Setlist.text = tr("dan.setlist") % pack.total if grade else tr("download.chart_info") + "    /    " + tr("select.pack_charts") % pack.total
	$Summary.text = tr("dan.full") if grade else pack.ranks
	$Info.text = tr("download.songs") % pack.total if grade else tr("download.pack_detail")
	queue_redraw()

func show_info(enabled: bool) -> void:
	$Info.visible = enabled

func coverage(owned: int, total: int, manual := false) -> void:
	$Status.text = tr("common.done") if owned == total else tr("dan.filter_manual" if manual else "dan.filter_direct")
	queue_redraw()
	$Owned.text = tr("dan.pack_owned") % [owned, total]
	var width: float = $Owned.get_theme_font("font").get_string_size($Owned.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 26).x
	$Owned.add_theme_font_size_override("font_size", clampi(floori(26 * 200 / maxf(1, width)), 16, 26))

func _draw() -> void:
	UI.icon(self, "piano", Vector2(66, 129), 26, UI.PINK)
	draw_style_box(_tag, Rect2(60, 251, 216, 49))
	UI.icon(self, "pulse", Vector2(312, 276), 24, UI.PINK)
	UI.icon(self, "note", Vector2(66, 342), 27, UI.PINK)
	var width: float = $Setlist.get_theme_font("font").get_string_size($Setlist.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 24).x
	var start := minf(650, 112 + width)
	var status_width: float = $Status.get_theme_font("font").get_string_size($Status.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 21).x
	var end := 856 - status_width
	if end > start:
		draw_line(Vector2(start, 343), Vector2(end, 343), Color("cbd0ff55"), 1.5, true)
