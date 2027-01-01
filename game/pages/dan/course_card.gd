extends "res://pages/song_select/song_card.gd"

var _rating: Dictionary

func _ready() -> void:
	super()
	$Rating.draw.connect(_draw_rating)

func show_rating(rating: Dictionary) -> void:
	_rating = rating
	$Rating.queue_redraw()

func _draw_rating() -> void:
	if _rating:
		UI.badge($Rating, Rect2(Vector2.ZERO, $Rating.size), _rating)
