extends HBoxContainer
## Credit is a mapper for chart sets and a curator for packs.
var _compact := false
var _prefix := ""

func fit(compact: bool, pixels: int) -> void:
	_compact = compact
	for label: Label in get_children():
		label.add_theme_font_size_override("font_size", pixels)
	_layout()

func present(data: Dictionary) -> void:
	var byline: bool = data.game in ["OsuMania", "Quaver"] and not data.maps.is_empty()
	var pack := not str(data.get("tag", "")).is_empty()
	$Credit.text = data.credit if pack or not data.maps.is_empty() else ""
	$Prefix.visible = (byline or pack) and not $Credit.text.is_empty()
	_prefix = "download.curated" if pack else "download.mapper"
	_layout()

func _layout() -> void:
	visible = not _compact and not $Credit.text.is_empty()

func translate_description() -> String:
	$Prefix.text = (tr(_prefix) % "").strip_edges() if $Prefix.visible else ""
	return "  ".join([$Prefix.text, $Credit.text]).strip_edges()
