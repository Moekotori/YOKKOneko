extends TextureRect
## Cover crop and hover stay inside the card. No scaling of the hit region or type.
var _enter: Tween
var _zoom: Tween
var _active := false

func _ready() -> void:
	resized.connect(_fit)
	_fit()

func _fit() -> void:
	material.set_shader_parameter("extent", size.max(Vector2.ONE))

func fit(footer: float, banner: bool) -> void:
	material.set_shader_parameter("footer", footer)
	material.set_shader_parameter("fit_banner", banner)

func present(art: Texture2D, motion: bool) -> void:
	if _enter:
		_enter.kill()
	texture = art
	visible = texture != null
	modulate.a = 1.0
	if motion and visible:
		_enter = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_enter.tween_property(self, "modulate:a", 1.0, 0.19).from(0.0)

func highlight(active: bool, motion: bool) -> void:
	if _active == active:
		return
	_active = active
	if _zoom:
		_zoom.kill()
	var value := 1.0 if active else 0.0
	if visible and motion:
		_zoom = create_tween().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_zoom.tween_property(material, "shader_parameter/hover", value, 0.23)
	else:
		material.set_shader_parameter("hover", value)
