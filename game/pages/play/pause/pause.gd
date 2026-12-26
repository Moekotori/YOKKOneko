extends Control

signal resume_requested
signal retry_requested
signal leave_requested
signal replay_speed_requested
signal offset_requested
signal preparation_changed(milliseconds: int)

const UI := preload("res://pages/song_select/palette.gd")

@onready var speed := %Speed
@onready var skin_picker := %SkinPicker
var _replay := false
var _allow_offset := false
var _entrance: Tween

func _ready() -> void:
	%Continue.pressed.connect(resume_requested.emit)
	%Retry.pressed.connect(retry_requested.emit)
	%Return.pressed.connect(leave_requested.emit)
	%Options.pressed.connect(func() -> void:
		if _replay:
			replay_speed_requested.emit()
		else:
			%Controls.hide()
			skin_picker.open(%Options.motion)
	)
	skin_picker.closed.connect(%Controls.show)
	%CountIn.selected.connect(preparation_changed.emit)
	%Offset.pressed.connect(offset_requested.emit)

func fit_safe_area(first: Vector2, last: Vector2) -> void:
	$Safe.offset_left = first.x
	$Safe.offset_top = first.y
	$Safe.offset_right = -last.x
	$Safe.offset_bottom = -last.y

func set_cover(texture: Texture2D) -> void:
	$Backdrop.texture = texture

func bind_keys(profile: RefCounted) -> void:
	%Retry.key = profile.label("retry")
	%Offset.tooltip_text = tr("offset.hint") % profile.label("offset")
	speed.bind_keys(profile)

func set_timing_offset(enabled: bool, ms: int) -> void:
	_allow_offset = enabled
	%Offset.visible = enabled and not _replay
	%Offset.text = tr("keys.offset") + "\n" + (("%+d" % ms) if ms else "0") + " ms"

func update_skin(skin: Dictionary) -> void:
	$Skin.texture = skin.get("pause")
	%Continue.artwork = skin.get("resume")
	%Retry.artwork = skin.get("retry")
	%Return.artwork = skin.get("quit")
	for action in [%Continue, %Retry, %Return]:
		action.queue_redraw()

func present(snapshot: Dictionary, cover: Texture2D, skin: Dictionary, preparation_ms: int,
		message: String, motion: bool) -> void:
	set_cover(cover)
	%Jacket.present(snapshot)
	update_skin(skin)
	_replay = snapshot.watch
	%Offset.visible = _allow_offset and not _replay
	%Options.glyph = "speed" if _replay else "skin"
	%Options.caption = "studio.speed" if _replay else "play.skin"
	%Options.accessibility_name = %Options.caption
	%CountIn.display(preparation_ms)
	%Hint.text = message if message else ("play.replay_hint" if snapshot.watch else "play.resume_hint")
	%Hint.visible = not message.is_empty() or snapshot.watch or snapshot.get("holding", false)
	%Hint.modulate = UI.PINK if message else UI.LIGHT
	for action in [%Continue, %Retry, %Return, %Options]:
		action.motion = motion
		action.queue_redraw()
	show()
	if _entrance:
		_entrance.kill()
	%Stamp.scale = Vector2.ONE
	%Stamp.rotation = 0.0
	%Actions.position.x = %Body.size.x - %Actions.size.x
	modulate.a = 1.0
	if motion:
		_entrance = create_tween().set_parallel().set_trans(Tween.TRANS_CUBIC).set_ease(Tween.EASE_OUT)
		_entrance.tween_property(self, "modulate:a", 1.0, 0.12).from(0.25)
		_entrance.tween_property(%Actions, "position:x", %Actions.position.x, 0.20).from(%Actions.position.x + 90)
		_entrance.tween_property(%Stamp, "rotation", 0.0, 0.22).from(-0.09)
		_entrance.tween_property(%Stamp, "scale", Vector2.ONE, 0.23).from(Vector2(0.76, 0.76)).set_trans(Tween.TRANS_BACK)

func save_failed(previous_ms: int) -> void:
	%CountIn.display(previous_ms)
	%Hint.show()
	%Hint.text = "studio.save_error"
	%Hint.modulate = UI.PINK

func dismiss() -> void:
	if _entrance:
		_entrance.kill()
	hide()
	set_cover(null)
	$Skin.texture = null
	for action in [%Continue, %Retry, %Return]:
		action.artwork = null
