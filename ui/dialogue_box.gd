extends HBoxContainer
## Two optional speakers flanking a stack of actions. Games supply their own
## textures, speaker names, story dispatch and palette.
var left := VBoxContainer.new()
var right := VBoxContainer.new()
var actions := VBoxContainer.new()


func _init(panel_color := Color("#202e35"), caption_color := Color.WHITE) -> void:
	add_theme_constant_override("separation", 12)
	for slot in [left, right]:
		slot.custom_minimum_size = Vector2(150, 190)
		var face := TextureRect.new()
		face.name = "Face"
		face.custom_minimum_size = Vector2(150, 160)
		face.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		face.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
		slot.add_child(face)
		var caption := Label.new()
		caption.name = "Name"
		caption.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		caption.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		caption.add_theme_font_size_override("font_size", 15)
		caption.add_theme_color_override("font_color", caption_color)
		slot.add_child(caption)
		slot.hide()
	var panel := PanelContainer.new()
	var style := StyleBoxFlat.new()
	style.bg_color = panel_color
	style.set_corner_radius_all(6)
	style.set_content_margin_all(14)
	panel.add_theme_stylebox_override("panel", style)
	panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	actions.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	actions.add_theme_constant_override("separation", 6)
	panel.add_child(actions)
	add_child(left)
	add_child(panel)
	add_child(right)


func speaker(slot: VBoxContainer, title: String, texture: Texture2D = null) -> void:
	slot.visible = not title.is_empty()
	slot.get_node("Name").text = title
	slot.get_node("Face").texture = texture


func clear_actions() -> void:
	for item in actions.get_children():
		actions.remove_child(item)
		item.queue_free()


func numbered(index: int, title: String, callback: Callable, color := "") -> Button:
	var button := Button.new()
	button.text = "%d.  %s" % [index + 1, title]
	button.alignment = HORIZONTAL_ALIGNMENT_LEFT
	button.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	button.add_theme_font_size_override("font_size", 18)
	button.custom_minimum_size = Vector2(0, 40)
	if color != "":
		button.add_theme_color_override("font_color", Color(color))
	button.pressed.connect(callback)
	actions.add_child(button)
	return button


func focus_first() -> void:
	for item in actions.get_children():
		if item is Button and not item.disabled and item.is_visible_in_tree():
			item.grab_focus()
			return


func activate(index: int) -> bool:
	if index < 0 or not is_visible_in_tree():
		return false
	for item in actions.get_children():
		if item is Button:
			if index == 0:
				if item.disabled or not item.visible:
					return false
				item.pressed.emit()
				return true
			index -= 1
	return false


static func fade_in(place: CanvasItem, seconds := 0.7) -> Tween:
	place.modulate = Color.BLACK
	var tween := place.create_tween().set_trans(Tween.TRANS_SINE)
	tween.tween_property(place, "modulate", Color.WHITE, seconds)
	return tween
