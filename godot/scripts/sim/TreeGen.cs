using System.Collections.Generic;
using Godot;

/**
 * Tree placement and collision.
 *
 * The trees themselves are authored GLB models (assets/models/nature). This
 * file only decides where a tree stands, which authored variant it uses, how
 * big it grows, and whether a moving aircraft hits it. Rendering lives in
 * TreeRender.cs, which builds one MultiMesh per authored variant.
 *
 * Every tree is generated deterministically from the integer cell it belongs
 * to, so the renderer and the flight model always agree on the same woods.
 */
public static class TreeGen
{
    /**
     * One authored tree variant. NativeHeight and NativeRadius are measured
     * in the GLB's own space (after its import transforms), so an instance
     * can be scaled to a chosen real-world height without changing the
     * silhouette. ScaleMin/Max turn those small authored props into
     * believable woodland trees; WidthMin/Max add crown variation.
     */
    public class Variant
    {
        public string GlbPath;
        public string NodeName;
        public float NativeHeight;
        public float NativeRadius;
        public float ScaleMin, ScaleMax;
        public float WidthMin, WidthMax;
        public float Weight;
    }

    private const string TreeSet = "res://assets/models/nature/low_poly_tree_set.glb";
    private const string BigTree = "res://assets/models/nature/tree_low_poly_lowpoly.glb";

    /** All authored trees. The order is the MultiMesh slot order. */
    public static readonly Variant[] VARIANTS =
    {
        /* Low Poly Tree Set — fifteen small stylised trees. */
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_01", NativeHeight = 1.636f, NativeRadius = 0.574f,
                ScaleMin = 5.0f, ScaleMax = 9.0f, WidthMin = 0.85f, WidthMax = 1.15f, Weight = 1.00f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_02", NativeHeight = 1.553f, NativeRadius = 0.703f,
                ScaleMin = 4.8f, ScaleMax = 8.5f, WidthMin = 0.85f, WidthMax = 1.15f, Weight = 1.00f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_04", NativeHeight = 1.388f, NativeRadius = 0.491f,
                ScaleMin = 5.5f, ScaleMax = 9.5f, WidthMin = 0.85f, WidthMax = 1.15f, Weight = 0.90f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_05", NativeHeight = 1.727f, NativeRadius = 0.802f,
                ScaleMin = 4.6f, ScaleMax = 8.2f, WidthMin = 0.85f, WidthMax = 1.12f, Weight = 0.90f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_06", NativeHeight = 1.829f, NativeRadius = 0.742f,
                ScaleMin = 4.6f, ScaleMax = 8.2f, WidthMin = 0.85f, WidthMax = 1.12f, Weight = 0.90f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_07", NativeHeight = 1.871f, NativeRadius = 0.519f,
                ScaleMin = 6.5f, ScaleMax = 10.5f, WidthMin = 0.82f, WidthMax = 1.05f, Weight = 1.10f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_08", NativeHeight = 1.941f, NativeRadius = 0.516f,
                ScaleMin = 6.5f, ScaleMax = 10.5f, WidthMin = 0.82f, WidthMax = 1.05f, Weight = 1.10f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_09", NativeHeight = 1.886f, NativeRadius = 0.517f,
                ScaleMin = 6.5f, ScaleMax = 10.5f, WidthMin = 0.82f, WidthMax = 1.05f, Weight = 1.10f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_10", NativeHeight = 1.257f, NativeRadius = 0.255f,
                ScaleMin = 5.0f, ScaleMax = 8.5f, WidthMin = 0.85f, WidthMax = 1.15f, Weight = 0.45f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_03", NativeHeight = 1.127f, NativeRadius = 0.254f,
                ScaleMin = 5.0f, ScaleMax = 8.5f, WidthMin = 0.85f, WidthMax = 1.15f, Weight = 0.45f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_11", NativeHeight = 1.113f, NativeRadius = 0.159f,
                ScaleMin = 4.5f, ScaleMax = 7.5f, WidthMin = 0.85f, WidthMax = 1.15f, Weight = 0.35f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_12", NativeHeight = 0.665f, NativeRadius = 0.388f,
                ScaleMin = 6.0f, ScaleMax = 10.0f, WidthMin = 0.90f, WidthMax = 1.15f, Weight = 0.30f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_13", NativeHeight = 0.604f, NativeRadius = 0.274f,
                ScaleMin = 6.0f, ScaleMax = 10.0f, WidthMin = 0.90f, WidthMax = 1.15f, Weight = 0.25f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_14", NativeHeight = 0.859f, NativeRadius = 0.419f,
                ScaleMin = 6.0f, ScaleMax = 10.0f, WidthMin = 0.90f, WidthMax = 1.15f, Weight = 0.35f },
        new() { GlbPath = TreeSet, NodeName = "Lowpoly_Tree_15", NativeHeight = 1.920f, NativeRadius = 0.736f,
                ScaleMin = 5.0f, ScaleMax = 8.8f, WidthMin = 0.85f, WidthMax = 1.12f, Weight = 1.00f },

        /* Tree low poly — two detailed, textured trees. */
        new() { GlbPath = BigTree, NodeName = "Tree 1", NativeHeight = 8.994f, NativeRadius = 3.060f,
                ScaleMin = 1.35f, ScaleMax = 2.45f, WidthMin = 0.90f, WidthMax = 1.10f, Weight = 1.00f },
        new() { GlbPath = BigTree, NodeName = "Tree 2", NativeHeight = 8.480f, NativeRadius = 2.543f,
                ScaleMin = 1.40f, ScaleMax = 2.55f, WidthMin = 0.90f, WidthMax = 1.10f, Weight = 0.90f },
    };

    private static readonly double WeightTotal;

    static TreeGen()
    {
        double total = 0;
        foreach (Variant variant in VARIANTS) total += variant.Weight;
        WeightTotal = total;
    }

    public class Tree
    {
        public float X, Z, Ground;
        public int Variant;
        public float Height;
        public float Width;
        public float Shade;
        public float Spin;
        public float Radius; // horizontal crown radius used by the swept strike test
    }

    private static readonly List<Tree> Empty = new();
    private static readonly Dictionary<long, List<Tree>> Cells = new();

    private static long CellKey(int gi, int gj) => ((long)gi << 32) ^ (uint)gj;

    /** Weighted choice of an authored variant from a deterministic hash. */
    private static int PickVariant(double roll)
    {
        double target = roll * WeightTotal;
        double running = 0;
        for (int i = 0; i < VARIANTS.Length; i++)
        {
            running += VARIANTS[i].Weight;
            if (target < running) return i;
        }
        return VARIANTS.Length - 1;
    }

    private static bool IsWoods(int gi, int gj)
    {
        // Coarse woodland blocks, with a finer hash to fray their edges into
        // copses and hedgerows instead of hard squares.
        int bi = Mathf.FloorToInt(gi / 7f);
        int bj = Mathf.FloorToInt(gj / 7f);
        if (WorldSim.Hash(bi, bj, 11) <= 1 - Config.TREE_PATCH) return false;
        return WorldSim.Hash(Mathf.FloorToInt(gi / 2f), Mathf.FloorToInt(gj / 2f), 12) > 0.18;
    }

    private static List<Tree> GenerateCell(int gi, int gj)
    {
        bool woods = IsWoods(gi, gj);
        double density = woods ? Config.TREE_WOODS_DENSITY : Config.TREE_SCATTER_DENSITY;
        if (WorldSim.Hash(gi, gj, 1) > density) return Empty;

        int count = woods
            ? 2 + Mathf.FloorToInt((float)WorldSim.Hash(gi, gj, 2) * 4)   // 2–5 in a wood
            : 1 + (WorldSim.Hash(gi, gj, 3) < 0.35 ? 1 : 0);              // lone tree, sometimes a pair

        var trees = new List<Tree>(count);
        for (int n = 0; n < count; n++)
        {
            int s = n * 9;
            float x = (gi + 0.08f + 0.84f * (float)WorldSim.Hash(gi, gj, 20 + s)) * Config.CELL_SIZE;
            float z = (gj + 0.08f + 0.84f * (float)WorldSim.Hash(gi, gj, 21 + s)) * Config.CELL_SIZE;

            float ground = WorldSim.TerrainHeight(x, z);
            if (ground < Config.TREE_MIN_GROUND || ground > Config.TREE_MAX_GROUND) continue;

            // Keep every runway and its approach corridors clear.
            if (WorldSim.NearAirport(x, z, Config.TREE_RUNWAY_CLEARANCE, Config.TREE_APPROACH_CLEARANCE)) continue;

            // Cities have their own planters and parks; keep the woods out.
            if (CityGen.NearCity(x, z, Config.CITY_TREE_CLEARANCE)) continue;

            int variantIndex = PickVariant(WorldSim.Hash(gi, gj, 22 + s));
            Variant variant = VARIANTS[variantIndex];

            float scale = Mathf.Lerp(variant.ScaleMin, variant.ScaleMax, (float)WorldSim.Hash(gi, gj, 23 + s));
            float width = Mathf.Lerp(variant.WidthMin, variant.WidthMax, (float)WorldSim.Hash(gi, gj, 24 + s));
            float height = variant.NativeHeight * scale;

            trees.Add(new Tree
            {
                X = x, Z = z, Ground = ground,
                Variant = variantIndex,
                Height = height,
                Width = width,
                Shade = 0.84f + 0.28f * (float)WorldSim.Hash(gi, gj, 26 + s),
                Spin = (float)WorldSim.Hash(gi, gj, 28 + s) * Mathf.Pi * 2f,
                Radius = variant.NativeRadius * scale * width,
            });
        }

        return trees;
    }

    /**
     * Every tree rooted in cell (gi, gj), in world coordinates.
     * The single source of truth for tree placement: the renderer uses it to
     * draw the woods and the flight model uses it to detect a strike. Results
     * are cached because the renderer and collision test ask for the same
     * cells every frame.
     */
    public static List<Tree> CellTrees(int gi, int gj)
    {
        long key = CellKey(gi, gj);
        if (Cells.TryGetValue(key, out List<Tree> cached)) return cached;

        List<Tree> trees = GenerateCell(gi, gj);
        Cells[key] = trees;
        return trees;
    }

    /**
     * The first tree struck by moving from `from` to `to`, or null.
     * The whole frame's movement is tested, so a fast aircraft cannot skip
     * over a narrow crown between frames.
     */
    public static Tree TreeStrike(Vector3 from, Vector3 to)
    {
        // Trees overlap cell borders, so widen the cell range by the largest
        // possible crown.
        float pad = Config.TREE_MAX_HEIGHT + Config.TREE_COLLISION_MARGIN;
        int gi0 = Mathf.FloorToInt((Mathf.Min(from.X, to.X) - pad) / Config.CELL_SIZE);
        int gi1 = Mathf.FloorToInt((Mathf.Max(from.X, to.X) + pad) / Config.CELL_SIZE);
        int gj0 = Mathf.FloorToInt((Mathf.Min(from.Z, to.Z) - pad) / Config.CELL_SIZE);
        int gj1 = Mathf.FloorToInt((Mathf.Max(from.Z, to.Z) + pad) / Config.CELL_SIZE);

        float dx = to.X - from.X;
        float dz = to.Z - from.Z;
        float travelSq = dx * dx + dz * dz;

        for (int gi = gi0; gi <= gi1; gi++)
        {
            for (int gj = gj0; gj <= gj1; gj++)
            {
                foreach (Tree tree in CellTrees(gi, gj))
                {
                    float radius = tree.Radius + Config.TREE_COLLISION_MARGIN;
                    float fx = from.X - tree.X;
                    float fz = from.Z - tree.Z;

                    float t0, t1;
                    if (travelSq < 1e-9f)
                    {
                        if (fx * fx + fz * fz > radius * radius) continue;
                        t0 = 0; t1 = 0;
                    }
                    else
                    {
                        float b = 2 * (fx * dx + fz * dz);
                        float c = fx * fx + fz * fz - radius * radius;
                        float disc = b * b - 4 * travelSq * c;
                        if (disc < 0) continue;
                        float root = Mathf.Sqrt(disc);
                        t0 = Mathf.Max(0, (-b - root) / (2 * travelSq));
                        t1 = Mathf.Min(1, (-b + root) / (2 * travelSq));
                        if (t0 > t1) continue;
                    }

                    float ya = from.Y + (to.Y - from.Y) * t0;
                    float yb = from.Y + (to.Y - from.Y) * t1;
                    float top = tree.Ground + tree.Height;
                    if (Mathf.Max(ya, yb) >= tree.Ground && Mathf.Min(ya, yb) <= top)
                        return tree;
                }
            }
        }

        return null;
    }
}
