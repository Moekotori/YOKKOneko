extends Control
## Crop up to three catalog covers into the same slanted silhouette as a single set.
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
	var h := size.y
	var edge := minf(68, h * 0.17)
	for i in images.size():
		var left := size.x * i / images.size()
		var right := size.x * (i + 1) / images.size()
		var shape := PackedVector2Array()
		if i == 0:
			shape.append_array(PackedVector2Array([Vector2(0, h - 7), Vector2(0, 7), Vector2(3, 1.5), Vector2(8, 0)]))
		else:
			shape.append_array(PackedVector2Array([Vector2(left - edge, h), Vector2(left, 0)]))
		shape.append_array(PackedVector2Array([Vector2(right, 0), Vector2(right - edge, h)]))
		if i == 0:
			shape.append_array(PackedVector2Array([Vector2(8, h), Vector2(3, h - 1.5)]))
		var image: Texture2D = images[i]
		var pixels := image.get_size()
		pixels *= maxf((right - left + edge) / pixels.x, h / pixels.y)
		var center := Vector2((left + right - edge) / 2, h / 2)
		var uv := PackedVector2Array()
		for point in shape:
			uv.append((point - center) / pixels + Vector2(0.5, 0.5))
		draw_polygon(shape, PackedColorArray([Color.WHITE]), uv, image)
		if i > 0:
			draw_line(Vector2(left - edge, h), Vector2(left, 0), Color("191823"), 5, true)
