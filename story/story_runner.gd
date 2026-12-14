extends RefCounted
## Game-neutral story core: loads a JSON story file, evaluates its expressions and templates,
## turns paragraph lists into text, runs effect lists and builds choice lists.
##
## A game extends this script and adds its own rules (dice, stats, endings) as methods.
## Every method of the subclass is callable from expressions in the story file, because
## expressions run with the runner itself as their base instance.
##
## Subclass contract:
##   state_inputs   state keys exposed to expressions as bare names (it, a, b are added after them)
##   _effect(op, it)  handle a game-specific effect; return false if the op is unknown
## Story file shape and the expression language: addons/gamekit/story/README.md.

var story_name := "story"
var data: Dictionary
var nodes: Dictionary
var errors: Array[String] = []
var state_inputs: PackedStringArray = []

var st: Dictionary = {}
var _exprs := {}
var _tpls := {}


func load_story(path: String) -> bool:
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(path))
	if not parsed is Dictionary:
		_fail("could not parse " + path)
		return false
	data = _ints(parsed)
	nodes = data.get("nodes", {})
	return true


## JSON numbers arrive as floats. Story files use whole numbers only.
func _ints(v):
	if v is float:
		return int(v)
	if v is Array:
		var out := []
		for x in v:
			out.append(_ints(x))
		return out
	if v is Dictionary:
		var out := {}
		for k in v:
			out[k] = _ints(v[k])
		return out
	return v


func _fail(msg: String) -> void:
	errors.append(msg)
	push_error(story_name + ": " + msg)


func log_line(line: String) -> void:
	st.transcript.append(line)


# ---------- helpers callable from the story file ----------

func truthy(v) -> bool:
	if v == null:
		return false
	if v is bool:
		return v
	if v is int or v is float:
		return v != 0
	if v is String:
		return v != ""
	return true

func has(k: String) -> bool: return truthy(st.flags.get(k))
func has_flag(k: String) -> bool: return st.flags.has(k)
func flag(k: String): return st.flags.get(k)
func table(name: String, key) -> String:
	var t = data.get("tables", {}).get(name, data.get(name))
	if not t is Dictionary:
		_fail("unknown table " + name)
		return ""
	return str(t.get(key, ""))
func keys(name: String) -> Array: return (data[name] as Dictionary).keys()
func pick(c, a, b): return a if truthy(c) else b
func join(arr: Array, sep: String) -> String: return sep.join(PackedStringArray(arr.map(func(x): return str(x))))
func without(arr: Array, x) -> Array: return arr.filter(func(y): return y != x)
func without_all(arr: Array, other: Array) -> Array: return arr.filter(func(y): return not (y in other))
func compact(arr: Array) -> Array: return arr.filter(func(y): return y != null)

func concat(a: Array, b: Array) -> Array:
	var out := a.duplicate()
	out.append_array(b)
	return out

## Named expression from data.macros, with optional arguments a and b.
func m(name: String, a = null, b = null):
	var def = data.get("macros", {}).get(name)
	if def == null:
		_fail("unknown macro " + name)
		return null
	if def is Dictionary and def.has("expr"):
		return ev(def.expr, null, a, b)
	return value(def)


# ---------- evaluation ----------

func ev(src: String, it = null, a = null, b = null):
	var e: Expression = _exprs.get(src)
	if e == null:
		e = Expression.new()
		var names := state_inputs.duplicate()
		names.append_array(["it", "a", "b"])
		if e.parse(src, names) != OK:
			_fail("parse error in '%s': %s" % [src, e.get_error_text()])
			return null
		_exprs[src] = e
	var vals := []
	for k in state_inputs:
		vals.append(st.get(k))
	vals.append_array([it, a, b])
	var r = e.execute(vals, self, false)
	if e.has_execute_failed():
		_fail("evaluation failed in '%s' at node %s: %s" % [src, st.get("node"), e.get_error_text()])
		return null
	return r


## A value is a literal, {"expr"}, {"macro"} or {"if", "then", "else"}.
func value(v, it = null):
	if v is Dictionary:
		if v.has("expr"):
			return ev(v.expr, it)
		if v.has("macro"):
			return m(v.macro)
		if v.has("if"):
			return value(v.then if truthy(ev(v["if"], it)) else v.get("else"), it)
	if v is Array:
		return v.duplicate(true)
	return v


## Fills {{expression}} slots in a template.
func render(tpl: String, it = null) -> String:
	if not tpl.contains("{{"):
		return tpl
	var parts = _tpls.get(tpl)
	if parts == null:
		parts = []
		var rest := tpl
		while true:
			var i := rest.find("{{")
			if i < 0:
				parts.append([false, rest])
				break
			var j := rest.find("}}", i)
			parts.append([false, rest.substr(0, i)])
			parts.append([true, rest.substr(i + 2, j - i - 2).strip_edges()])
			rest = rest.substr(j + 2)
		_tpls[tpl] = parts
	var out := ""
	for p in parts:
		out += str(ev(p[1], it)) if p[0] else p[1]
	return out


## Turns a list of paragraph items into strings.
func paras(items, it = null) -> Array:
	var out := []
	if items == null:
		return out
	for item in items:
		_para(item, it, out)
	return out


func _para(item, it, out: Array) -> void:
	if item is String:
		out.append(render(item, it))
		return
	if item.has("parts"):
		if item.has("if") and not truthy(ev(item["if"], it)):
			return
		var sel := []
		for p in item.parts:
			_para(p, it, sel)
		if sel.is_empty() and not item.get("always", false):
			return
		out.append(render(item.get("prefix", ""), it) + item.get("sep", "").join(PackedStringArray(sel)) + render(item.get("suffix", ""), it))
		return
	if item.has("expr"):
		out.append(str(ev(item.expr, it)))
		return
	if item.has("if"):
		if truthy(ev(item["if"], it)):
			_para(item.t, it, out)
		elif item.has("else"):
			_para(item["else"], it, out)


func text_one(item, it = null) -> String:
	var out := []
	_para(item, it, out)
	return out[0] if out.size() > 0 else ""


# ---------- effects ----------

func _arg(op: Array, i: int, it):
	return value(op[i], it) if i < op.size() else null


## Runs a list of effect ops such as ["flag", "metJune"] or ["add", "hour", 1].
func run_fx(ops, it = null) -> void:
	if ops == null:
		return
	for op in ops:
		match op[0]:
			"flag": st.flags[_arg(op, 1, it)] = _arg(op, 2, it) if op.size() > 2 else true
			"set": st[op[1]] = _arg(op, 2, it)
			"add", "push", "push_all", "floor":
				if not st.has(op[1]):
					_fail("effect %s on missing state key '%s' at node %s" % [op[0], op[1], st.get("node")])
					continue
				match op[0]:
					"add": st[op[1]] += _arg(op, 2, it)
					"push": st[op[1]].append(_arg(op, 2, it))
					"push_all": st[op[1]].append_array(_arg(op, 2, it))
					"floor": st[op[1]] = maxi(st[op[1]], _arg(op, 2, it))
			"if":
				if truthy(ev(op[1], it)):
					run_fx(op[2], it)
				elif op.size() > 3:
					run_fx(op[3], it)
			"do":
				if not data.get("effect_macros", {}).has(op[1]):
					_fail("unknown effect macro '%s' at node %s" % [op[1], st.get("node")])
					continue
				run_fx(data.effect_macros[op[1]], it)
			"cast": _cast_effect(op, it)
			_:
				if not _effect(op, it):
					_fail("unknown effect " + str(op[0]))


## Override to add game effects. Return true if the op was handled.
func _effect(_op: Array, _it) -> bool:
	return false


# ---------- choices ----------

## A node's choices: a list, or {"cases": [{"if", "choices"}]}; items may "foreach" over a list.
func build_choices(n: Dictionary) -> Array:
	var spec = n.choices
	if spec is Dictionary:
		var picked = []
		for c in spec.cases:
			if not c.has("if") or truthy(ev(c["if"])):
				picked = c.choices
				break
		spec = picked
	var out := []
	for item in spec:
		if item.has("foreach"):
			for x in ev(item.foreach):
				out.append({"item": item, "it": x, "t": text_one(item.t, x)})
		elif not item.has("if") or truthy(ev(item["if"])):
			out.append({"item": item, "it": null, "t": text_one(item.t)})
	return out


# ---------- flow ----------

## Enters a node and returns its view: {id, scene, paras, kind, ...}. kind is "ending",
## "choices", or whatever the game's _view_kind sets. The transcript gets the scene title,
## the paragraphs, and an [ENDING: name] line for endings.
##
## Game hooks, in call order: _redirect(id) may send the player elsewhere (return "" to stay);
## _entering(n) runs before the node's "with" and "enter" effects; _view_open(n, v) adds keys
## to the view; _view_body(n, v) adds lines after the paragraphs; _view_kind(n, v) handles a
## node without choices; _choice_view(c) shapes one choice for the view.
func enter(id: String) -> Dictionary:
	var to := _redirect(id)
	if to != "" and to != id:
		return enter(to)
	if not nodes.has(id):
		_fail("missing node '%s' (entered from %s)" % [id, st.get("node")])
		return {}
	var n: Dictionary = nodes[id]
	st.node = id
	_entering(n)
	if n.has("with"):
		st["with"] = n["with"].duplicate()
	run_fx(n.get("enter"))
	var v := {"id": id, "scene": null, "paras": [], "kind": null}
	if n.has("scene"):
		v.scene = render(n.scene)
	_view_open(n, v)
	if v.scene:
		log_line("\n== " + v.scene + " ==")
	if n.get("ending", false):
		st.ending = id
		v.kind = "ending"
		v.name = n.name
		v.paras = paras(n.text)
		var g = n.get("growth")
		v.growth = (render(g) if g is String else text_one(g)) if g != null else ""
		for p in v.paras:
			log_line(p)
		log_line("[ENDING: " + n.name + "]")
		st.view = v
		return v
	v.paras = paras(n.text)
	for p in v.paras:
		log_line(p)
	_view_body(n, v)
	if n.has("choices"):
		v.kind = "choices"
		v.choices = build_choices(n).map(_choice_view)
	else:
		_view_kind(n, v)
	st.view = v
	return v


## Picks choice i of the current node: logs it, runs its effects and reply, enters its next node.
func choose(s: Dictionary, i: int) -> Dictionary:
	st = s
	var built := build_choices(nodes[st.node])
	if i < 0 or i >= built.size():
		_fail("choice %d out of range at node %s (%d choices)" % [i, st.node, built.size()])
		return {}
	var c: Dictionary = built[i]
	log_line("> " + c.t)
	run_fx(c.item.get("fx"), c.it)
	for p in paras(c.item.get("reply", []), c.it):
		log_line(p)
	return enter(value(c.item.next, c.it))


func _redirect(_id: String) -> String: return ""
func _entering(_n: Dictionary) -> void: pass
func _view_open(_n: Dictionary, _v: Dictionary) -> void: pass
func _view_body(_n: Dictionary, _v: Dictionary) -> void: pass
func _view_kind(_n: Dictionary, _v: Dictionary) -> void: pass
func _choice_view(c: Dictionary) -> Dictionary: return {"t": c.t}


# ---------- cast (experimental) ----------
## Per-character state kept in st.cast, so it saves with everything else:
##   {id: {"knows": {fact: value}, "feels": {other: int}, "memory": [tag], "owes": [task], "state": {key: value}}}
## The story file's "cast" section gives each character a "start" (any of those keys) and "on":
## event -> list of rules {"if"?, "fx"?, "say"?}. One effect op, "cast", does the rest:
##   ["cast", "learn", who, fact, value?]   ["cast", "forget", who, fact]
##   ["cast", "feel", who, other, delta]    ["cast", "remember", who, tag]
##   ["cast", "owe", who, task]             ["cast", "settle", who, task]
##   ["cast", "set", who, key, value]       ["cast", "notice", event, who_list?]
## "notice" runs, for each listed character (default: the whole cast, in file order), the first rule
## whose "if" holds, with `it` = that character. "self" as who means `it`. See story/README.md, "Cast".

const CAST_KEYS := ["knows", "feels", "memory", "owes", "state"]


## Fresh st.cast from the story file's "cast" starts. Put the result in the game's state.
func new_cast() -> Dictionary:
	var out := {}
	for id in data.get("cast", {}):
		var p := {"knows": {}, "feels": {}, "memory": [], "owes": [], "state": {}}
		var start: Dictionary = data.cast[id].get("start", {})
		for k in start:
			if not k in CAST_KEYS:
				_fail("cast %s: unknown start key '%s'" % [id, k])
				continue
			p[k] = start[k].duplicate(true)
		out[id] = p
	return out


func _member(who) -> Dictionary:
	var p = st.get("cast", {}).get(who)
	if p == null:
		_fail("unknown cast member '%s' at node %s" % [who, st.get("node")])
		return {"knows": {}, "feels": {}, "memory": [], "owes": [], "state": {}}
	return p

func knows(who: String, fact: String) -> bool: return _member(who).knows.has(fact)
func belief(who: String, fact: String): return _member(who).knows.get(fact)
func feels(who: String, other: String) -> int: return _member(who).feels.get(other, 0)
func recalls(who: String, tag: String) -> bool: return tag in _member(who).memory
func owes(who: String, task: String) -> bool: return task in _member(who).owes
func state_of(who: String, key: String): return _member(who).state.get(key)


func _cast_effect(op: Array, it) -> void:
	var verb = op[1] if op.size() > 1 else null
	if verb == "notice":
		var event = _arg(op, 2, it)
		var cast: Dictionary = data.get("cast", {})
		for id in (_arg(op, 3, it) if op.size() > 3 else cast.keys()):
			for rule in cast.get(id, {}).get("on", {}).get(event, []):
				if not rule.has("if") or truthy(ev(rule["if"], id)):
					run_fx(rule.get("fx"), id)
					for line in paras(rule.get("say", []), id):
						log_line(line)
					break
		return
	var who = _arg(op, 2, it)
	if who == "self":
		who = it
	var p := _member(who)
	var key = _arg(op, 3, it)
	match verb:
		"learn": p.knows[key] = _arg(op, 4, it) if op.size() > 4 else true
		"forget": p.knows.erase(key)
		"feel":
			var other = it if key == "self" else key
			p.feels[other] = p.feels.get(other, 0) + _arg(op, 4, it)
		"remember":
			if not key in p.memory:
				p.memory.append(key)
		"owe":
			if not key in p.owes:
				p.owes.append(key)
		"settle": p.owes.erase(key)
		"set": p.state[key] = _arg(op, 4, it)
		_: _fail("unknown cast verb '%s' at node %s" % [verb, st.get("node")])


# ---------- checks ----------

## Static check of the story file: choice targets, effect macros, tables, cast members and expressions
## that do not parse. Returns one line per problem; empty means none found. Targets and names
## written as expressions are checked only when they run (StoryWalk finds those).
func check_refs() -> Array[String]:
	var out: Array[String] = []
	for id in nodes:
		_check_item(nodes[id], "node " + id, out)
	for name in data.get("effect_macros", {}):
		_check_item(data.effect_macros[name], "effect macro " + name, out)
	for id in data.get("cast", {}):
		_check_item(data.cast[id].get("on", {}), "cast member " + id, out)
	return out


func _check_item(item, where: String, out: Array[String]) -> void:
	if item is Dictionary:
		if item.has("next") and item.next is String and not nodes.has(item.next):
			out.append("%s: choice goes to missing node '%s'" % [where, item.next])
		for k in item:
			if k in ["if", "expr", "foreach"] and item[k] is String:
				_check_expr(item[k], where, out)
			_check_item(item[k], where, out)
	elif item is Array:
		if item.size() > 1 and item[0] is String and item[1] is String:
			if item[0] == "do" and not data.get("effect_macros", {}).has(item[1]):
				out.append("%s: unknown effect macro '%s'" % [where, item[1]])
		if item.size() > 2 and str(item[0]) == "cast" and item[1] is String and item[1] != "notice" and item[2] is String:
			if not item[1] in ["learn", "forget", "feel", "remember", "owe", "settle", "set"]:
				out.append("%s: unknown cast verb '%s'" % [where, item[1]])
			elif item[2] != "self" and not data.get("cast", {}).has(item[2]):
				out.append("%s: unknown cast member '%s'" % [where, item[2]])
		for x in item:
			_check_item(x, where, out)
	elif item is String:
		var src: String = item
		var at := 0
		while true:
			var i := src.find("{{", at)
			if i < 0:
				break
			var j := src.find("}}", i)
			if j < 0:
				out.append("%s: unclosed {{ in '%s'" % [where, src])
				break
			_check_expr(src.substr(i + 2, j - i - 2).strip_edges(), where, out)
			at = j + 2


func _check_expr(src: String, where: String, out: Array[String]) -> void:
	var e := Expression.new()
	var names := state_inputs.duplicate()
	names.append_array(["it", "a", "b"])
	if e.parse(src, names) != OK:
		out.append("%s: expression does not parse: '%s' (%s)" % [where, src, e.get_error_text()])
		return
	for re_name in [["m", "macros"], ["table", "tables"], ["keys", ""]]:
		var rx := RegEx.create_from_string("\\b" + re_name[0] + "\\(\\s*'([^']*)'")
		for hit in rx.search_all(src):
			var name := hit.get_string(1)
			var home: Dictionary = data.get(re_name[1], {}) if re_name[1] != "" else data
			if re_name[0] == "table" and not home.has(name) and data.get(name) is Dictionary:
				continue
			if not home.has(name):
				out.append("%s: unknown %s '%s' in '%s'" % [where, re_name[0], name, src])


# ---------- saves ----------

## Bump in a game when its state shape changes, and handle older saves in _migrate.
var save_version := 1
const SAVE_FORMAT := 1

## The whole state (plus `extra`, such as an RNG position) as save text. Types survive the round trip.
func to_save(extra := {}) -> String:
	return JSON.stringify({"gamekit_save": SAVE_FORMAT, "story": story_name, "version": save_version,
		"state": JSON.from_native(st), "extra": JSON.from_native(extra)}, "\t")


## Restores st from save text and returns its `extra`, or null if the text is not a usable save.
## Saves from an older save_version pass through _migrate(state, from_version) first.
func from_save(text: String):
	var d = JSON.parse_string(text)
	if not d is Dictionary or d.get("gamekit_save") != float(SAVE_FORMAT) or d.get("story") != story_name:
		_fail("not a save for " + story_name)
		return null
	var version := int(d.get("version", 0))
	if version > save_version:
		_fail("save version %d is newer than this game (%d)" % [version, save_version])
		return null
	var state = JSON.to_native(d.state)
	if not state is Dictionary:
		_fail("save has no state")
		return null
	if version < save_version:
		state = _migrate(state, version)
		if not state is Dictionary:
			_fail("could not migrate save version %d" % version)
			return null
	st = state
	return JSON.to_native(d.extra)


func save_file(path: String, extra := {}) -> bool:
	var f := FileAccess.open(path, FileAccess.WRITE)
	if f == null:
		_fail("cannot write " + path)
		return false
	f.store_string(to_save(extra))
	return true


func load_file(path: String):
	if not FileAccess.file_exists(path):
		_fail("no save at " + path)
		return null
	return from_save(FileAccess.get_file_as_string(path))


## Override to upgrade an older save's state to save_version. Return the new state, or null.
func _migrate(state: Dictionary, _from_version: int):
	return state
