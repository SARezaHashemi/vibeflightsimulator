# 3D model assets

All authored 3D models in this project are **binary glTF 2.0 (`.glb`)**. The
Godot project imports them directly as reusable `PackedScene`s — no conversion
step, no sidecar files and no external tools are needed to use an asset.

## Hard rules

| Rule | Detail |
| --- | --- |
| One format | Only `.glb` belongs here. `.gltf`, `.fbx`, `.obj`, `.dae`, `.blend`, `.stl`, `.ply`, `.usd` and other interchange formats are rejected. |
| Self-contained | Textures, materials and animation data live inside the GLB. No `.bin`, `.png` or `.ktx` sidecars. |
| Godot 4 | Export from glTF 2.0 with Y up, **−Z forward**, 1 unit = 1 metre, applied transforms and positive scale. |
| Animation | Keep skeletons, skins and animation clips. Name clips in the exporter (`idle`, `gear_down`, `prop_spin`, …). |
| Reusable | Import as a scene. Instance the `.glb` directly, or wrap it in `res://scenes/models/` when it needs collision, scripts or overrides. |
| No tool dependency | Godot imports the file as-is; authoring software is not part of the build or runtime. |

`project.godot` sets the glTF importer defaults so every model is imported the
same way:

```ini
[importer_defaults]

scene={
"animation/import": true,
"gltf/embedded_image_handling": 2
}
```

`2` selects *Embed as Basis Universal*: embedded textures stay inside the
imported resource instead of being extracted as `.png` files next to the model,
and `animation/import` guarantees animation tracks are imported.

## Layout

```
assets/models/
├── aircraft/    flyable aircraft and their parts
├── airfield/    hangars, towers, windsocks, runway furniture
├── city/        buildings, street furniture
├── nature/      trees, rocks, vegetation
└── props/       shared small objects
```

Group a family in its own folder when it has variants:

```
assets/models/nature/trees/spruce.glb
assets/models/nature/trees/birch.glb
```

- Use lowercase `snake_case` names: `control_tower.glb`, not `ControlTower-v2.GLB`.
- Name one asset per file. Do not put a whole level in one GLB.
- Keep the folder tree shallow; two levels below `assets/models/` is enough.
- Do not store Blender files or reference images here. Only runtime assets.

## Adding a model

1. Export from the authoring tool as **glTF 2.0 Binary (`.glb`)** with
   materials and textures embedded, animations enabled and transforms applied.
2. Drop it in the matching `assets/models/<category>/` folder.
3. Validate it (from the `godot/` directory):

   ```sh
   python3 tools/check_glb.py
   ```

4. Import in Godot (`godot-mono-rc --headless --import`, or just open the
   editor). Commit the generated `.glb.import` file; `.godot/` stays ignored.
5. Use it:
   - **Directly:** instance `res://assets/models/.../model.glb` in a scene.
   - **Wrapper (recommended when adding gameplay):** create
     `res://scenes/models/<name>.tscn` that instances the GLB and adds a
     `StaticBody3D`/`CollisionShape3D`, script or material overrides. Never
     duplicate the imported meshes into the wrapper.

## The aircraft asset

The flyable aircraft is a lightweight low-poly F-4 Phantom II:
`aircraft/f4_phantom_low_poly.glb`. `AircraftModel` instances it at runtime.
The model is authored nose-down −Z in the sim's body space (+X right, +Y up),
with its origin on the wheel contact plane. It is 7.12 m long, so the loader
scales it 2.7× to the real F-4's 19.2 m and mirrors X to correct the inward
normals produced by the GLB's mirrored node chain.

The landing gear is animated, not baked: the GLB carries `landing_out` and
`landing_in` clips, and `AircraftModel` plays the matching clip when the
simulated gear is lowered or raised. It also carries the control-surface clips
(`ailerons_*`, `flaps_*`, `spoilers_*`, `stabilizer_*`, `elecators_*`) for
future use. There are no skin variants; the airframe is one paint scheme.
The file is licensed CC-BY-4.0 by Artbor (Sketchfab); attribution belongs in
the GLB's `asset.extras` and the project docs.

## Scale, axes and materials

Models are authored for a **1 m grid**, standing on the XZ plane with their
origin at the base (or at the centre of mass for aircraft), facing −Z. The
aircraft model's body space (+X right, +Y up, −Z nose) is the reference.

The world's terrain, water, trees, city and clouds are flat-shaded,
vertex-coloured geometry generated at runtime; imported models are lit,
textured PBR. New assets fit best when they:

- use simple PBR materials, metallic = 0 and high roughness for painted
  surfaces;
- keep texture resolution modest (1024² or less; 256² is usually enough) and
  use nearest filtering for pixel-art textures;
- stay in the low thousands of triangles for props and below ~20k for the
  aircraft;
- avoid negative scale, non-uniform node scale and deep node hierarchies.

## What the validator checks

`tools/check_glb.py` uses only the Python standard library. It verifies the GLB
container (magic, version 2, chunk layout, declared length), that all buffers
and images are embedded rather than referenced by URI, that the JSON declares
glTF 2.0, and that animation channels and skin joints point at valid nodes. It
prints mesh, triangle, texture, animation and skin counts, and flags forbidden
formats and texture sidecars in the tree.

It is a convenience gate, not a replacement for a real import: Godot remains
the source of truth for whether a model works.

## Code-generated geometry

The aircraft is loaded from the committed GLB through `AircraftModel.cs`.
Terrain, water, runways, streets, trees and clouds are generated at runtime by
`scripts/render/`; they are not imported assets and are not affected by this
pipeline. Anything authored outside the project — a detailed tree, a hangar, a
different aircraft — is a GLB under `assets/models/`.
