extends RefCounted
## Use the existing focusable buttons so shortcuts, settings and touch actions stay connected.
var columns := 4
var _original: Dictionary = {}
var _logo: TextureRect
var _cursor: Control
var _buttons: Array[Button]
var _layout: Dictionary
var _bar: ColorRect
var _area := Vector2.ZERO
var _inset := Vector2.ZERO

func _init(logo: TextureRect, cursor: Control, buttons: Array[Button], art: Dictionary) -> void:
	_logo = logo
	_cursor = cursor
	_buttons = buttons
	_layout = art.main_layout
	for node in [logo, cursor] + buttons:
		_original[node] = Rect2(node.position, node.size)
	_bar = ColorRect.new()
	_bar.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_bar.color = art.get("accent", Color("1fbbff"))
	_cursor.add_child(_bar)
	for child in _cursor.get_children():
		child.visible = child == _bar
	for button in _buttons:
		button.flat = false
		var caption := button.get_node("Caption") as Control
		_original[caption] = Rect2(caption.position, caption.size)

func refresh() -> void:
	if _area.x > 0:
		arrange(_area, _inset)

func arrange(area: Vector2, inset: Vector2) -> void:
	_area = area
	_inset = inset
	var inner := (area - 2.0 * inset).max(Vector2(100, 160))
	var width := minf(inner.x, maxf(_layout["Layout.MinimumContentWidth"], area.x - 2 * _layout["Layout.HorizontalPadding"]))
	columns = 4 if width >= _layout["Actions.FourColumnBreakpoint"] and width >= 720 else 2
	if columns == 2:
		width = minf(width, maxf(_layout["Layout.MinimumContentWidth"], width - _layout["Actions.TwoColumnMargin"]))
	var gap := minf(_layout["Actions.Gap"], width * 0.08)
	var row_gap := float(_layout["Actions.RowGap"])
	var height := minf(_layout["Actions.ButtonHeight"], inner.y * 0.18)
	var button_size := Vector2((width - gap * (columns - 1)) / columns, height)
	var block := maxf(height, _layout["Actions.SingleRowHeight"]) if columns == 4 else maxf(height * 2 + row_gap, _layout["Actions.WrappedRowHeight"])
	block = minf(block, inner.y * 0.48)
	var space := minf(_layout["Layout.RowGap"], inner.y * 0.15)
	var content_height := maxf(_layout["Layout.MinimumContentHeight"], inner.y)
	var logo_width := minf(width, maxf(_layout["Logo.MinimumWidth"], minf(width - _layout["Logo.HorizontalMargin"], area.x * _layout["Logo.ViewportWidthRatio"])))
	var ratio := clampf(_logo.texture.get_size().aspect(), 0.1, 10.0)
	var logo_height := minf(logo_width / ratio, minf(inner.y - block - space, content_height * 0.46))
	var group := logo_height + block + space
	var origin := (area - Vector2(width, group)) * 0.5
	_logo.size = Vector2(logo_height * ratio, logo_height)
	_logo.pivot_offset = _logo.size * 0.5
	_logo.position = Vector2((area.x - _logo.size.x) * 0.5, origin.y)
	var first := origin.y + logo_height + space
	var rows := 1 if columns == 4 else 2
	var stride := minf(height + row_gap, block - height) if rows == 2 else 0.0
	first += (block - height - stride) * 0.5
	for i in _buttons.size():
		var button := _buttons[i]
		button.size = button_size
		button.position = Vector2(origin.x + (i % columns) * (button_size.x + gap), first + floorf(float(i) / columns) * stride)
		var caption := button.get_node("Caption") as Control
		caption.size = caption.get_combined_minimum_size()
		caption.pivot_offset = Vector2.ZERO
		var zoom := minf(float(_layout["Actions.FontSize"]) / 52.0, minf((button_size.x - 20) / maxf(1, caption.size.x), (height - 10) / maxf(1, caption.size.y)))
		caption.scale = Vector2.ONE * maxf(0.1, zoom)
		caption.position = (button_size - caption.size * caption.scale) * 0.5
	var indicator_height := minf(_layout["Actions.IndicatorHeight"], maxf(2, row_gap - _layout["Actions.IndicatorSpacing"])) if rows == 2 else float(_layout["Actions.IndicatorHeight"])
	_bar.size = Vector2(minf(button_size.x, _layout["Actions.IndicatorWidth"]), indicator_height)
	_bar.position = Vector2((button_size.x - _bar.size.x) * 0.5, button_size.y + _layout["Actions.IndicatorSpacing"])

func restore() -> void:
	_bar.queue_free()
	for child in _cursor.get_children():
		child.visible = child != _bar
	for node in _original:
		node.size = _original[node].size
		node.position = _original[node].position
	_logo.pivot_offset = _logo.size * 0.5
	for button in _buttons:
		button.flat = true
		button.get_node("Caption").pivot_offset = Vector2(0, button.size.y * 0.5)
