extends RefCounted
## Keep the native popup's input, scrolling and accessibility. Place its rows
## outside the button so releasing the opening click cannot pick an item.

const THEME := preload("res://components/dropdown/menu.tres")
const GAP := 2
const EDGE := 10
const MAX_HEIGHT := 616
const MAX_WIDTH := 1000

static func attach(button: Button, popup: PopupMenu, above := false, right := false) -> void:
	popup.theme = THEME
	popup.about_to_popup.connect(_limit.bind(button, popup))
	popup.visibility_changed.connect(_place.bind(button, popup, above, right))

static func _limit(button: Button, popup: PopupMenu) -> void:
	# PopupMenu locks in a minimum size as it opens. Bound both axes first.
	var rect := button.get_global_transform_with_canvas() * Rect2(Vector2.ZERO, button.size)
	var bounds := button.get_viewport_rect().grow(-EDGE)
	var space := maxf(rect.position.y - bounds.position.y, bounds.end.y - rect.end.y)
	popup.max_size = Vector2i(clampi(floori(bounds.size.x), 1, MAX_WIDTH),
			clampi(floori(space) - GAP, 1, MAX_HEIGHT))

static func _place(button: Button, popup: PopupMenu, above: bool, right: bool) -> void:
	if not popup.visible or not popup.is_embedded():
		return
	var rect := button.get_global_transform_with_canvas() * Rect2(Vector2.ZERO, button.size)
	var bounds := button.get_viewport_rect().grow(-EDGE)
	var top := floori(rect.position.y) - GAP
	var bottom := ceili(rect.end.y) + GAP
	var up := top - ceili(bounds.position.y)
	var down := floori(bounds.end.y) - bottom
	var open_up := up >= popup.size.y and (above or down < popup.size.y)
	# Embedded windows include the shadow in their bounds.
	var panel := popup.get_theme_stylebox("panel") as StyleBoxFlat
	var inset := panel.shadow_size
	popup.size.x = maxi(popup.size.x, ceili(rect.size.x) + inset * 2)
	var left := rect.end.x - popup.size.x + inset if right else rect.position.x - inset
	var x := clampf(left, bounds.position.x, maxf(bounds.position.x, bounds.end.x - popup.size.x))
	popup.position = Vector2i(roundi(x), top - popup.size.y if open_up else bottom)
