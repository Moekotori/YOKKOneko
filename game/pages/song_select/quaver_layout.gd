extends RefCounted
## Keep one coordinate space for the virtualized song and difficulty lists.
var _details: Control
var _summary: Control
var _carousel: Control
var _bars: Control
var _panel: Panel
var _saved: Dictionary = {}

func _init(surface: Control, details: Control, summary: Control, carousel: Control, bars: Control) -> void:
	_details = details
	_summary = summary
	_carousel = carousel
	_bars = bars
	_panel = Panel.new()
	_panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	surface.add_child(_panel)
	surface.move_child(_panel, 0)
	_panel.hide()
	for node: Control in [details, summary, carousel]:
		_saved[node] = Vector4(node.offset_left, node.offset_top, node.offset_right, node.offset_bottom)

func apply(area: Vector2, art: Dictionary) -> void:
	var cfg: Dictionary = art.get("selection_layout", {})
	if cfg.is_empty():
		if not _panel.visible:
			return
		_panel.hide()
		for node: Control in _saved:
			var offsets: Vector4 = _saved[node]
			node.offset_left = offsets.x
			node.offset_top = offsets.y
			node.offset_right = offsets.z
			node.offset_bottom = offsets.w
			node.scale = Vector2.ONE
		_summary.layout_x = _summary.position.x
		_carousel.clip_contents = false
		_bars.place_filter(Rect2(), 22)
		return
	if area.x <= 0 or area.y <= 0:
		return
	var x := minf(area.x * 0.15, cfg["Layout.HorizontalPadding"])
	var y := 71.0 + minf(area.y * 0.14, cfg["Layout.VerticalPadding"])
	var h := maxf(160.0, area.y - y - 90.0 - minf(area.y * 0.1, cfg["Layout.FooterGap"]))
	var gap := minf(area.x * 0.12, cfg["Layout.ContentGap"])
	var fraction := clampf(float(cfg["Layout.LeftPanelWidth"]) / (cfg["Layout.LeftPanelWidth"] + cfg["Layout.RightPanelWidth"]), 0.28, 0.58)
	var left := (area.x - x * 2 - gap) * fraction
	var right := area.x - 2 * x - gap - left
	_panel.position = Vector2(x, y)
	_panel.size = Vector2(left, h)
	_panel.show()
	var style := StyleBoxFlat.new()
	style.bg_color = art.panel_fill
	style.set_corner_radius_all(8)
	_panel.add_theme_stylebox_override("panel", style)
	var padding := minf(minf(left, h) * 0.1, cfg["LeftPanel.Padding"])
	for node: Control in [_details, _summary]:
		var zoom := minf((left - padding * 2) / node.size.x, (h - padding * 2) / node.size.y)
		node.scale = Vector2.ONE * zoom
		node.position = _panel.position + Vector2((left - node.size.x * zoom) / 2, padding)
	_summary.layout_x = _summary.position.x
	var filter_height := minf(h * 0.22, cfg["Filter.Height"])
	var list_top := filter_height + minf(h * 0.12, cfg["Layout.FilterListGap"])
	_bars.place_filter(Rect2(x + left + gap, y, right, filter_height), int(cfg["Filter.SearchFontSize"]))
	var scale_factor := right / 940.0
	_carousel.offset_right = _carousel.offset_left + 940
	_carousel.offset_bottom = _carousel.offset_top + (h - list_top) / scale_factor - area.y
	_carousel.scale = Vector2.ONE * scale_factor
	_carousel.position = Vector2(x + left + gap, y + list_top)
	_carousel.clip_contents = true
