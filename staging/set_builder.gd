extends Node3D
## Greybox and set-dressing helpers for building a place in code. Units are metres.
## A game extends this and adds its own palette; materials are cached per tint and glow.
var mats := {}
var random := RandomNumberGenerator.new()

func group(parent: Node3D, at: Vector3) -> Node3D:
	var node := Node3D.new()
	parent.add_child(node)
	node.position = at
	return node

func piece(parent: Node3D, mesh: Mesh, at: Vector3, tint: Color, glow := 0.0) -> MeshInstance3D:
	var key := Vector2i(tint.to_rgba32(), roundi(glow * 100))
	if not mats.has(key):
		var mat := StandardMaterial3D.new()
		mat.albedo_color = tint
		mat.roughness = 0.84
		if glow > 0:
			mat.emission_enabled = true
			mat.emission = tint
			mat.emission_energy_multiplier = glow
		mats[key] = mat
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = mats[key]
	parent.add_child(mi)
	mi.position = at
	return mi

func box(parent: Node3D, at: Vector3, size: Vector3, tint: Color, glow := 0.0) -> MeshInstance3D:
	var mesh := BoxMesh.new()
	mesh.size = size
	return piece(parent, mesh, at, tint, glow)

func round_piece(parent: Node3D, at: Vector3, size: Vector3, tint: Color, glow := 0.0) -> MeshInstance3D:
	var mesh := SphereMesh.new()
	mesh.radial_segments = 12
	mesh.rings = 6
	var mi := piece(parent, mesh, at, tint, glow)
	mi.scale = size
	return mi

func post(parent: Node3D, at: Vector3, radius: float, h: float, tint: Color, top := -1.0, glow := 0.0) -> MeshInstance3D:
	var mesh := CylinderMesh.new()
	mesh.radial_segments = 12
	mesh.height = h
	mesh.bottom_radius = radius
	mesh.top_radius = radius if top < 0 else top
	return piece(parent, mesh, at, tint, glow)

func rod(parent: Node3D, a: Vector3, b: Vector3, r: float, tint: Color) -> void:
	var part := post(parent, (a+b)*0.5, r, a.distance_to(b), tint)
	part.quaternion = Quaternion(Vector3.UP, a.direction_to(b))

func light(parent: Node3D, at: Vector3, tint: Color, energy: float, reach: float) -> OmniLight3D:
	var lamp := OmniLight3D.new()
	lamp.light_color = tint
	lamp.light_energy = energy
	lamp.omni_range = reach
	parent.add_child(lamp)
	lamp.position = at
	return lamp
