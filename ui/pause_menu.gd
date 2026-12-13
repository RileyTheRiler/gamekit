extends CanvasLayer
## The host supplies slot descriptions and performs serialization. Index zero is autosave.
signal save_requested(index: int)
signal load_requested(index: int)
signal title_requested
signal journal_closed
var journal_provider: Callable
var can_pause := false
var describe: Callable
var count := 5
var page := ""
var from_title := false
var previous_focus: Control
var previous_pause := false
var rows := VBoxContainer.new()
var note: Label

func _ready():
	process_mode = Node.PROCESS_MODE_ALWAYS
	layer = 90
	hide()
	var shade := ColorRect.new()
	shade.color = Color("#07161dde")
	shade.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	add_child(shade)
	var center := CenterContainer.new()
	center.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	shade.add_child(center)
	var panel := PanelContainer.new()
	var skin := StyleBoxFlat.new()
	skin.bg_color = Color("#132d35")
	skin.border_color = Color("#a78456")
	skin.set_border_width_all(1)
	skin.set_corner_radius_all(12)
	skin.set_content_margin_all(26)
	panel.add_theme_stylebox_override("panel",skin)
	center.add_child(panel)
	rows.custom_minimum_size.x = 570
	rows.add_theme_constant_override("separation",9)
	panel.add_child(rows)

func _process(_delta: float):
	if not visible:
		return
	var focus := get_viewport().gui_get_focus_owner()
	if focus == null or not rows.is_ancestor_of(focus):
		for child in rows.get_children():
			if child is Button and not child.disabled:
				child.grab_focus()
				break

func _input(event):
	if event is InputEventKey and event.pressed and not event.echo and event.keycode == KEY_ESCAPE:
		if visible:
			back()
		elif can_pause and not get_tree().paused:
			open()
		else:
			return
		get_viewport().set_input_as_handled()

func open(title_mode := false):
	if visible:
		return
	from_title = title_mode
	previous_pause = get_tree().paused
	previous_focus = get_viewport().gui_get_focus_owner()
	get_tree().paused = true
	show()
	if from_title:
		browse(false)
	else:
		home()

func close(restore_focus := true):
	hide()
	get_tree().paused = previous_pause
	if restore_focus and is_instance_valid(previous_focus) and previous_focus.is_visible_in_tree():
		previous_focus.grab_focus()

func back():
	if page == "journal":
		journal_closed.emit()
	if page.begins_with("confirm"):
		browse(page == "confirm_save")
	elif from_title or page == "home":
		close()
	else:
		home()

func _heading(text: String, mode: String):
	page = mode
	for child in rows.get_children():
		rows.remove_child(child)
		child.queue_free()
	var heading := Label.new()
	heading.text = text
	heading.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	heading.add_theme_font_size_override("font_size",30)
	heading.add_theme_color_override("font_color",Color("#ffda9d"))
	rows.add_child(heading)
	note = Label.new()
	note.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	note.add_theme_color_override("font_color",Color("#b9ddd7"))
	rows.add_child(note)

func _button(text: String, action: Callable, disabled := false) -> Button:
	var b := Button.new()
	b.text = text
	b.disabled = disabled
	b.custom_minimum_size.y = 44
	b.add_theme_font_size_override("font_size",18)
	b.add_theme_color_override("font_color",Color("#fff1d7"))
	for state in ["normal","hover","pressed","focus","disabled"]:
		var style := StyleBoxFlat.new()
		style.bg_color = Color("#20434a") if state == "normal" else Color("#325860")
		if state == "disabled":
			style.bg_color = Color("#152f36")
		if state == "focus":
			style.set_border_width_all(2)
			style.border_color = Color("#ffcf89")
		style.set_corner_radius_all(6)
		b.add_theme_stylebox_override(state,style)
	rows.add_child(b)
	b.pressed.connect(action)
	var enabled := rows.get_children().filter(func(item): return item is Button and not item.disabled)
	for i in enabled.size():
		var item: Button = enabled[i]
		item.focus_previous = item.get_path_to(enabled[i-1])
		item.focus_next = item.get_path_to(enabled[(i+1)%enabled.size()])
		item.focus_neighbor_top = item.focus_previous
		item.focus_neighbor_bottom = item.focus_next
		item.focus_neighbor_left = item.focus_previous
		item.focus_neighbor_right = item.focus_next
	return b

func home(message := "Esc to resume"):
	_heading("Paused","home")
	note.text = message
	_button("Resume",close).grab_focus()
	if journal_provider.is_valid():
		_button("Journal",open_journal)
	_button("Save Game",browse.bind(true))
	_button("Load Game",browse.bind(false))
	_button("Save and Return to Title",func(): title_requested.emit())

func browse(write: bool):
	_heading("Save Game" if write else "Load Game","save" if write else "load")
	note.text = "Choose a manual slot" if write else "Choose a playthrough"
	var first: Button
	for i in range(1 if write else 0,count+1):
		var info: String = describe.call(i)
		var label := "Autosave" if i == 0 else "Slot %d" % i
		var b := _button(label+"    ·    "+("Empty" if info.is_empty() else info),
			_select.bind(i,write,not info.is_empty()),not write and info.is_empty())
		if first == null and not b.disabled:
			first = b
	var cancel := _button("Back",back)
	(first if first else cancel).grab_focus()

func _select(index: int, write: bool, occupied: bool):
	if write and not occupied:
		save_requested.emit(index)
		return
	if not write and from_title and index == 0:
		load_requested.emit(index)
		return
	_heading("Overwrite slot %d?" % index if write else "Load this save?", "confirm_save" if write else "confirm_load")
	note.text = describe.call(index) if write else "This replaces the current autosave. Manual slots are kept."
	_button("Cancel",back).grab_focus()
	if write:
		_button("Overwrite",func(): save_requested.emit(index))
	else:
		_button("Load",func(): load_requested.emit(index))


func open_journal():
	_heading("Journal","journal")
	note.text = "Esc to return to the pause menu"
	var view := preload("res://addons/gamekit/ui/journal_view.gd").new()
	rows.add_child(view)
	view.build(journal_provider.call())
	var leave := _button("Back",back)
	leave.focus_next = leave.get_path_to(view.tabs.get_child(0))
	leave.focus_previous = leave.get_path_to(view.editor)
	leave.focus_neighbor_top = leave.focus_previous
	view.tabs.get_child(0).grab_focus()
