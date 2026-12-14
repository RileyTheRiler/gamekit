extends RefCounted
## Checks a character or prop model before it goes into a game: skeleton, clips, budgets, scale,
## facing, materials, provenance and whether Godot can load it.
##
##   var root := AssetCheck.load_model("res://assets/characters/guard/guard_rigged_v1.glb")
##   var report := AssetCheck.check(root, AssetCheck.rules())        # or rules({"profile": "prop"})
##   report.ok, report.errors, report.warnings, report.stats
##   root.free()
##
## Command line: testing/check_assets.gd. Format and defaults: testing/README.md.

## Bone roles a humanoid rig needs. Each role lists the names it may have after any "prefix:"
## (Mixamo's "mixamorig:"). The kit's autorig uses the second name where there are two.
const BONES := {
	"hips": ["Hips"], "spine": ["Spine"], "neck": ["Neck"], "head": ["Head"],
	"left upper arm": ["LeftArm", "LeftUpperArm"], "left forearm": ["LeftForeArm", "LeftLowerArm"], "left hand": ["LeftHand"],
	"right upper arm": ["RightArm", "RightUpperArm"], "right forearm": ["RightForeArm", "RightLowerArm"], "right hand": ["RightHand"],
	"left thigh": ["LeftUpLeg", "LeftUpperLeg"], "left shin": ["LeftLeg", "LeftLowerLeg"], "left foot": ["LeftFoot"],
	"right thigh": ["RightUpLeg", "RightUpperLeg"], "right shin": ["RightLeg", "RightLowerLeg"], "right foot": ["RightFoot"],
}


## Default rules, with any keys of `over` replacing them.
##   profile      "character" (rig, clips, facing) or "prop" (mesh, materials, budgets only)
##   clips        clip names that must exist; "-loop"/"_loop" endings are ignored when matching
##   loop_clips   of those, clips that should loop (a warning if not)
##   max_tris     triangles in all meshes;  max_texture  largest side of any texture, in pixels
##   height       [min, max] metres from lowest to highest point
##   floor        how far (metres) the lowest point may sit from y = 0
##   provenance   "error", "warn" or "off": a missing record of where the file came from
##   license      "error", "warn" or "off": a provenance record with no license
static func rules(over := {}) -> Dictionary:
	var r := {"profile": "character", "clips": ["idle", "walk"], "loop_clips": ["idle", "walk"],
		"max_tris": 20000, "max_texture": 2048, "height": [0.5, 2.3], "floor": 0.08,
		"provenance": "error", "license": "warn"}
	r.merge(over, true)
	if r.profile == "prop" and not over.has("clips"):
		r.clips = []
		r.loop_clips = []
	if r.profile == "prop" and not over.has("height"):
		r.height = [0.0, 1000.0]
	return r


## Loads a model as a node tree. res:// paths with an import go through Godot's importer (the
## same import the game will use); other .glb/.gltf files are read directly. Returns null and
## fills `errors` if it cannot load. The caller frees the returned node.
static func load_model(path: String, errors: Array = []) -> Node:
	if path.begins_with("res://") and ResourceLoader.exists(path):
		var res = load(path)
		if res is PackedScene:
			var node: Node = res.instantiate()
			if node != null:
				return node
		errors.append("Godot import of %s gave no scene" % path)
		return null
	if not FileAccess.file_exists(path):
		errors.append("no file at " + path)
		return null
	var doc := GLTFDocument.new()
	var state := GLTFState.new()
	var err := doc.append_from_file(path, state)
	if err != OK:
		errors.append("glTF read of %s failed (%s)" % [path, error_string(err)])
		return null
	var node := doc.generate_scene(state)
	if node == null:
		errors.append("glTF scene of %s could not be built" % path)
	return node


## Where a file came from: `PATH.asset.json` beside it ({"source", "license", ...}), else the row
## for it in a CSV log with a "file" column (Common Dream's godot/assets/asset_log.csv shape).
## Returns {} if there is no record.
static func provenance(path: String, log_rows := {}) -> Dictionary:
	var side := path + ".asset.json"
	if FileAccess.file_exists(side):
		var d = JSON.parse_string(FileAccess.get_file_as_string(side))
		return d if d is Dictionary else {"_bad": side}
	for key in log_rows:
		if path.ends_with(key) or key.ends_with(path.trim_prefix("res://")):
			return log_rows[key]
	return {}


## Reads a CSV log into {file: {column: value}}. Rows without a file are skipped.
static func read_log(path: String) -> Dictionary:
	var out := {}
	var f := FileAccess.open(path, FileAccess.READ)
	if f == null:
		return out
	var head := f.get_csv_line()
	while not f.eof_reached():
		var row := f.get_csv_line()
		if row.size() < head.size():
			continue
		var d := {}
		for i in head.size():
			d[head[i]] = row[i]
		if d.get("file", "") != "":
			out[d.file] = d
	return out


## Runs every check on a loaded model. `record` is its provenance (see provenance()). Give `path`
## (the .glb/.gltf file) to also check the file itself: some faults, such as a mesh with no
## material, are papered over by Godot's importer.
static func check(root: Node, r := rules(), record := {}, path := "") -> Dictionary:
	var rep := {"ok": true, "errors": [], "warnings": [], "stats": {}}
	if root == null:
		rep.ok = false
		rep.errors.append("nothing loaded")
		return rep
	var meshes: Array[MeshInstance3D] = []
	var skeletons: Array[Skeleton3D] = []
	var players: Array[AnimationPlayer] = []
	_collect(root, meshes, skeletons, players)
	_check_meshes(root, meshes, r, rep)
	if r.profile == "character":
		_check_rig(root, skeletons, players, meshes, r, rep)
	_check_record(record, r, rep)
	if path.get_extension().to_lower() in ["glb", "gltf"]:
		_check_file(path, rep)
	rep.ok = rep.errors.is_empty()
	return rep


static func _collect(n: Node, meshes: Array[MeshInstance3D], skeletons: Array[Skeleton3D], players: Array[AnimationPlayer]) -> void:
	if n is MeshInstance3D and n.mesh != null:
		meshes.append(n)
	elif n is Skeleton3D:
		skeletons.append(n)
	elif n is AnimationPlayer:
		players.append(n)
	for c in n.get_children():
		_collect(c, meshes, skeletons, players)


## Transform from `n` to `root`, without needing the tree.
static func _to_root(root: Node, n: Node) -> Transform3D:
	var t := Transform3D.IDENTITY
	while n != null and n != root:
		if n is Node3D:
			t = n.transform * t
		n = n.get_parent()
	if root is Node3D:
		t = root.transform * t
	return t


## Where a mesh's vertices end up in root space. A skinned mesh's vertices are placed by its
## skeleton at rest (bone rest x bind pose), which can differ from the node's own transform:
## Mixamo exports, for one, keep centimetre-scale meshes under a 0.01 skeleton.
static func _mesh_to_root(root: Node, mi: MeshInstance3D) -> Transform3D:
	var sk = mi.get_node_or_null(mi.skeleton) if mi.skeleton != NodePath() else null
	if mi.skin != null and mi.skin.get_bind_count() > 0 and sk is Skeleton3D:
		var bone := mi.skin.get_bind_bone(0)
		if bone < 0:
			bone = sk.find_bone(mi.skin.get_bind_name(0))
		if bone >= 0:
			return _to_root(root, sk) * sk.get_bone_global_rest(bone) * mi.skin.get_bind_pose(0)
	return _to_root(root, mi)


static func _check_meshes(root: Node, meshes: Array[MeshInstance3D], r: Dictionary, rep: Dictionary) -> void:
	if meshes.is_empty():
		rep.errors.append("no mesh")
		return
	var tris := 0
	var box := AABB()
	var first := true
	var biggest := 0
	var textures := {}
	for mi in meshes:
		var mesh: Mesh = mi.mesh
		var wb: AABB = _mesh_to_root(root, mi) * mesh.get_aabb()
		box = wb if first else box.merge(wb)
		first = false
		for s in mesh.get_surface_count():
			var arrays := mesh.surface_get_arrays(s)
			var idx = arrays[Mesh.ARRAY_INDEX]
			tris += (idx.size() if idx != null and idx.size() > 0 else arrays[Mesh.ARRAY_VERTEX].size()) / 3
			var mat: Material = mi.get_active_material(s)
			var where := "%s surface %d" % [mi.name, s]
			if mat == null:
				rep.errors.append(where + " has no material")
				continue
			for tex in _textures(mat):
				var side := maxi(tex.get_width(), tex.get_height())
				textures[tex.get_rid()] = side
				biggest = maxi(biggest, side)
				if side > r.max_texture:
					rep.errors.append("%s texture is %dx%d, over the %d px budget" % [where, tex.get_width(), tex.get_height(), r.max_texture])
			if mat is BaseMaterial3D:
				if mat.albedo_color.a < 0.01 and mat.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED:
					rep.errors.append(where + " material is fully transparent")
				if mat.albedo_texture == null and r.profile == "character":
					rep.warnings.append(where + " material has no albedo texture")
	rep.stats.tris = tris
	rep.stats.textures = textures.size()
	rep.stats.max_texture = biggest
	rep.stats.height = snappedf(box.size.y, 0.01)
	rep.stats.floor = snappedf(box.position.y, 0.01)
	if tris > r.max_tris:
		rep.errors.append("%d triangles, over the %d budget" % [tris, r.max_tris])
	if box.size.y < r.height[0] or box.size.y > r.height[1]:
		rep.errors.append("height %.2f m is outside %.2f-%.2f m (wrong scale or units?)" % [box.size.y, r.height[0], r.height[1]])
	if absf(box.position.y) > r.floor:
		rep.errors.append("lowest point is at y = %.2f m, not on the floor" % box.position.y)


static func _textures(mat: Material) -> Array[Texture2D]:
	var out: Array[Texture2D] = []
	if mat is BaseMaterial3D:
		for t in [mat.albedo_texture, mat.normal_texture, mat.roughness_texture, mat.metallic_texture, mat.emission_texture, mat.ao_texture]:
			if t != null:
				out.append(t)
	elif mat is ShaderMaterial and mat.shader != null:
		for u in mat.shader.get_shader_uniform_list():
			var t = mat.get_shader_parameter(u.name)
			if t is Texture2D:
				out.append(t)
	return out


## A bone name without a rig prefix: "mixamorig:Hips" (or "mixamorig_Hips", as Godot's importer
## renames it) is "Hips".
static func _bare(bone: String) -> String:
	var i := bone.rfind(":")
	if i >= 0:
		return bone.substr(i + 1)
	if bone.to_lower().begins_with("mixamorig"):
		var j := bone.find("_")
		return bone.substr(j + 1) if j >= 0 else bone
	return bone


static func _clip_key(clip: String) -> String:
	var c := clip.get_slice("/", clip.get_slice_count("/") - 1).to_lower()
	for end in ["-loop", "_loop"]:
		if c.ends_with(end):
			return c.substr(0, c.length() - end.length())
	return c


static func _check_rig(root: Node, skeletons: Array[Skeleton3D], players: Array[AnimationPlayer], meshes: Array[MeshInstance3D], r: Dictionary, rep: Dictionary) -> void:
	if skeletons.is_empty():
		rep.errors.append("no skeleton")
		return
	if skeletons.size() > 1:
		rep.warnings.append("%d skeletons; checking the one with most bones" % skeletons.size())
	skeletons.sort_custom(func(a, b): return a.get_bone_count() > b.get_bone_count())
	var sk: Skeleton3D = skeletons[0]
	rep.stats.bones = sk.get_bone_count()
	var found := {}
	for i in sk.get_bone_count():
		var bare := _bare(sk.get_bone_name(i))
		for role in BONES:
			if bare in BONES[role]:
				found[role] = i
	for role in BONES:
		if not found.has(role):
			rep.errors.append("no %s bone (%s)" % [role, " or ".join(PackedStringArray(BONES[role]))])
	var skinned := false
	for mi in meshes:
		if mi.skin != null or mi.skeleton != NodePath():
			skinned = true
	if not skinned:
		rep.errors.append("no mesh is skinned to the skeleton")
	# Facing: Godot characters face +Z, so their left side is +X and the head is above the hips.
	if found.has("left thigh") and found.has("right thigh") and found.has("head") and found.has("hips"):
		var to_root := _to_root(root, sk)
		var left: Vector3 = to_root * sk.get_bone_global_rest(found["left thigh"]).origin
		var right: Vector3 = to_root * sk.get_bone_global_rest(found["right thigh"]).origin
		var head: Vector3 = to_root * sk.get_bone_global_rest(found.head).origin
		var hips: Vector3 = to_root * sk.get_bone_global_rest(found.hips).origin
		if head.y <= hips.y:
			rep.errors.append("head is not above the hips (lying down or upside down?)")
		elif left.x <= right.x:
			rep.errors.append("character faces -Z; Godot expects +Z (turn it 180 degrees)")
	# Clips: present, long enough, and every track points at something that exists.
	var clips := {}
	for ap in players:
		for name in ap.get_animation_list():
			clips[_clip_key(name)] = [ap, name]
	rep.stats.clips = clips.keys()
	for want in r.clips:
		if not clips.has(want):
			rep.errors.append("no '%s' clip" % want)
			continue
		var ap: AnimationPlayer = clips[want][0]
		var anim := ap.get_animation(clips[want][1])
		if anim.length <= 0.0 or anim.get_track_count() == 0:
			rep.errors.append("'%s' clip is empty" % want)
			continue
		if want in r.loop_clips and anim.loop_mode == Animation.LOOP_NONE and not str(clips[want][1]).to_lower().ends_with("loop"):
			rep.warnings.append("'%s' clip does not loop" % want)
		var base := ap.get_node_or_null(ap.root_node)
		var missing := 0
		for t in anim.get_track_count():
			var path := anim.track_get_path(t)
			var target := base.get_node_or_null(NodePath(path.get_concatenated_names())) if base != null else null
			if target == null or (target is Skeleton3D and path.get_subname_count() > 0 and target.find_bone(path.get_subname(0)) < 0):
				missing += 1
		if missing > 0:
			rep.errors.append("'%s' clip has %d tracks pointing at missing nodes or bones" % [want, missing])


## The glTF JSON of a .glb or .gltf file, or {} if it cannot be read.
static func gltf_json(path: String) -> Dictionary:
	var bytes := FileAccess.get_file_as_bytes(path)
	if bytes.size() < 20:
		return {}
	var text := ""
	if bytes.slice(0, 4).get_string_from_ascii() == "glTF":
		var n := bytes.decode_u32(12)
		text = bytes.slice(20, 20 + n).get_string_from_utf8()
	else:
		text = bytes.get_string_from_utf8()
	var d = JSON.parse_string(text)
	return d if d is Dictionary else {}


static func _check_file(path: String, rep: Dictionary) -> void:
	var j := gltf_json(path)
	if j.is_empty():
		rep.errors.append("cannot read the glTF data in " + path)
		return
	rep.stats.generator = j.get("asset", {}).get("generator", "")
	var bare := 0
	for m in j.get("meshes", []):
		for prim in m.get("primitives", []):
			if not prim.has("material"):
				bare += 1
	if bare > 0:
		rep.errors.append("%d mesh part(s) have no material in the file (Godot fills in a blank one)" % bare)


static func _check_record(record: Dictionary, r: Dictionary, rep: Dictionary) -> void:
	if r.provenance == "off":
		return
	var put := func(level: String, msg: String):
		if level == "error":
			rep.errors.append(msg)
		elif level == "warn":
			rep.warnings.append(msg)
	if record.is_empty() or record.has("_bad"):
		put.call(r.provenance, "no provenance record (add NAME.asset.json or a row in the asset log)")
		return
	var src := str(record.get("source", record.get("tool", "")))
	if src == "" or src == "unrecorded":
		put.call(r.provenance, "provenance record does not say where the file came from")
	if str(record.get("license", "")) == "":
		put.call(r.license, "no license recorded")
