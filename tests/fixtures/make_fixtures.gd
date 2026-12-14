extends SceneTree
## Writes the model fixtures for tests/asset_check_test.gd: one good blocky figure, one good prop,
## and figures that are each wrong in one way (budgets are tested by tightening the rules). Everything is built here from boxes, so the files
## are original and CC0. Re-run only if the fixtures need to change:
##   godot --headless --path <project> -s res://addons/gamekit/tests/fixtures/make_fixtures.gd -- OUT_DIR

## Bone, parent, head position (metres). Names as the kit's autorig makes them.
const RIG := [
	["Hips", "", Vector3(0, 0.95, 0)], ["Spine", "Hips", Vector3(0, 1.08, 0)], ["Chest", "Spine", Vector3(0, 1.25, 0)],
	["Neck", "Chest", Vector3(0, 1.45, 0)], ["Head", "Neck", Vector3(0, 1.53, 0)],
	["LeftUpperArm", "Chest", Vector3(0.2, 1.42, 0)], ["LeftLowerArm", "LeftUpperArm", Vector3(0.45, 1.42, 0)], ["LeftHand", "LeftLowerArm", Vector3(0.68, 1.42, 0)],
	["RightUpperArm", "Chest", Vector3(-0.2, 1.42, 0)], ["RightLowerArm", "RightUpperArm", Vector3(-0.45, 1.42, 0)], ["RightHand", "RightLowerArm", Vector3(-0.68, 1.42, 0)],
	["LeftUpperLeg", "Hips", Vector3(0.1, 0.92, 0)], ["LeftLowerLeg", "LeftUpperLeg", Vector3(0.1, 0.5, 0)], ["LeftFoot", "LeftLowerLeg", Vector3(0.1, 0.08, 0.02)],
	["RightUpperLeg", "Hips", Vector3(-0.1, 0.92, 0)], ["RightLowerLeg", "RightUpperLeg", Vector3(-0.1, 0.5, 0)], ["RightFoot", "RightLowerLeg", Vector3(-0.1, 0.08, 0.02)],
]
## Box per bone: bone, size, centre.
const BOXES := [
	["Hips", Vector3(0.34, 0.2, 0.2), Vector3(0, 0.98, 0)], ["Chest", Vector3(0.38, 0.42, 0.22), Vector3(0, 1.25, 0)],
	["Head", Vector3(0.22, 0.26, 0.24), Vector3(0, 1.66, 0.01)],
	["LeftUpperArm", Vector3(0.25, 0.09, 0.09), Vector3(0.33, 1.42, 0)], ["LeftLowerArm", Vector3(0.23, 0.08, 0.08), Vector3(0.56, 1.42, 0)],
	["RightUpperArm", Vector3(0.25, 0.09, 0.09), Vector3(-0.33, 1.42, 0)], ["RightLowerArm", Vector3(0.23, 0.08, 0.08), Vector3(-0.56, 1.42, 0)],
	["LeftUpperLeg", Vector3(0.13, 0.42, 0.13), Vector3(0.1, 0.71, 0)], ["LeftLowerLeg", Vector3(0.11, 0.42, 0.11), Vector3(0.1, 0.29, 0)],
	["LeftFoot", Vector3(0.11, 0.08, 0.22), Vector3(0.1, 0.04, 0.05)],
	["RightUpperLeg", Vector3(0.13, 0.42, 0.13), Vector3(-0.1, 0.71, 0)], ["RightLowerLeg", Vector3(0.11, 0.42, 0.11), Vector3(-0.1, 0.29, 0)],
	["RightFoot", Vector3(0.11, 0.08, 0.22), Vector3(-0.1, 0.04, 0.05)],
]


func _init() -> void:
	var out: String = OS.get_cmdline_user_args()[0] if OS.get_cmdline_user_args().size() > 0 else "res://addons/gamekit/tests/fixtures"
	var made := {
		"figure_ok": figure({}),
		"figure_bad_bone": figure({"rename": ["Head", "Skull"]}),
		"figure_no_walk": figure({"drop_clip": "walk-loop"}),
		"figure_giant": figure({"scale": 100.0}),
		"figure_backwards": figure({"turn": PI}),
		"figure_floating": figure({"lift": 0.6}),
		"figure_no_material": figure({"no_material": true}),
		"crate_ok": crate(),
	}
	for name in made:
		var doc := GLTFDocument.new()
		var state := GLTFState.new()
		var err := doc.append_from_scene(made[name], state)
		if err == OK:
			err = doc.write_to_filesystem(state, out.path_join(name + ".glb"))
		print("%s %s" % [name, error_string(err)])
		var f := FileAccess.open(out.path_join(name + ".glb.asset.json"), FileAccess.WRITE)
		f.store_string(JSON.stringify({"source": "gamekit tests/fixtures/make_fixtures.gd (built from boxes)", "license": "CC0-1.0", "author": "gamekit"}, "\t") + "\n")
		made[name].free()
	quit()


func texture(size: int, tint: Color) -> ImageTexture:
	var img := Image.create(size, size, false, Image.FORMAT_RGB8)
	img.fill(tint)
	return ImageTexture.create_from_image(img)


func figure(opt: Dictionary) -> Node3D:
	var root := Node3D.new()
	root.name = "Figure"
	# Scale, turn and lift are baked into bones and vertices: Godot's glTF export keeps no
	# transform on the skeleton node.
	var xf := Transform3D(Basis(Vector3.UP, opt.get("turn", 0.0)).scaled(Vector3.ONE * opt.get("scale", 1.0)), Vector3(0, opt.get("lift", 0.0), 0))
	var sk := Skeleton3D.new()
	sk.name = "Skeleton3D"
	root.add_child(sk)
	sk.owner = root
	var names: Array = RIG.map(func(x): return x[0])
	var heads := {}
	for b in RIG:
		heads[b[0]] = xf * b[2]
	for b in RIG:
		var name: String = b[0]
		if opt.has("rename") and name == opt.rename[0]:
			name = opt.rename[1]
		var i := sk.add_bone(name)
		if b[1] != "":
			sk.set_bone_parent(i, names.find(b[1]))
			sk.set_bone_rest(i, Transform3D(Basis(), heads[b[0]] - heads[b[1]]))
		else:
			sk.set_bone_rest(i, Transform3D(Basis(), heads[b[0]]))
		sk.set_bone_pose(i, sk.get_bone_rest(i))
	var st := SurfaceTool.new()
	st.set_skin_weight_count(SurfaceTool.SKIN_4_WEIGHTS)
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for box in BOXES:
		var bone := names.find(box[0])
		var bm := BoxMesh.new()
		bm.size = box[1]
		var arrays := bm.get_mesh_arrays()
		var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
		var normals: PackedVector3Array = arrays[Mesh.ARRAY_NORMAL]
		var uvs: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV]
		for k in arrays[Mesh.ARRAY_INDEX]:
			st.set_normal(xf.basis.orthonormalized() * normals[k])
			st.set_uv(uvs[k])
			st.set_bones(PackedInt32Array([bone, 0, 0, 0]))
			st.set_weights(PackedFloat32Array([1, 0, 0, 0]))
			st.add_vertex(xf * (verts[k] + box[2]))
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = texture(16, Color("#b08a64"))
	if not opt.get("no_material", false):
		st.set_material(mat)
	var mesh := st.commit()
	var mi := MeshInstance3D.new()
	mi.name = "Body"
	mi.mesh = mesh
	sk.add_child(mi)
	mi.owner = root
	mi.skin = sk.create_skin_from_rest_transforms()
	mi.skeleton = NodePath("..")
	var ap := AnimationPlayer.new()
	ap.name = "AnimationPlayer"
	root.add_child(ap)
	ap.owner = root
	var lib := AnimationLibrary.new()
	for clip in [["idle-loop", "Spine", Vector3.RIGHT, 0.05], ["walk-loop", "LeftUpperLeg", Vector3.RIGHT, 0.5], ["talk-loop", "Head", Vector3.UP, 0.2], ["sit-loop", "RightUpperLeg", Vector3.RIGHT, 1.4]]:
		if clip[0] == opt.get("drop_clip", ""):
			continue
		var anim := Animation.new()
		anim.length = 1.0
		anim.loop_mode = Animation.LOOP_LINEAR
		var t := anim.add_track(Animation.TYPE_ROTATION_3D)
		anim.track_set_path(t, NodePath("Skeleton3D:" + clip[1]))
		for k in 3:
			anim.rotation_track_insert_key(t, k * 0.5, Quaternion(clip[2], clip[3] * (k % 2)))
		lib.add_animation(clip[0], anim)
	ap.add_animation_library("", lib)
	return root


func crate() -> Node3D:
	var root := Node3D.new()
	root.name = "Crate"
	var bm := BoxMesh.new()
	bm.size = Vector3(0.6, 0.5, 0.4)
	var mat := StandardMaterial3D.new()
	mat.albedo_texture = texture(32, Color("#7a5a3a"))
	bm.material = mat
	var mi := MeshInstance3D.new()
	mi.name = "Box"
	mi.mesh = bm
	mi.position.y = 0.25
	root.add_child(mi)
	mi.owner = root
	return root
