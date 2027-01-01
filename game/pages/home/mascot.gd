extends Control
## The first touch is mapped to a mouse by Godot. All gestures use the original 500 px art.
const MESSAGES := ["mascot.hint_yarn", "mascot.hint_paw", "mascot.hint_clip", "mascot.hint_tail",
	"mascot.combo", "mascot.hint", "mascot.headphones", "mascot.listen", "mascot.breeze"]
const REST := preload("res://pages/home/mascot_motion.gd").REST
const MOUTH := Vector2(241, 250)
const CLIP := Vector2(316, 161)
const TAIL := Vector2(351, 279)
const Echo := preload("res://pages/home/mascot_echo.gd")
enum Gesture { NONE, PRESS, FISH, SPRING, TAIL_PULL }

var _index := 0
var _reaction: Tween
var _gesture := Gesture.NONE
var _origin := Vector2.ZERO
var _travel := 0.0
var _knocks := 0
var _last_knock := 0
var _power := 0.0
@onready var _cat = $Sprite.cat

var motion := true:
	set(value):
		motion = value
		if is_node_ready():
			$Echo.motion = value
			cancel_interaction()

func _ready() -> void:
	if get_tree().current_scene == self:
		set_anchors_and_offsets_preset(Control.PRESET_CENTER, Control.PRESET_MODE_KEEP_SIZE)
	set_notify_transform(true)
	$Hold.timeout.connect(_hold)
	$Echo.cue.connect(_nod)
	$Echo.won.connect(_win)
	$Yarn.caught.connect(_nod)
	$Yarn.completed.connect(_reply.bind("mascot.yarn_win", 0.0, 48.0, 1.04, true))
	$Yarn.expired.connect(_reply.bind("mascot.yarn_end", 0.0))
	visibility_changed.connect(cancel_interaction)
	get_window().focus_exited.connect(cancel_interaction)
	$Echo.motion = motion
	$Sprite.reset(motion and is_visible_in_tree())

func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSFORM_CHANGED and is_node_ready():
		var headroom := _headroom()
		# Reserve space for the halo on a hop. Move beside it at maximum zoom.
		$Bubble.position = Vector2(-19, -88) if headroom >= 124 else Vector2(-103, maxf(-45, 36 - headroom))
		$Echo.place_card(headroom < 120)

func _headroom() -> float:
	var to_canvas := get_global_transform_with_canvas()
	return to_canvas.origin.y / maxf(0.001, to_canvas.y.length())

func set_music(bpm: float, beat: Callable) -> void:
	$Echo.set_music(bpm, beat)

func _has_point(point: Vector2) -> bool:
	if $Yarn.contains(point):
		return true
	# Leave the empty corners around the halo and box free.
	if $Echo.visible and $Echo.ear_at(point) != 0:
		return true
	if point.y < 80:
		return point.y >= 0 and absf(point.x - 250) <= 92
	if point.y > 355:
		return point.y <= 475 and point.x >= 98 and point.x <= 400
	return point.x >= 70 and point.x <= 432

func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if event.canceled:
			cancel_interaction()
		elif event.pressed:
			_press(event.position)
		elif _gesture != Gesture.NONE:
			_release(event.position)
	elif event is InputEventMouseMotion and _gesture != Gesture.NONE:
		_drag(event.position, event.relative.x)

func _press(point: Vector2) -> void:
	_origin = point
	if $Yarn.catch_at(point, motion):
		return
	if _cat.paws.meet(get_global_transform() * point, motion):
		_reply("mascot.highfive", signf(point.x - 230) * 0.05, 36, 1.035, true)
		return
	_cat.paws.cancel()
	if $Yarn.visible:
		_clear_feedback()
	if $Echo.visible:
		var ear: int = $Echo.ear_at(point)
		if ear != 0:
			tap_ear(ear)
			return
		$Echo.cancel()
	_gesture = Gesture.PRESS
	_travel = 0
	$Hold.start()
	if motion:
		$Sprite.follow(clampf((_origin.x - 250) / 6000, -0.025, 0.025), 0, 0.97)

func _drag(point: Vector2, dx: float) -> void:
	if _gesture == Gesture.PRESS and point.distance_to(_origin) > 16:
		$Hold.stop()
		if _origin.y < 70:
			_begin_toy(Gesture.FISH)
		elif _origin.distance_to(TAIL) < 33:
			_begin_toy(Gesture.TAIL_PULL)
		elif _origin.y >= 310 and point.y - _origin.y > 16:
			_begin_toy(Gesture.SPRING)
	match _gesture:
		Gesture.FISH:
			_follow_fish(point)
		Gesture.SPRING:
			_pull_box(point)
		Gesture.TAIL_PULL:
			_cat.tease(point.x - _origin.x)
			$Bubble/Text.text = "mascot.tail_pull"
		Gesture.PRESS:
			if not _has_point(point):
				_rebound()
			elif _origin.y < 205 and point.y < 215:
				_travel += absf(dx)
				if _travel >= 85:
					_finish_press()
					_reply("mascot.pet", signf(dx) * 0.055, 0, 0.92, true)
				elif motion:
					var stroke := (point.x - _origin.x) / 85.0
					$Sprite.follow(0.045 * stroke, 0, 0.97 - 0.025 * absf(stroke))

func _release(point: Vector2) -> void:
	var gesture := _gesture
	_finish_press()
	match gesture:
		Gesture.FISH:
			_follow_fish(point)
			var fed := point.distance_to(MOUTH) < 69
			_reply("mascot.yum" if fed else "mascot.miss", 0.04, 16 if fed else 0, 0.96, fed)
		Gesture.SPRING:
			_pull_box(point)
			_reply("mascot.launch" if _power < 0.95 else "mascot.orbit", 0, 20 + 115 * _power, 1.04, _power >= 0.95)
		Gesture.TAIL_PULL:
			_reply("mascot.tail", -0.045, 12, 0.98)
		Gesture.PRESS:
			if _has_point(point) and _origin.distance_to(point) < 35:
				_tap(_origin)
			else:
				_rebound()

func _begin_toy(gesture: Gesture) -> void:
	_clear_feedback()
	_gesture = gesture
	if motion:
		_reaction = create_tween()
	_show_bubble()

func _follow_fish(point: Vector2) -> void:
	var close := point.distance_to(MOUTH) < 69
	$Bubble/Text.text = "mascot.bite" if close else "mascot.feed"
	$Fish.track(point, MOUTH, close, motion)
	if motion:
		var tilt := clampf((point.x - MOUTH.x) * 0.00055, -0.12, 0.12)
		var lift := clampf((MOUTH.y - point.y) * 0.1, -5, 24)
		$Sprite.follow(tilt, lift, 1)

func _pull_box(point: Vector2) -> void:
	_power = clampf((point.y - _origin.y) / 100.0, 0, 1)
	$Bubble/Text.text = "mascot.release" if _power >= 0.95 else "mascot.pull"
	if motion:
		$Sprite.follow(0, 0, 1.0 - 0.2 * _power)

func _finish_press() -> void:
	_gesture = Gesture.NONE
	$Hold.stop()

func _rebound() -> void:
	_finish_press()
	if motion:
		$Sprite.follow(0, 0, 1)

func _hold() -> void:
	_finish_press()
	_reply("mascot.hold", -0.065, 0, 0.96, true)

func _nod(side: int) -> void:
	if motion:
		$Sprite.nod(side)

func _win() -> void:
	_reply("mascot.win", 0, 58, 1.04, true)

func handle_ear_key(side: int) -> bool:
	if not $Echo.visible:
		return false
	tap_ear(side)
	return true

func tap_ear(side: int) -> void:
	if _gesture != Gesture.NONE or not is_visible_in_tree():
		return
	match $Echo.phase:
		Echo.Phase.OFF:
			_clear_feedback()
			_origin = Echo.LEFT if side < 0 else Echo.RIGHT
			_reply("mascot.music", side * 0.09)
			$Echo.invite()
		Echo.Phase.INVITE:
			_clear_feedback()
			_rebound()
			$Echo.start()
		Echo.Phase.COPY:
			$Echo.answer(side)

func _tap(point: Vector2) -> void:
	var side := -1.0 if point.x < 250 else 1.0
	if point.distance_to($Yarn.STAMP) <= 36:
		$Yarn.start(motion)
		_reply("mascot.yarn", -0.04)
	elif point.distance_to(CLIP) <= 37:
		_reply("mascot.clip", 0.055, 14, 1.02)
	elif point.distance_to(TAIL) < 33:
		_reply("mascot.tail", -0.045, 12, 0.98)
	elif _cat.paws.offer(get_global_transform() * point, motion):
		_reply("mascot.paw", side * 0.032)
	elif point.y >= 310:
		var now := Time.get_ticks_msec()
		_knocks = _knocks + 1 if now - _last_knock < 550 else 1
		_last_knock = now
		if _knocks == 3:
			_knocks = 0
			_reply("mascot.encore", 0, 52, 1.04, true)
		else:
			_reply("mascot.box" if _knocks == 1 else "mascot.again", side * 0.025, 0, 0.94)
	elif point.y < 70:
		_reply("mascot.halo", 0, 40, 1.02)
	elif $Echo.ear_at(point) != 0:
		tap_ear(int(side))
	elif point.y >= 200:
		_reply("mascot.cheek", -side * 0.07, 12)
	else:
		react()

# Also used by the preview's F2 shortcut.
func react() -> void:
	_finish_press()
	$Echo.cancel()
	_clear_feedback()
	_cat.tap_forehead()
	_reply(MESSAGES[_index], 0, 28)
	_index = (_index + 1) % MESSAGES.size()

func cancel_interaction() -> void:
	_finish_press()
	$Echo.cancel()
	_clear_feedback()
	$Sprite.reset(motion and is_visible_in_tree())

func _clear_feedback() -> void:
	_knocks = 0
	if _reaction:
		_reaction.kill()
	$Effects.animate(1.0)
	$Bubble.scale = Vector2.ONE * 1.3
	$Sprite/Crown.scale = Vector2.ONE * 0.44
	$Fish.cancel()
	$Yarn.cancel()
	_cat.paws.cancel()
	$Heart.hide()
	$Bubble.hide()

func _reply(message: String, tilt: float, lift := 0.0, stretch := 1.0, heart := false) -> void:
	_cat.respond(message)
	if message != "mascot.box" and message != "mascot.again":
		_knocks = 0
	if _reaction:
		_reaction.kill()
	var release_fish := motion and message in ["mascot.yum", "mascot.miss"]
	if not release_fish:
		$Fish.cancel()
	if message == "mascot.win":
		$Sprite/Crown.show()
	$Sprite/Crown.scale = Vector2.ONE * 0.44
	$Bubble/Text.text = message
	$Heart.visible = motion and heart
	_reaction = create_tween()
	var airborne := lift > 65
	if motion:
		_reaction.set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_OUT)
		if lift > 0:
			lift = clampf(lift, 0, maxf(0, _headroom() - REST.y * (stretch - 1) - 10))
		$Sprite.react(tilt, lift, stretch, message == "mascot.music", airborne)
		$Effects.play(_reaction, message, -1.0 if _origin.x < 250 else 1.0)
		if release_fish:
			$Fish.finish(_reaction, MOUTH, message == "mascot.yum")
		if message == "mascot.win":
			_reaction.parallel().tween_property($Sprite/Crown, "scale", Vector2.ONE * 0.44, 0.35).from(Vector2.ZERO).set_trans(Tween.TRANS_BACK)
		if heart:
			$Heart.modulate.a = 1
			_reaction.parallel().tween_property($Heart, "scale", Vector2.ONE / 3, 0.2).from(Vector2.ZERO).set_trans(Tween.TRANS_BACK)
			_reaction.parallel().tween_property($Heart, "position:y", 30.0, 0.6).from(130.0)
			_reaction.parallel().tween_property($Heart, "modulate:a", 0.0, 0.35).set_delay(0.25)
	_show_bubble(0.4 if airborne else 0.0)
	_reaction.tween_interval(1.6)
	if motion:
		_reaction.tween_property($Bubble, "modulate:a", 0.0, 0.16)
	_reaction.tween_callback($Bubble.hide)

func _show_bubble(delay := 0.0) -> void:
	if not motion:
		$Bubble.modulate.a = 1
		$Bubble.show()
		return
	# A new reply can interrupt the previous one without replaying its entrance.
	if not $Bubble.visible or delay > 0:
		$Bubble.scale = Vector2.ONE * 1.14
		$Bubble.modulate.a = 0
	$Bubble.show()
	_reaction.parallel().tween_property($Bubble, "modulate:a", 1.0, 0.11).set_delay(delay)
	_reaction.parallel().tween_property($Bubble, "scale", Vector2.ONE * 1.3, 0.22).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT).set_delay(delay)
