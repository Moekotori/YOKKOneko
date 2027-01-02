extends Panel

signal browse
signal remove_requested
const Source := preload("res://pages/library/source.gd")
@onready var _reveal := preload("res://components/motion/reveal.gd").new(%Jacket)

func _ready() -> void:
	%Open.pressed.connect(browse.emit)
	%Remove.pressed.connect(_confirm.bind(true))
	%Cancel.pressed.connect(cancel)
	%Confirm.pressed.connect(remove_requested.emit)

func set_cover(texture: Texture2D) -> void:
	%Jacket.texture = texture
	%Jacket.visible = texture != null
	%Fallback.visible = texture == null
	if texture:
		_reveal.play(.5)

func display(item: Source, index: int) -> void:
	var empty := item.path.is_empty()
	%Index.text = "%02d" % (index + 1) if index >= 0 else ""
	%Status.text = item.status if not empty else ""
	%Title.text = item.title
	%Formats.text = item.format_list if item.format_list or index < 0 else item.path
	%Formats.tooltip_text = %Formats.text
	%Songs.text = item.number("songs")
	%Charts.text = item.number("charts")
	%Keys.text = "    ·    ".join(item.key_counts(true))
	%Keys.tooltip_text = "\n".join(item.key_counts())
	%Stats.visible = not empty
	%Keys.visible = not empty
	%Empty.visible = empty
	%Remove.visible = index >= 0
	%Actions.visible = not empty and not %Question.visible

func cancel() -> bool:
	if not %Question.visible:
		return false
	_confirm(false)
	return true

func _confirm(asking: bool) -> void:
	%Question.visible = asking
	%Actions.visible = not asking
