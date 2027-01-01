extends RefCounted

const Difficulty := preload("res://themes/difficulty_colors.gd")
const Badge := preload("res://components/difficulty/badge.gd")
const SHEET := preload("res://pages/song_select/icons.svg")
const FACETS := preload("res://pages/song_select/facets.svg")
const JERSEY := preload("res://pages/play/pause/jersey.svg")
const ICONS := ["skip", "forward", "pen", "all", "expand", "shrink", "library", "heart", "history", "volume", "mute", "gear", "play", "pause", "clock", "pulse", "note", "hold", "trophy", "chart", "search", "sort", "down", "back", "sliders", "shuffle", "speed", "piano", "star", "like", "folder", "file", "spark", "x", "check", "up", "prev", "disc", "box", "plus"]
const PINK := Color("ff82aa")
const INK := Color("20162e")
const LIGHT := Color("e0e2f3")
const MUTED := Color("afb4cf")
const RANKS := {"SS": Color("fff3ab"), "S": Color("ffda72"), "A": Color("77efcb"), "B": Color("89ceff"), "C": Color("cda5ff"), "D": Color("fc8a95")}

static func icon(node: CanvasItem, name: String, center: Vector2, width: float, color := Color.WHITE) -> void:
	if name == "skin":
		node.draw_texture_rect(JERSEY, Rect2(center - Vector2.ONE * width / 2, Vector2.ONE * width), false, color)
		return
	if name in ["stack", "archive", "album", "download", "external"]:
		var s := width / 24.0
		node.draw_set_transform(center, 0, Vector2(s, s))
		if name == "download":
			node.draw_line(Vector2(0,-10), Vector2(0,4), color, 2.2, true)
			node.draw_polyline(PackedVector2Array([Vector2(-6,-2),Vector2(0,4),Vector2(6,-2)]), color, 2.2, true)
			node.draw_polyline(PackedVector2Array([Vector2(-9,3),Vector2(-9,9),Vector2(9,9),Vector2(9,3)]), color, 2.2, true)
		elif name == "external":
			node.draw_polyline(PackedVector2Array([Vector2(0,-8),Vector2(8,-8),Vector2(8,0)]), color, 2.0, true)
			node.draw_line(Vector2(-2,2), Vector2(8,-8), color, 2.0, true)
			node.draw_polyline(PackedVector2Array([Vector2(-3,-7),Vector2(-8,-7),Vector2(-8,8),Vector2(7,8),Vector2(7,3)]), color, 2.0, true)
		elif name == "archive":
			node.draw_polyline(PackedVector2Array([Vector2(-9,-4),Vector2(-8,8),Vector2(8,8),Vector2(9,-4)]), color, 2.0, true)
			node.draw_rect(Rect2(-10, -9, 20, 5), color, false, 2.0, true)
			node.draw_line(Vector2(-3,0), Vector2(3,0), color, 2.0, true)
		elif name == "album":
			node.draw_line(Vector2(-9, -9), Vector2(-9, 9), color, 2.0, true)
			node.draw_rect(Rect2(-5,-9,14,18), color, false, 2.0, true)
			node.draw_circle(Vector2(2,-2), 3.0, color, false, 1.7, true)
		else:
			for y in [0, 5, 10]:
				var line := PackedVector2Array([Vector2(-10, y-4), Vector2(0, y+1), Vector2(10, y-4)])
				if y == 0:
					line.append_array(PackedVector2Array([Vector2(0,-9), Vector2(-10,-4)]))
				node.draw_polyline(line, color, 2.0, true)
		node.draw_set_transform(Vector2.ZERO)
		return
	var index := ICONS.find(name)
	if index < 0:
		return
	var source := Rect2(index % 8 * 72, floori(index / 8.0) * 72, 72, 72)
	node.draw_texture_rect_region(SHEET, Rect2(center - Vector2.ONE * width / 2, Vector2.ONE * width), source, color)

static func panel(color: Color, radius: int, border := Color.TRANSPARENT, thickness := 1, shadow := Color.TRANSPARENT, spread := 0) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = color
	box.set_corner_radius_all(radius)
	if border.a > 0:
		box.set_border_width_all(thickness)
		box.border_color = border
	box.shadow_color = shadow
	box.shadow_size = spread
	return box

static func difficulty_mark(node: CanvasItem, stars: float, center: Vector2, half: float, width: float) -> void:
	var axis := Vector2(-0.27, 1.0) * half
	var tone := Difficulty.fill(stars)
	var rim := Difficulty.rim(stars, 0.68)
	if rim.a > 0:
		_capsule(node, center - axis, center + axis, rim, width + 1.6)
	_capsule(node, center - axis, center + axis, tone, width)

static func _capsule(node: CanvasItem, a: Vector2, b: Vector2, tone: Color, width: float) -> void:
	node.draw_line(a, b, tone, width, true)
	node.draw_circle(a, width / 2, tone, true, -1, true)
	node.draw_circle(b, width / 2, tone, true, -1, true)

static func color_level(data: Dictionary) -> float:
	return data.level / Difficulty.MSD_PER_STAR if data.unit == "msd" else data.level

static func score_rating(data: Dictionary) -> Dictionary:
	return {"level": data.get("stars", 0.0), "unit": data.get("unit", "star")}

static func rating_text(data: Dictionary) -> String:
	return "%.2f" % data.level if data.unit in ["star", "msd"] else ("…" if data.unit == "pending" else "—")

static func badge(node: Control, rect: Rect2, data: Dictionary, selected := true) -> void:
	Badge.paint(node, rect, color_level(data), rating_text(data), selected)

# Rate presets and chart OD can still have a second decimal digit.
static func adjustment_value(value: float) -> String:
	if not is_equal_approx(value, snappedf(value, 0.01)):
		return String.num(value, 4)
	return "%.1f" % value if is_equal_approx(value, snappedf(value, 0.1)) else "%.2f" % value

static func clock(seconds: float) -> String:
	var total := maxi(0, floori(seconds))
	return "%d:%02d" % [floori(total / 60.0), total % 60]

static func clock_ms(ms: int) -> String:
	return "%s%s.%03d" % ["−" if ms < 0 else "", clock(absi(ms) / 1000.0), absi(ms) % 1000]

static func rank(node: Control, grade: String, center: Vector2, px: int) -> void:
	if grade.is_empty():
		return
	var font := node.get_theme_font("grade", "Song")
	var color: Color = RANKS.get(grade, LIGHT)
	var n := px if grade.length() == 1 else roundi(px * 0.76)
	var origin := center + Vector2(-40, n * 0.35)
	node.draw_string(font, origin + Vector2(0, 3), grade, HORIZONTAL_ALIGNMENT_CENTER, 80, n, Color("100d2099"))
	node.draw_string(font, origin, grade, HORIZONTAL_ALIGNMENT_CENTER, 80, n, color)
