extends Control
## Reuse song select's artwork cache and its two-layer wallpaper. Only the
## visible page and the selected stage can issue image requests.

signal thumbnail_ready(index: int, art: Texture2D)

const WALL := preload("res://assets/home/blue-signal.png")
const SERIES_ART := [preload("res://assets/home/seaside.png"), preload("res://assets/home/waterfall-cute.png"), WALL]
var _catalog: Node
var _page := PackedInt32Array()
var _focus := -1

## The offline shelf has metadata only. Keep one illustration per series.
static func package_art(pack: Dictionary) -> Texture2D:
	var series: String = pack.get("series", "").trim_prefix("BMS · ")
	if series in ["REFORM", "YOKKO SP"]:
		return SERIES_ART[0]
	return SERIES_ART[series.hash() % SERIES_ART.size()]

func bind(catalog: Node, motion: bool) -> void:
	_catalog = catalog
	_catalog.CoverLoaded.connect(_loaded)
	$Cover.motion = motion

func prepare(rows: Array) -> void:
	_page.clear()
	for row in rows:
		_page.append(row.index)
	_catalog.KeepCovers(_page, _focus)
	for row in rows:
		row.art = _catalog.Cover(row.index, false)

func select(index: int, has_art: bool) -> void:
	if index == _focus:
		return
	_focus = index
	_catalog.KeepCovers(_page, index)
	var art: Texture2D = _catalog.Cover(index, true)
	$Cover.request(index, art, WALL, has_art and art == null, 0.5)

func _loaded(index: int, full: bool, art: Texture2D) -> void:
	if full:
		$Cover.loaded(index, art)
	elif index in _page:
		thumbnail_ready.emit(index, art)

func clear() -> void:
	_page.clear()
	clear_focus()

func clear_focus(illustration: Texture2D = WALL) -> void:
	_focus = -1
	if is_instance_valid(_catalog):
		_catalog.KeepCovers(_page, -1)
	$Cover.request(-1, null, illustration, false, 0.5)

## Stop issuing requests before gameplay takes over the same cache. Leave the
## displayed textures intact until the browser has finished fading.
func release(playing := -1) -> void:
	if is_instance_valid(_catalog):
		_catalog.CoverLoaded.disconnect(_loaded)
		_catalog.KeepCovers(PackedInt32Array(), playing)
	_catalog = null

func _exit_tree() -> void:
	if is_instance_valid(_catalog):
		_catalog.CoverLoaded.disconnect(_loaded)
