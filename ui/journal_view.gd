extends VBoxContainer
## Reads a Journal. User input is always plain text.
var book
var tabs := HBoxContainer.new()
var entries := ItemList.new()
var detail := RichTextLabel.new()
var editor := TextEdit.new()
var section := ""
var keys := []
var key := ""
var updating := false
var general := "My Notes"
var caption := Label.new()

func build(model):
	book = model
	custom_minimum_size = Vector2(844,396)
	add_theme_constant_override("separation",10)
	add_child(tabs)
	var labels: Array = book.sections.keys()
	if not labels.has(general):
		labels.append(general)
	for name in labels:
		var tab := Button.new()
		tab.text = name
		tab.custom_minimum_size.y = 40
		tab.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		tab.toggle_mode = true
		tab.pressed.connect(select_section.bind(name))
		tabs.add_child(tab)
	var split := HBoxContainer.new()
	split.add_theme_constant_override("separation",16)
	split.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(split)
	entries.custom_minimum_size.x = 257
	entries.add_theme_constant_override("v_separation",10)
	entries.add_theme_color_override("font_selected_color",Color("#ffda9d"))
	entries.item_selected.connect(select_entry)
	split.add_child(entries)
	var content := VBoxContainer.new()
	content.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	content.add_theme_constant_override("separation",8)
	split.add_child(content)
	detail.size_flags_vertical = Control.SIZE_EXPAND_FILL
	detail.selection_enabled = true
	detail.add_theme_font_size_override("normal_font_size",18)
	detail.add_theme_color_override("default_color",Color("#f9ebd0"))
	content.add_child(detail)
	caption.text = "My notes on this entry"
	caption.add_theme_color_override("font_color",Color("#a9dbd1"))
	content.add_child(caption)
	editor.context_menu_enabled = true
	editor.shortcut_keys_enabled = true
	editor.wrap_mode = TextEdit.LINE_WRAPPING_BOUNDARY
	editor.custom_minimum_size.y = 108
	editor.placeholder_text = "Write here…"
	editor.text_changed.connect(_changed)
	content.add_child(editor)
	select_section(tabs.get_child(0).text)
	tabs.get_child(0).grab_focus()

func select_section(value: String):
	section = value
	for tab in tabs.get_children():
		tab.set_pressed_no_signal(tab.text == section)
	var notebook := section == general
	entries.visible = not notebook
	detail.visible = not notebook
	editor.size_flags_vertical = Control.SIZE_EXPAND_FILL if notebook else Control.SIZE_FILL
	caption.text = "Personal notebook" if notebook else "My notes on this entry"
	entries.clear()
	keys = book.sections.get(section,{}).keys()
	for id in keys:
		var title: String = book.sections[section][id].title
		var i := entries.add_item(title)
		entries.set_item_tooltip(i,title)
	if not keys.is_empty():
		entries.select(0)
	select_entry(0)

func select_entry(index: int):
	updating = true
	key = "general" if section == general else (keys[index] if not keys.is_empty() else "")
	editor.visible = key != ""
	caption.visible = editor.visible
	detail.clear()
	if section != general and key != "":
		var entry: Dictionary = book.sections[section][key]
		detail.push_color(Color("#ffcf89"))
		detail.add_text(entry.title+"\n\n")
		detail.pop()
		detail.add_text(entry.body)
	else:
		detail.add_text("New entries will appear as you play.")
	detail.scroll_to_line(0)
	editor.text = book.annotation(section,key)
	editor.clear_undo_history()
	updating = false

func _changed():
	if not updating and key != "":
		book.annotate(section,key,editor.text)
