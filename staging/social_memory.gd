extends RefCounted
## One instance per campaign. Stable string IDs only, no scene references.
var visit := 0
var place := ""
var _people := {}
var _ties := {}

func enter(location: String):
	visit += 1
	place = location

func remember(who: String, event: String) -> bool:
	var notes: Dictionary = _people.get_or_add(who,{})
	if notes.has(event) and notes[event].visit == visit:
		return false
	var count := int(notes.get(event,{}).get("count",0))
	notes[event] = {"visit":visit,"place":place,"count":count+1}
	return true

func recall(who: String, event: String) -> Dictionary:
	return _people.get(who,{}).get(event,{}).duplicate(true)

func earlier(who: String, event: String) -> bool:
	var note := recall(who,event)
	return not note.is_empty() and note.visit < visit

func affinity(a: String,b: String) -> int:
	return int(_ties.get(a,{}).get(b,0))

func adjust(a: String,b: String,amount: int):
	if a == b:
		return
	var links: Dictionary = _ties.get_or_add(a,{})
	links[b] = clampi(affinity(a,b)+amount,-3,3)

func snapshot() -> Dictionary:
	return {"visit":visit,"place":place,"people":_people,"ties":_ties}.duplicate(true)

func restore(data: Dictionary):
	visit = int(data.visit)
	place = data.place
	_people = data.people.duplicate(true)
	_ties = data.ties.duplicate(true)
