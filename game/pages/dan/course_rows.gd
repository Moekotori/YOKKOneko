extends "res://pages/dan/card_window.gd"

const UI := preload("res://pages/song_select/palette.gd")

func _ready() -> void:
	build(preload("res://pages/dan/course_card.tscn"))

func show_rating(index: int, rating: Dictionary) -> void:
	for item in _cards:
		if item.visible and item.group == index:
			item.show_rating(rating)

func show_window(items: Array, selected: int) -> void:
	for item in _cards:
		if item.visible and (item.row < _first or item.row >= _first + items.size()):
			item.hide()
			item.set_jacket(null)
	for data: Dictionary in items:
		# A row keeps the same button when its neighbours are recycled.
		var item := _cards[data.row % POOL]
		item.configure(data.row, _card(data), data.row == selected, data.art, _motion, false)
		item.show_rating(data.get("rating", {}))
		item.place(Vector2(0, (data.row - _scroll.cursor) * PITCH), HEIGHT, 1.0, false, 0, false, true)
		item.show()

func jacket(index: int, art: Texture2D) -> void:
	for item in _cards:
		if item.visible and item.chart == index:
			item.set_jacket(art)

func _card(data: Dictionary) -> Dictionary:
	var title: String = data.rank if data.series == data.rank else data.series + "  ·  " + data.rank
	var sub := PackedStringArray(["%dK" % data.keys, UI.clock(data.duration / 1000.0)])
	if data.get("msd", false):
		sub.insert(0, "MSD")
	if data.get("average", false):
		sub.insert(0, "AVG")
	if data.required > 1:
		sub.append(tr("dan.progress") % [data.count, data.required])
	elif data.count:
		sub.append(tr("dan.verdict." + data.status))
	elif data.get("songs", 0) > 1:
		sub.append(tr("download.songs") % data.songs)
	var edition: String = data.edition.trim_prefix("%dK " % data.keys).trim_prefix("Dan ~ REFORM ~ ")
	if edition and edition != "Dan ~ %s ~" % data.series and edition != data.series and not edition.contains(data.rank):
		sub.append(edition)
	return {"id": data.get("course", data.index), "index": data.index, "title": title, "artist": "   ·   ".join(sub), "count": 0}
