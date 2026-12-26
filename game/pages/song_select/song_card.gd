extends BaseButton

const UI := preload("res://pages/song_select/palette.gd")
var row := -1
var chart := -1
var group := -1
var folded := false
var _kind := 0
var _layout: Dictionary
var _count := 0
var _tail_x := 765.0
var _accent := UI.PINK
var _emphasis: Tween
var _roll := 0.0:
	set(value):
		_roll = value
		_surface.set_shader_parameter("hover", value)
		$Title.position.x = 83 + value * 7
		$Artist.position.x = 85 + value * 7
		$Stripe.queue_redraw()
var _chip := UI.panel(Color("16172dde"), 19, Color("ffffff3e"))
var _sheet := UI.panel(Color("302945"), 19, Color("ffffff2b"))
var _active := false
var _motion := true
var _levels := PackedFloat32Array()
var _od_keys := PackedInt32Array()
var _move: Tween
var _light: Tween
var _shine: Tween
var _phase := 0.0
var _shadow := UI.panel(Color.TRANSPARENT, 23, Color.TRANSPARENT, 0, Color("06061873"), 14)
var _aura := UI.panel(Color.TRANSPARENT, 23, Color.TRANSPARENT, 0, Color("ff578b56"), 19)
@onready var _surface: ShaderMaterial = $Jacket.material

func _ready() -> void:
	mouse_entered.connect(_hover.bind(1.0))
	mouse_exited.connect(_hover.bind(0.0))
	$Stripe.draw.connect(_draw_stripe)
	resized.connect(_resize)
	_resize()

func _resize() -> void:
	_surface.set_shader_parameter("rect_size", size)

func configure(index: int, data: Dictionary, selected: bool, art: Texture2D, skin: Dictionary, motion: bool) -> void:
	var fresh: bool = group != data.id or _kind != data.get("kind", 0)
	var highlight: bool = selected and (fresh or not _active)
	var changed := _active != selected
	_motion = motion
	_active = selected
	row = index
	chart = data.index
	group = data.id
	_kind = data.get("kind", 0)
	_layout = skin.get("selection_layout", {})
	_surface.set_shader_parameter("corner", _layout.get("Mapset.CornerRadius", 22.0))
	_count = data.count
	_accent = UI.PACK_COLORS[_kind]
	if selected and not _kind:
		_accent = skin.get("border_color", skin.get("accent", _accent))
	update_stars(data)
	$Title.text = data.title
	$Artist.text = data.artist if not _kind else "%s    ·    %s" % [tr(UI.PACK_LABELS[_kind]), tr("select.pack_counts") % [data.songs, data.four + data.seven + data.get("nine", 0) + data.get("dp", 0)]]
	$Artist.self_modulate = _accent.lightened(0.38) if _kind else skin.get("artist_color", Color.WHITE)
	$Title.self_modulate = skin.get("active" if selected else "inactive", Color.WHITE)
	tooltip_text = data.title + "  ·  " + $Artist.text if data.title.length() > 23 or $Artist.text.length() > 34 else ""
	set_jacket(art if _kind else skin.get("row", art))
	_surface.set_shader_parameter("custom_row", not _kind and skin.has("row"))
	var paper: Color = skin.get("row_color", Color.TRANSPARENT)
	_surface.set_shader_parameter("row_color", skin.get("selected_color", paper) if selected else paper)
	_surface.set_shader_parameter("accent", _accent)
	_aura.shadow_color = Color(_accent, 0.37)
	_sheet.bg_color = Color("22263d").lerp(_accent, 0.24 if selected else 0.07)
	var strength := 1.0 if selected else 0.0
	if _emphasis:
		_emphasis.kill()
	if motion and changed and not fresh:
		_emphasis = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_emphasis.tween_property(_surface, "shader_parameter/focused", strength, 0.23)
	else:
		_surface.set_shader_parameter("focused", strength)
	$Stripe.queue_redraw()
	queue_redraw()
	if fresh or not motion:
		if _light:
			_light.kill()
		_roll = 1.0 if is_hovered() else 0.0
	if _shine and (not selected or not motion):
		_shine.kill()
		_surface.set_shader_parameter("shine", -1.0)
	if not motion:
		_phase = 0.0
	if highlight and motion:
		if _shine:
			_shine.kill()
		_shine = create_tween()
		_shine.tween_method(_sweep, -0.20, 1.23, 0.52)

func update_stars(data: Dictionary) -> void:
	_levels = data.get("levels", PackedFloat32Array())
	_od_keys = data.get("od_keys", PackedInt32Array())
	$Stripe.queue_redraw()

func set_jacket(texture: Texture2D) -> void:
	$Jacket.texture = texture if texture else UI.FACETS
	_surface.set_shader_parameter("missing", texture == null)

func _sweep(value: float) -> void:
	_surface.set_shader_parameter("shine", value)

func _hover(value: float) -> void:
	if _light:
		_light.kill()
	if _motion:
		_light = create_tween()
		_light.tween_property(self, "_roll", value, 0.185).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUAD)
	else:
		_roll = value

func place(target: Vector2, height: float, opacity: float, fresh: bool, delay: float) -> void:
	_tail_x = 825.0 - target.x
	var small := height < 90.0
	size.y = height
	$Stripe.position.y = (height - 72.0) * 0.5
	$Title.position.y = (height - 112.0) * 0.5 + (16 if small else 12)
	$Artist.position.y = (height - 112.0) * 0.5 + (54 if small else 59)
	$Title.add_theme_font_size_override("font_size", int(_layout.get("Mapset.TitleFontSize", 36 if _active else (27 if small else 32))))
	$Title.size.x = 488 if _kind else 504
	$Artist.add_theme_font_size_override("font_size", int(_layout.get("Mapset.ArtistFontSize", 19 if small else 22)))
	if _move:
		_move.kill()
	if not _motion:
		position = target
		modulate.a = opacity
		return
	if fresh or absf(position.y - target.y) > 420.0:
		position = target + Vector2(74, 0)
		modulate.a = 0.0
	_move = create_tween().set_parallel().set_trans(Tween.TRANS_QUART).set_ease(Tween.EASE_OUT)
	_move.tween_property(self, "position", target, 0.31).set_delay(delay)
	_move.tween_property(self, "modulate:a", opacity, 0.19).set_delay(delay)

func _draw() -> void:
	draw_style_box(_aura if _active else _shadow, Rect2(Vector2(2, 2), size - Vector2(4, 4)))
	if _kind:
		draw_style_box(_sheet, Rect2(20, -6, size.x - 20, size.y - 12))

func beat(phase: float) -> void:
	if _kind:
		return
	_phase = phase
	$Stripe.queue_redraw()

func _draw_stripe() -> void:
	if _kind or (_active and _count > 1):
		var x := _tail_x - 4.0 * _roll
		if _active or _roll > 0.05:
			$Stripe.draw_style_box(_chip, Rect2(x - 20, 16, 40, 40))
		if _kind:
			UI.icon($Stripe, UI.PACK_ICONS[_kind], Vector2(25, 36), 33 + _roll * 3, _accent)
			if _active or _roll > 0.05:
				UI.icon($Stripe, "forward", Vector2(x + _roll * 2, 36), 22, _accent)
			return
		UI.icon($Stripe, "down" if folded else "up", Vector2(x, 36), 23 + 3 * _roll, UI.PINK)
	if _active:
		for i in 5:
			var half: float = [6, 15, 23, 11, 6][i]
			if _phase > 0.0:
				half *= 0.85 + 0.29 * cos(_phase * TAU + i * 1.38)
			var x := 11.0 + i * 7.5
			$Stripe.draw_line(Vector2(x, 36 - half), Vector2(x, 36 + half), UI.PINK, 4.5, true)
	else:
		var n := mini(5, _levels.size())
		for i in n:
			var x := 26.0 + (i - (n - 1) / 2.0) * 10
			var keys := _od_keys[i] if i < _od_keys.size() else 0
			var tone := UI.chart_tone(_levels[i], "OD" if keys else "star", keys)
			$Stripe.draw_line(Vector2(x - 2, 49), Vector2(x + 2, 23), tone, 5.8, true)
