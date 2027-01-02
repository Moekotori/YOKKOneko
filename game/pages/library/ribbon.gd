extends Control
## Faceted blue spine on the selected sleeve.
const TYPE := preload("res://pages/song_select/bar_type.tres")

func _draw() -> void:
	var w := size.x
	var h := size.y
	var stops := PackedFloat32Array([0, .22, .38, .63, .74, .92, 1])
	var inks := ["08b3f4","15d9fa","038ef5","2cdbff","0a93fb","005fec","0049d1"]
	for i in stops.size() - 1:
		var y := h * stops[i]
		var end := h * stops[i+1]
		var c := Color(inks[i])
		var d := Color(inks[i+1])
		draw_polygon(PackedVector2Array([Vector2(0,y),Vector2(w,y),Vector2(w,end),Vector2(0,end)]),
			PackedColorArray([c,c,d,d]))
		var x := w if i % 2 else 0.0
		draw_colored_polygon(PackedVector2Array([Vector2(x,y), Vector2(w-x,end), Vector2(x,end)]), Color("ffffff23"))
	for i in 5:
		draw_circle(Vector2(w*.5 + (i-2)*10, 36), 2, Color.WHITE)
	draw_set_transform(Vector2(w*.5-7,h*.13), PI*.5)
	draw_string(TYPE, Vector2.ZERO, "L I B R A R Y", HORIZONTAL_ALIGNMENT_LEFT, -1, 18)
	draw_set_transform(Vector2.ZERO)
	draw_arc(Vector2(w*.5,h*.54), w*.82, 0, TAU, 80, Color("ffffff94"), 9, true)
	draw_line(Vector2(-4,h*.54), Vector2(w+4,h*.54-w*1.47), Color("ffffff94"),9,true)
	for i in 19:
		draw_rect(Rect2(15,h-40-i*4,w-30,1+(i*7%3)),Color("ffffff98"))
