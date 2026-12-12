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
func table(name: String, key) -> String: return str(data.tables[name].get(key, "")) if data.has("tables") and data.tables.has(name) else str(data[name].get(key, ""))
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
			"add": st[op[1]] += _arg(op, 2, it)
			"push": st[op[1]].append(_arg(op, 2, it))
			"push_all": st[op[1]].append_array(_arg(op, 2, it))
			"floor": st[op[1]] = maxi(st[op[1]], _arg(op, 2, it))
			"if":
				if truthy(ev(op[1], it)):
					run_fx(op[2], it)
				elif op.size() > 3:
					run_fx(op[3], it)
			"do": run_fx(data.effect_macros[op[1]], it)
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
	var c: Dictionary = build_choices(nodes[st.node])[i]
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
