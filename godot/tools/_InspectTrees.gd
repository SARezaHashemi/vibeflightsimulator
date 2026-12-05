extends SceneTree

func walk(n: Node, depth: int, xf: Transform3D) -> void:
	var local := xf
	if n is Node3D:
		local = xf * (n as Node3D).transform
	var line := "  ".repeat(depth) + n.name + " [" + n.get_class() + "]"
	if n is MeshInstance3D:
		var mi := n as MeshInstance3D
		if mi.mesh:
			line += " mesh=" + str(mi.mesh.get_class()) + " surfaces=" + str(mi.mesh.get_surface_count())
			for i in mi.mesh.get_surface_count():
				var mat := mi.mesh.surface_get_material(i)
				line += " mat" + str(i) + "=" + (mat.resource_name if mat else "null")
				if mat is BaseMaterial3D:
					var bm := mat as BaseMaterial3D
					line += "(albedo=" + str(bm.albedo_color) + ",tex=" + str(bm.albedo_texture != null) + ",trans=" + str(bm.transparency) + ",cull=" + str(bm.cull_mode) + ")"
			line += " aabb=" + str(mi.get_aabb()) + " globalAABB=" + str(Transform3D(local.basis, local.origin) * mi.get_aabb())
	print(line)
	for c in n.get_children():
		walk(c, depth + 1, local)

func _init() -> void:
	for p in ["res://assets/models/nature/low_poly_tree_set.glb", "res://assets/models/nature/tree_low_poly_lowpoly.glb"]:
		print("==== ", p)
		var ps: PackedScene = load(p)
		var root := ps.instantiate()
		walk(root, 0, Transform3D.IDENTITY)
		root.free()
	quit()
