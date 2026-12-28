extends Node
## Exporte la v0.5 (Godot) vers des formats neutres : catalogue en JSON, meubles et décors en GLB.
## S'utilise dans une copie du projet Godot, dans son dossier tests : --exporter=<dossier>, et au besoin meubles_seuls ou vehicules_seuls.

var main: ClientMain
var out := ""


func _ready() -> void:
	run()


func run() -> void:
	await get_tree().create_timer(0.5).timeout
	out = Args.parse().exporter
	if "meubles_seuls" in OS.get_cmdline_user_args():
		DirAccess.make_dir_recursive_absolute(out + "/meubles")
		furniture()
		print("EXPORT terminé")
		get_tree().quit()
		return
	if "vehicules_seuls" in OS.get_cmdline_user_args():
		vehicles()
		print("EXPORT terminé")
		get_tree().quit()
		return
	for d in ["", "/meubles", "/salles"]:
		DirAccess.make_dir_recursive_absolute(out + d)
	data()
	furniture()
	for id: String in Catalog.ROOMS:
		room(id, {"id": id, "items": items_of(id)})
	for i in Catalog.FLOORS.size():
		room("maison_%d" % i, {"id": "home:x", "items": [], "home": {"floor": i, "wall": i}})
	vehicles()
	print("EXPORT terminé")
	get_tree().quit()


func items_of(id: String) -> Array:
	var l := []
	for o: Array in Catalog.ROOMS[id].objects:
		l.append({"uid": l.size() + 1, "item": o[0], "x": o[1], "y": o[2], "rot": o[3]})
	return l


func plain(v: Variant) -> Variant:
	if v is Color:
		return v.to_html(v.a < 1.0)
	if v is Vector2 or v is Vector2i:
		return [v.x, v.y]
	if v is Vector3 or v is Vector3i:
		return [v.x, v.y, v.z]
	if v is Rect2 or v is Rect2i:
		return [v.position.x, v.position.y, v.size.x, v.size.y]
	if v is Array:
		return v.map(plain)
	if v is Dictionary:
		var d := {}
		for k: Variant in v:
			d[str(k)] = plain(v[k])
		return d
	return v


func save(name: String, v: Variant) -> void:
	FileAccess.open("%s/%s.json" % [out, name], FileAccess.WRITE).store_string(JSON.stringify(plain(v), " ", false))


func constants(s: Script) -> Dictionary:
	var d := {}
	var m := s.get_script_constant_map()
	for k: String in m:
		if not m[k] is Object:
			d[k] = m[k]
	return d


func data() -> void:
	var c := constants(load("res://src/shared/catalog.gd"))
	c["DEFAULT_LOOK"] = Catalog.default_look()
	save("catalogue", c)
	save("vehicules", constants(load("res://src/shared/car_rules.gd")))
	var kinds := []
	for y in CityPlan.SIZE:
		var line := ""
		for x in CityPlan.SIZE:
			line += CityPlan.kind(x, y).left(1)  # r l w g p
		kinds.append(line)
	save("ville", {"kinds": kinds, "marks": CityPlan.marks()})
	save("textes", {"errors": Game.ERRORS})
	var seats := {}
	for id: String in Catalog.FURNITURE:
		if Catalog.FURNITURE[id].get("seat", false):
			seats[id] = Furniture3D.seat_shape(id)
	save("sieges", seats)


# --- Maillages -------------------------------------------------------------------------------

func mat_name(m: Material) -> String:
	for k: String in Mat3D._cache:
		if Mat3D._cache[k] == m:
			return k
	return "plastic"


## Ajoute une surface à un paquet {matériau: [sommets, normales, couleurs, indices]}.
func add(pack: Dictionary, mesh: Mesh, t: Transform3D, tint := Color.WHITE, force := "") -> void:
	for s in mesh.get_surface_count():
		var id := force if force != "" else mat_name(mesh.surface_get_material(s))
		if not pack.has(id):
			pack[id] = [PackedVector3Array(), PackedVector3Array(), PackedColorArray(), PackedInt32Array()]
		var a := mesh.surface_get_arrays(s)
		var v: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
		var n: PackedVector3Array = a[Mesh.ARRAY_NORMAL]
		var p: Array = pack[id]
		var first: int = p[0].size()
		var nb := t.basis.inverse().transposed()
		for i in v.size():
			p[0].append(t * v[i])
			p[1].append((nb * n[i]).normalized())
			p[2].append((a[Mesh.ARRAY_COLOR][i] if a[Mesh.ARRAY_COLOR] != null else Color.WHITE) * tint)
		if a[Mesh.ARRAY_INDEX] != null:
			for i: int in a[Mesh.ARRAY_INDEX]:
				p[3].append(first + i)
		else:
			for i in v.size():
				p[3].append(first + i)


func write(path: String, groups: Dictionary) -> void:
	var root := Node3D.new()
	root.name = "racine"
	var mats := {}
	for g: String in groups:
		var mesh := ArrayMesh.new()
		for id: String in groups[g]:
			var p: Array = groups[g][id]
			var a := []
			a.resize(Mesh.ARRAY_MAX)
			a[Mesh.ARRAY_VERTEX] = p[0]
			a[Mesh.ARRAY_NORMAL] = p[1]
			a[Mesh.ARRAY_COLOR] = p[2]
			a[Mesh.ARRAY_INDEX] = p[3]
			mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a, [], {}, Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE)
			if not mats.has(id):
				mats[id] = StandardMaterial3D.new()
				mats[id].resource_name = id
				mats[id].vertex_color_use_as_albedo = true
			mesh.surface_set_material(mesh.get_surface_count() - 1, mats[id])
		var m := MeshInstance3D.new()
		m.name = g
		m.mesh = mesh
		root.add_child(m)
		m.owner = root
	var doc := GLTFDocument.new()
	var st := GLTFState.new()
	if doc.append_from_scene(root, st) != OK or doc.write_to_filesystem(st, path) != OK:
		push_error("Export impossible : " + path)
	root.free()


func furniture() -> void:
	for id: String in Catalog.FURNITURE:
		var f := Furniture3D.make(id, 0)
		add_child(f)
		var groups := {"corps": {}}
		add(groups.corps, f._mesh.mesh, Transform3D.IDENTITY)
		# Voitures exposées, enseignes et éléments animés : posés par Unity (Meuble.Extras).
		write("%s/meubles/%s.glb" % [out, id], groups)
		f.free()


func room(name: String, snap: Dictionary) -> void:
	var r := Room3D.new()
	add_child(r)
	r._snapshot = snap
	r.size = Vector2i(Catalog.HOME_SIZE, Catalog.HOME_SIZE) if snap.has("home") else Vector2i(Catalog.ROOMS[snap.id].size[0], Catalog.ROOMS[snap.id].size[1])
	r.outdoor = not snap.has("home") and Catalog.ROOMS[snap.id].outdoor
	r.rebuild_static()
	var groups := {}
	var into := func(g: String) -> Dictionary:
		if not groups.has(g):
			groups[g] = {}
		return groups[g]
	var walls := r._walls.map(func(w: Array) -> Node: return w[0])
	var clouds := r._clouds.map(func(c: Array) -> Node: return c[0])
	var tiles := r._dance.map(func(d: Array) -> Material: return d[0])
	for n: Node in r._static.find_children("*", "GeometryInstance3D", true, false):
		if n is MultiMeshInstance3D:
			var mm: MultiMesh = n.multimesh
			if mm.mesh.surface_get_material(0) is ShaderMaterial and mm.mesh.get_surface_count() == 1:
				continue  # herbe : semée dans Unity
			for i in mm.instance_count:
				add(into.call("sol"), mm.mesh, mm.get_instance_transform(i), mm.get_instance_color(i))
		elif n in walls:
			add(into.call("mur_%d" % walls.find(n)), n.mesh, r.global_transform.affine_inverse() * n.global_transform)
		elif n.get_parent() is Node3D and n.get_parent() != r._static and not r.outdoor:
			add(into.call("bas_%d" % n.get_parent().get_index()), n.mesh, r.global_transform.affine_inverse() * n.global_transform)
		elif n in clouds:
			add(into.call("nuage_%d" % clouds.find(n)), n.mesh, Transform3D.IDENTITY)
		elif n is MeshInstance3D and not n.material_override in tiles:
			add(into.call("sol"), n.mesh, r.global_transform.affine_inverse() * n.global_transform)
	write("%s/salles/%s.glb" % [out, name], groups)
	var grass := []
	if r.outdoor:
		var painter := FloorNode.new()
		painter.room = snap
		painter.size = r.size
		var style: String = Catalog.ROOMS[snap.id].floor
		for x in r.size.x:
			for y in r.size.y:
				if style == "city":
					if CityPlan.kind(x, y) == "grass":
						grass.append([x, y])
				else:
					var col := painter._tile_color(style, x, y)
					if col.g > col.r:
						grass.append([x, y])
		painter.free()
	save("salles/" + name, {"grass": grass, "clouds": r._clouds.map(func(c: Array) -> Array: return [c[1], c[2], c[3]])})
	r.free()


# --- Véhicules -------------------------------------------------------------------------------

## Une pièce telle quelle : sommets, normales, couleurs (alpha : part de peinture), rugosité et métal, sorte d'optique.
func keep(mesh: ArrayMesh, mats: Dictionary) -> ArrayMesh:
	var o := ArrayMesh.new()
	for s in mesh.get_surface_count():
		var from := mesh.surface_get_material(s)
		var id: String = from.shader.resource_path.get_file().get_basename() if from is ShaderMaterial else "vehicle"
		var a := mesh.surface_get_arrays(s)
		var b := []
		b.resize(Mesh.ARRAY_MAX)
		for k: int in [Mesh.ARRAY_VERTEX, Mesh.ARRAY_NORMAL, Mesh.ARRAY_COLOR, Mesh.ARRAY_TEX_UV, Mesh.ARRAY_TEX_UV2, Mesh.ARRAY_INDEX]:
			b[k] = a[k]
		o.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, b)
		if not mats.has(id):
			mats[id] = StandardMaterial3D.new()
			mats[id].resource_name = id
			mats[id].vertex_color_use_as_albedo = true
		o.surface_set_material(s, mats[id])
	return o


func vehicles() -> void:
	DirAccess.make_dir_recursive_absolute(out + "/vehicules")
	for id: String in CarRules.CARS:
		vehicle(id, CarStore.model(id))
	var parts := {"rampe": CarParts.ramp(), "rampe_bus": CarParts.bus_ramp(1.3, 1.1)}
	pieces("pieces", parts)
	save("vehicules/chocs", {"CUTS": quads(CarDamage.CUTS), "WIDTHS": CarDamage.WIDTHS})


func quads(d: Dictionary) -> Dictionary:
	var o := {}
	for k: String in d:
		o[k] = [d[k].x, d[k].y, d[k].z, d[k].w]
	return o


func pieces(name: String, parts: Dictionary) -> void:
	var root := Node3D.new()
	root.name = "racine"
	var mats := {}
	for k: String in parts:
		var m := MeshInstance3D.new()
		m.name = k
		m.mesh = keep(parts[k], mats)
		root.add_child(m)
		m.owner = root
	var doc := GLTFDocument.new()
	var st := GLTFState.new()
	if doc.append_from_scene(root, st) != OK or doc.write_to_filesystem(st, "%s/vehicules/%s.glb" % [out, name]) != OK:
		push_error("Export impossible : " + name)
	root.free()


func vehicle(id: String, m: CarModel) -> void:
	var parts := {}
	# Deux roues semblables ne sont écrites qu'une fois.
	var into := func(base: String, l: Array) -> Array:
		var names := []
		var seen := {}
		for x: ArrayMesh in l:
			if x == null:
				names.append("")
				continue
			if not seen.has(x):
				seen[x] = "%s_%d" % [base, seen.size()]
				parts[seen[x]] = x
			names.append(seen[x])
		return names
	for k: Array in [["corps", m.body], ["loin", m.far], ["vitres", m.glass], ["volant", m.helm]]:
		if k[1] != null:
			parts[k[0]] = k[1]
	var q := m.helm_at.basis.get_rotation_quaternion()
	var d := {
		"kind": m.kind, "size": m.size, "radius": m.radius, "paintable": m.paintable, "notes": m.notes,
		"wheels": into.call("roue", m.wheels), "veils": into.call("voile", m.veils), "calipers": into.call("etrier", m.calipers), "doors": into.call("porte", m.doors),
		"hubs": m.hubs, "lamps": m.lamps, "mounts": m.mounts, "turns": m.turns, "places": m.places, "seat": m.seat,
		"helm_at": {"p": m.helm_at.origin, "q": [q.x, q.y, q.z, q.w], "s": m.helm_at.basis.get_scale().x},
	}
	pieces(id, parts)
	save("vehicules/" + id, d)
	print("VEHICULE ", id, " ", m.kind, " pièces ", parts.keys(), " triangles ", m.body.get_faces().size() / 3)
