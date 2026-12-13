extends RefCounted
## Campaign data. Stable section and entry keys keep player notes separate from updated text.
var sections := {}
var notes := {}

func put(section: String, key: String, title: String, body: String):
	var entries: Dictionary = sections.get_or_add(section,{})
	entries[key] = {"title":title,"body":body}

func annotate(section: String, key: String, text: String):
	var entries: Dictionary = notes.get_or_add(section,{})
	if text.is_empty():
		entries.erase(key)
	else:
		entries[key] = text

func annotation(section: String, key: String) -> String:
	return notes.get(section,{}).get(key,"")

func snapshot() -> Dictionary:
	return {"sections":sections,"notes":notes}.duplicate(true)

func restore(data: Dictionary):
	sections = data.get("sections",{}).duplicate(true)
	notes = data.get("notes",{}).duplicate(true)
