extends Control
## Use the first available covers as a continuous, full-width triptych.
var _covers: Array[Texture2D] = [null, null, null]

func add_cover(part: int, art: Texture2D) -> void:
	_covers[part] = art
	show()
	queue_redraw()

func clear() -> void:
	hide()
	_covers.fill(null)

func _draw() -> void:
	var images := _covers.filter(func(art: Texture2D) -> bool: return art != null)
	if images.is_empty():
		return
	var width := size.x / images.size()
	for i in images.size():
		var image: Texture2D = images[i]
		var source := image.get_size()
		var crop := Vector2(width, size.y) / maxf(width / source.x, size.y / source.y)
		var area := Rect2((source - crop) * 0.5, crop)
		var start := roundf(i * width)
		var end := roundf((i + 1) * width)
		draw_texture_rect_region(image, Rect2(start, 0, end - start, size.y), area)
