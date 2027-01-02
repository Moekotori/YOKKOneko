extends BaseButton

const UI := preload("res://pages/song_select/palette.gd")
const RECORD := preload("res://pages/song_select/record.svg")
const SLEEVES := [Color("ffa6c1"), Color("a3d6fa"), Color("c2adff"), Color("ffd49b"), Color("9fdfd9")]
const BEAT_HEIGHTS := [5.0, 10.0, 16.0, 8.0, 5.0]
var row := -1
var chart := -1
var group := -1
var rating_ids := PackedInt32Array()
var standalone := false
var _expanded := false
var _collection := false
var _missing := false
var _jacket_artist := ""
var _songs := 0
var _charts := 0
var _count := 0
var _emphasis: Tween
var _roll := 0.0:
	set(value):
		_roll = value
		_surface.set_shader_parameter("hover", value)
		_surface.set_shader_parameter(&"inset", _inset())
		$Stripe.queue_redraw()
var _focus := 0.0:
	set(value):
		_focus = value
		_surface.set_shader_parameter(&"focused", value)
		_surface.set_shader_parameter(&"inset", _inset())
		var ink := smoothstep(0.37, 0.54, value)
		$Title.self_modulate = Color.WHITE.lerp(UI.INK, ink)
		$Pattern.modulate = Color("ffc0d4").lerp(UI.INK, ink)
		$Artist.self_modulate = (Color("ffb7ce") if _collection else Color("c4cae4")).lerp(Color("765269"), ink)
var _active := false
var _motion := true
var _levels := PackedFloat32Array()
var _scale_factor := 1.0
var _title_px := 0
var _artist_px := 0
var _light: Tween
var _shine: Tween
var _phase := 0.0
@onready var _surface: ShaderMaterial = $Jacket.material
@onready var _loading: Texture2D = $Jacket.texture
@onready var _pulse: Node2D = $Stripe/Pulse

func _ready() -> void:
	mouse_entered.connect(_hover.bind(1.0))
	mouse_exited.connect(_hover.bind(0.0))
	$Stripe.draw.connect(_draw_stripe)
	$Pattern.minimum_size_changed.connect(_fit_credit)
	_pulse.draw.connect(_draw_pulse)
	_surface.set_shader_parameter(&"accent", UI.PINK)
	_surface.set_shader_parameter(&"rect_size", size)

func _inset() -> float:
	return (36.0 - _roll * 8.0) * (1.0 - _focus)

func _has_point(point: Vector2) -> bool:
	return point.x >= _inset() and Rect2(Vector2.ZERO, size).has_point(point)

func configure(index: int, data: Dictionary, selected: bool, art: Texture2D, motion: bool,
		expanded: bool, pending := false) -> void:
	var fresh: bool = group != data.id or _collection != data.has("kind")
	# Difficulties share a song, but a collection can switch to a different first song.
	var same_song: bool = not fresh and (not _collection or chart == data.index)
	var highlight: bool = selected and (fresh or not _active)
	var changed := _active != selected
	var count: int = 0 if data.get("standalone", false) else data.count
	var refresh: bool = fresh or changed or motion != _motion or _count != count or _expanded != expanded
	_motion = motion
	_active = selected
	row = index
	chart = data.index
	group = data.id
	rating_ids = data.get("rating_ids", PackedInt32Array())
	_collection = data.has("kind")
	_count = count
	_expanded = expanded
	var title_changed: bool = fresh or $Title.text != data.title
	if title_changed:
		$Title.text = data.title
		_title_px = 0
	if title_changed or _jacket_artist != data.get("artist", ""):
		_jacket_artist = data.get("artist", "")
		var seed := hash([data.title, _jacket_artist])
		if _collection:
			_surface.set_shader_parameter(&"sleeve", SLEEVES[data.title.hash() % SLEEVES.size()])
		_surface.set_shader_parameter(&"landscape", Vector4(
			-1.0 if _collection else float(seed % 4), float((seed >> 8) & 255) / 255.0,
			float((seed >> 16) & 255) / 255.0, float((seed >> 24) & 255) / 255.0))
	update_stars(data)
	if not standalone and (title_changed or _collection or $Artist.text != data.artist):
		if _collection:
			_songs = data.songs
			_charts = data.charts
		$Artist.text = tr("select.pack_counts") % [_songs, _charts] if _collection else data.artist
		tooltip_text = data.title + "\n" + $Artist.text if data.title.length() > 23 or $Artist.text.length() > 34 else ""
	if not pending:
		set_jacket(art)
	elif not same_song or _missing:
		set_jacket(_loading)
	if not refresh:
		if title_changed:
			_fit_labels()
		return
	_surface.set_shader_parameter(&"expanded", expanded)
	_title_px = 0
	var strength := 1.0 if selected else 0.0
	if _emphasis:
		_emphasis.kill()
	if motion and changed and not fresh:
		_emphasis = create_tween().set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		_emphasis.tween_property(self, "_focus", strength, 0.18)
	else:
		_focus = strength
	$Stripe.queue_redraw()
	if fresh or not motion:
		if _light:
			_light.kill()
		_roll = 1.0 if is_hovered() else 0.0
	if _shine and (not selected or not motion):
		_shine.kill()
		_surface.set_shader_parameter("shine", -1.0)
	if not motion or fresh or changed:
		_phase = 0.0
		_pulse.queue_redraw()
	_pulse.visible = selected and not _collection
	if highlight and motion:
		if _shine:
			_shine.kill()
		_shine = create_tween()
		_shine.tween_method(_sweep, -0.20, 1.23, 0.52)

func _fit_credit() -> void:
	var right: float = $Title.offset_right - (64.0 if $SV.visible else 0.0)
	var width: float = $Pattern.get_combined_minimum_size().x if $Pattern.visible else 0.0
	$Pattern.offset_right = right
	$Pattern.offset_left = right - width
	$Artist.offset_right = right - (width + 14.0 if width > 0 else 0.0)
	var artist_px := 18 if size.y < 90.0 or $Pattern.visible else 21
	if _artist_px != artist_px:
		_artist_px = artist_px
		$Artist.add_theme_font_size_override(&"font_size", artist_px)

func update_stars(data: Dictionary) -> void:
	standalone = data.get("standalone", false)
	$SV.visible = not _expanded and data.get("has_sv", false)
	$Pattern.present(data)
	_fit_credit()
	var levels: PackedFloat32Array = data.get("levels", PackedFloat32Array())
	var factor := UI.Difficulty.MSD_PER_STAR if data.get("msd", false) else 1.0
	if standalone:
		var unit := "MSD" if data.get("msd", false) else "★"
		var rating := "%s %.2f  " % [unit, levels[0]] if _active and levels.size() and levels[0] > 0 else ""
		# A long artist credit must not push the only playable difficulty off the card.
		var credit := "  ·  " + str(data.artist) if data.artist else ""
		$Artist.text = "%s[%s] %s%s" % [rating, data.layout, data.version, credit]
		tooltip_text = data.title + "\n" + $Artist.text
	if _levels == levels and _scale_factor == factor:
		return
	_scale_factor = factor
	_levels = levels
	$Stripe.queue_redraw()

func set_jacket(texture: Texture2D) -> void:
	var next := texture if texture else (RECORD if _collection else _loading)
	if $Jacket.texture == next and _missing == (texture == null):
		return
	$Jacket.texture = next
	_missing = texture == null
	_surface.set_shader_parameter(&"missing", _missing)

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

func fit_height(height: float) -> void:
	if size.y != height:
		if (size.y < 90.0) != (height < 90.0):
			_title_px = 0
		size.y = height
		_fit_credit()
		_surface.set_shader_parameter(&"rect_size", size)
	_fit_labels()

func place(target: Vector2, height: float, opacity: float, fresh: bool, distance: int, initial: bool, browsing := false) -> void:
	fit_height(height)
	$Motion.move_to(target, opacity, _motion and not browsing, fresh, distance, initial)

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and _collection:
		$Artist.text = tr("select.pack_counts") % [_songs, _charts]
		if tooltip_text:
			tooltip_text = $Title.text + "\n" + $Artist.text

func _fit_labels() -> void:
	var height := size.y
	var small := height < 90.0
	if _title_px == 0:
		_title_px = 26 if small else (36 if _active else 30)
		var title: Label = $Title
		var width := title.get_theme_font(&"font").get_string_size(title.text, HORIZONTAL_ALIGNMENT_LEFT, -1, _title_px).x
		if width > title.size.x:
			_title_px = maxi(24 if small else 26, floori(_title_px * title.size.x / width))
			tooltip_text = title.text + "\n" + $Artist.text
		title.add_theme_font_size_override(&"font_size", _title_px)
		title.position.y = height * 0.5 - (37 if small else 40)
		$Artist.position.y = height * 0.5 + (0 if small else 3)

func beat(phase: float) -> void:
	if not _pulse.visible or phase == _phase:
		return
	_phase = phase
	_pulse.queue_redraw()

func _draw_pulse() -> void:
	for i in BEAT_HEIGHTS.size():
		var half: float = BEAT_HEIGHTS[i]
		if _phase > 0.0:
			half *= 0.85 + 0.29 * cos(_phase * TAU + i * 1.38)
		var x := 17.0 + i * 6.5
		_pulse.draw_line(Vector2(x, 36 - half), Vector2(x, 36 + half), Color("ec5189"), 4.0, true)

func _draw_stripe() -> void:
	if _collection:
		UI.icon($Stripe, "album", Vector2(30, 36), 28, UI.INK if _active else UI.PINK)
		UI.icon($Stripe, "forward", Vector2(70 + _roll * 3, 36), 19, UI.INK if _active else UI.MUTED)
	elif _active:
		if _count > 0:
			UI.icon($Stripe, "up" if _expanded else "down", Vector2(71, 36), 26 + 3 * _roll, UI.INK)
	elif _levels.size() == 1 and _levels[0] > 0:
		UI.Badge.paint($Stripe, Rect2(2, 20, 88, 32), _levels[0] / _scale_factor, "%.2f" % _levels[0], false)
	else:
		var n := mini(6, _levels.size())
		for i in n:
			var x := 49.0 + (i - (n - 1) / 2.0) * 10
			var value := _levels[i] / _scale_factor
			var half := 5.0 + 1.1 * clampf(value, 0.0, 9.0)
			UI.difficulty_mark($Stripe, value, Vector2(x, 36), half, 5.5)
