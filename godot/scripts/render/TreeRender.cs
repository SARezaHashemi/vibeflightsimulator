using System;
using System.Collections.Generic;
using Godot;

/**
 * Tree renderer.
 *
 * The old procedural tree meshes are gone. Each authored GLB variant is
 * instanced through MultiMeshes: every mesh part under the variant node gets
 * its own MultiMesh, so the imported geometry, compressed attributes,
 * materials and the textured tree's leaf cards survive untouched.
 *
 * Placement, size and collision live in TreeGen.cs.
 */
public class TreeRender
{
    /** One imported mesh part of a variant, drawn through its own MultiMesh. */
    private class Part
    {
        public MultiMesh Multi;
        public Transform3D Local; // part space -> imported scene space
    }

    private class VariantRender
    {
        public readonly List<Part> Parts = new();
    }

    private readonly Node3D _root;
    private readonly VariantRender[] _variants = new VariantRender[TreeGen.VARIANTS.Length];

    public TreeRender(Node3D root)
    {
        _root = root;

        for (int i = 0; i < TreeGen.VARIANTS.Length; i++)
            _variants[i] = BuildVariant(TreeGen.VARIANTS[i]);
    }

    /** World transform of a node inside a scene that is not in the tree yet. */
    private static Transform3D WorldTransform(Node node, Node sceneRoot)
    {
        var chain = new List<Node3D>();
        Node current = node;
        while (current != null)
        {
            if (current is Node3D node3D) chain.Add(node3D);
            if (current == sceneRoot) break;
            current = current.GetParent();
        }

        Transform3D transform = Transform3D.Identity;
        for (int i = chain.Count - 1; i >= 0; i--)
            transform = transform * chain[i].Transform;
        return transform;
    }

    private static void CollectMeshes(Node node, List<MeshInstance3D> output)
    {
        if (node is MeshInstance3D instance && instance.Mesh != null) output.Add(instance);
        foreach (Node child in node.GetChildren()) CollectMeshes(child, output);
    }

    /**
     * Instantiate one authored tree and give every mesh part its own
     * MultiMesh. The part's transform in the imported scene's space is stored
     * so instances can be placed in the world with the tree's scale and spin.
     */
    private VariantRender BuildVariant(TreeGen.Variant variant)
    {
        var packed = ResourceLoader.Load<PackedScene>(variant.GlbPath);
        if (packed == null)
        {
            GD.PushError($"Tree model missing: {variant.GlbPath}");
            return null;
        }

        Node scene = packed.Instantiate();
        Node tree = scene.FindChild(variant.NodeName, true, false);
        if (tree == null)
        {
            GD.PushError($"Tree variant '{variant.NodeName}' not found in {variant.GlbPath}");
            scene.Free();
            return null;
        }

        // NativeHeight/NativeRadius are measured in the imported scene's
        // space, so keep every part transform in that same space (including
        // the GLB's own root scale).
        var meshes = new List<MeshInstance3D>();
        CollectMeshes(tree, meshes);

        var render = new VariantRender();
        foreach (MeshInstance3D instance in meshes)
        {
            Mesh mesh = instance.Mesh;
            if (mesh is ArrayMesh arrayMesh)
            {
                // Own the mesh so the imported materials can be tuned without
                // touching the shared resource. Geometry stays as imported.
                arrayMesh = (ArrayMesh)arrayMesh.Duplicate();
                for (int surface = 0; surface < arrayMesh.GetSurfaceCount(); surface++)
                    arrayMesh.SurfaceSetMaterial(surface, AdoptMaterial(arrayMesh.SurfaceGetMaterial(surface)));
                mesh = arrayMesh;
            }

            var multi = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = mesh,
                InstanceCount = 0,
            };

            var node = new MultiMeshInstance3D
            {
                Multimesh = multi,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            };

            _root.AddChild(node);
            render.Parts.Add(new Part
            {
                Multi = multi,
                Local = WorldTransform(instance, scene),
            });
        }

        scene.Free();

        if (render.Parts.Count == 0)
        {
            GD.PushError($"Tree variant '{variant.NodeName}' has no geometry");
            return null;
        }

        return render;
    }

    /**
     * Take ownership of the imported material. Instance colours carry the
     * per-tree shade, so vertex colour must multiply the albedo. Leaf cards
     * become alpha-scissored instead of blended so they sort correctly and
     * cast solid shadows.
     */
    private static BaseMaterial3D AdoptMaterial(Material source)
    {
        if (source is not BaseMaterial3D original)
        {
            return new StandardMaterial3D
            {
                AlbedoColor = new Color(0.28f, 0.45f, 0.22f),
                VertexColorUseAsAlbedo = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Roughness = 1f,
                Metallic = 0f,
            };
        }

        var material = (BaseMaterial3D)original.Duplicate();
        material.VertexColorUseAsAlbedo = true;
        material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        material.Metallic = 0f;
        material.Roughness = Mathf.Max(material.Roughness, 0.85f);

        if (material.Transparency != BaseMaterial3D.TransparencyEnum.Disabled)
        {
            material.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
            material.AlphaScissorThreshold = 0.35f;
        }

        return material;
    }

    /** Rebuild the instance buffers with the trees around the eye. */
    public void Update(Vector3 eye)
    {
        int variantCount = _variants.Length;
        int[] counts = new int[variantCount];
        int ci = Mathf.FloorToInt(eye.X / Config.CELL_SIZE);
        int cj = Mathf.FloorToInt(eye.Z / Config.CELL_SIZE);
        float maxSq = Config.TREE_MAX_DISTANCE * Config.TREE_MAX_DISTANCE;

        // First pass: count how many instances each variant needs.
        for (int gi = ci - Config.TREE_RANGE; gi <= ci + Config.TREE_RANGE; gi++)
        {
            for (int gj = cj - Config.TREE_RANGE; gj <= cj + Config.TREE_RANGE; gj++)
            {
                foreach (TreeGen.Tree tree in TreeGen.CellTrees(gi, gj))
                {
                    float dx = tree.X - eye.X, dz = tree.Z - eye.Z;
                    if (dx * dx + dz * dz > maxSq) continue;
                    counts[tree.Variant]++;
                }
            }
        }

        for (int i = 0; i < variantCount; i++)
        {
            VariantRender render = _variants[i];
            if (render == null) continue;
            foreach (Part part in render.Parts) part.Multi.InstanceCount = counts[i];
        }

        // Second pass: fill the buffers.
        int[] cursor = new int[variantCount];
        for (int gi = ci - Config.TREE_RANGE; gi <= ci + Config.TREE_RANGE; gi++)
        {
            for (int gj = cj - Config.TREE_RANGE; gj <= cj + Config.TREE_RANGE; gj++)
            {
                foreach (TreeGen.Tree tree in TreeGen.CellTrees(gi, gj))
                {
                    float dx = tree.X - eye.X, dz = tree.Z - eye.Z;
                    if (dx * dx + dz * dz > maxSq) continue;

                    VariantRender render = _variants[tree.Variant];
                    if (render == null) continue;

                    TreeGen.Variant variant = TreeGen.VARIANTS[tree.Variant];
                    float scale = tree.Height / variant.NativeHeight;
                    var basis = new Basis(Vector3.Up, tree.Spin)
                        * Basis.FromScale(new Vector3(scale * tree.Width, scale, scale * tree.Width));
                    var treeTransform = new Transform3D(basis, new Vector3(tree.X, tree.Ground, tree.Z));

                    int instance = cursor[tree.Variant]++;
                    foreach (Part part in render.Parts)
                    {
                        part.Multi.SetInstanceTransform(instance, treeTransform * part.Local);
                        part.Multi.SetInstanceColor(
                            instance,
                            new Color(tree.Shade, tree.Shade, tree.Shade));
                    }
                }
            }
        }
    }
}
