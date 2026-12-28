extends "res://pages/song_select/footer_button.gd"
## The launch button shares the selected song's white face and pink edge.

const CHEVRON := preload("res://pages/song_select/launch.svg")
const WORDMARK_FONT := preload("res://themes/fonts/round_display.tres")
const SURFACE := preload("res://pages/song_select/launch_surface.gdshader")
var _surface: ShaderMaterial
var _shine: Tween
var _phase := 0.0

func _ready() -> void:
	super._ready()
	if caption == "select.launch":
		_surface = ShaderMaterial.new()
		_surface.shader = SURFACE
	mouse_entered.connect(_enter)
	mouse_exited.connect(_stop_shine)
	button_down.connect(_stop_shine)
	hidden.connect(_stop_shine)

func _enter() -> void:
	if caption != "select.launch" and face and motion and not disabled:
		_shine = create_tween()
		_shine.tween_method(_sweep, 0.0, 1.0, 0.36)

func _sweep(value: float) -> void:
	_phase = value
	queue_redraw()

func _stop_shine() -> void:
	if _shine:
		_shine.kill()
		_shine = null
		_sweep(0.0)

func _get_tooltip(_at_position: Vector2) -> String:
	return "" if disabled else tooltip_text

func _draw() -> void:
	var hover := 0.0 if disabled else amount
	var push := 2.0 if is_pressed() else 0.0
	var branded := caption == "select.launch"
	if _surface:
		material = _surface if branded and motion and not disabled else null
	_draw_face(hover)
	var phase := _phase if not branded and motion and not disabled else 0.0
	if phase > 0.0 and phase < 1.0:
		_draw_glint(phase)
	var ink := Color("a6a7bf") if disabled else UI.INK
	var width := size.x - 126
	var origin := Vector2(42, size.y * 0.5 + push)
	if branded:
		draw_string(WORDMARK_FONT, origin + Vector2(0, 15), "YOKKO!", HORIZONTAL_ALIGNMENT_CENTER, width, 39, ink)
	else:
		origin.x -= hover * 4
		var label := tr(caption)
		var font := get_theme_font("font") if label.is_valid_ascii_identifier() else get_theme_font("grade", "Song")
		var px := font_size
		while px > 18 and font.get_string_size(label, HORIZONTAL_ALIGNMENT_LEFT, -1, px).x > width:
			px -= 1
		draw_string(font, origin + Vector2(0, px * 0.38), label, HORIZONTAL_ALIGNMENT_CENTER, width, px, ink)

	var inset := 40.0 - hover * (1.5 if branded else 5.0) if face else 62.0 - hover * 9.0
	var center := Vector2(size.x - inset, size.y * 0.5 + push)
	var tail := Color(Color.WHITE, 0.62 + hover * 0.28) if face else Color("ff95b6").lerp(UI.PINK, hover)
	var tip := Color.WHITE if face else Color("ed4882").lerp(Color("dd2869"), hover)
	var follow := 4.0 * sin(PI * smoothstep(0.34, 0.88, phase))
	var lead := 6.0 * sin(PI * smoothstep(0.50, 1.0, phase))
	draw_texture_rect(CHEVRON, Rect2(center - Vector2(22 - follow, 16), Vector2(26, 32)), false, ink if disabled else tail)
	draw_texture_rect(CHEVRON, Rect2(center - Vector2(4 - lead, 16), Vector2(26, 32)), false, ink if disabled else tip)

func _draw_glint(phase: float) -> void:
	var slant := Vector2(-size.y * SLOPE, size.y)
	var head := Vector2(lerpf(-slant.x + 32.0, size.x, phase), 0)
	var tail := head - Vector2(32, 0)
	var fade := sin(PI * phase)
	var pink := Color(UI.PINK, 0.16 * fade)
	var white := Color(Color.WHITE, 0.55 * fade)
	draw_polygon(PackedVector2Array([tail, head, head + slant, tail + slant]),
		PackedColorArray([pink, white, white, pink]))
	draw_line(head, head + slant, white, 2.0, true)

func _draw_face(hover: float) -> void:
	if face and not disabled:
		_draw_face_art(hover)
		return
	var corner := Vector2(size.y * SLOPE, 0)
	var bottom := Vector2(0, size.y)
	var edge := Vector2(8 + 6 * hover, 0)
	var paper := Color("34354b") if disabled else Color("fffbfc")
	var blush := paper if disabled else Color("ffdeec").lerp(Color("ffb7d2"), hover)
	var accent := Color("676a84") if disabled else UI.PINK
	draw_polygon(PackedVector2Array([corner, Vector2(size.x, 0), size, bottom]),
			PackedColorArray([paper, blush, blush, paper]))
	draw_colored_polygon(PackedVector2Array([corner, corner + edge, bottom + edge, bottom]), accent)
	var inset := Vector2(-SLOPE, 1)
	draw_line(corner + inset, bottom - inset, accent, 1.0, true)
	draw_line(corner + edge + inset, bottom + edge - inset, accent, 1.0, true)
