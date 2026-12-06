using System.Collections.Generic;
using Godot;

/**
 * City renderer. Port of the drawing half of js/city.js: each city becomes a
 * cached street mesh (ground quads following the terrain) plus a MultiMesh of
 * building boxes with per-instance tint. The long roads between settlements
 * are cached as their own ribbon meshes. Collision lives in CityGen.
 */
public class CityRender
{
    private static readonly StandardMaterial3D Material = MeshBuilder.ShadedMaterial();

    private static readonly BoxMesh UnitBox = new() { Size = new Vector3(1, 1, 1) };

    private class CityNodes
    {
        public MeshInstance3D Streets;
        public MultiMeshInstance3D Buildings;
    }

    private readonly Node3D _root;
    private readonly Dictionary<long, CityNodes> _instances = new();
    private readonly Dictionary<(int, int, int, int), MeshInstance3D> _highways = new();

    public CityRender(Node3D root)
    {
        _root = root;
    }

    private static long KeyFor(CityGen.City city) => (long)city.I * 1000003 + city.K;

    private static MultiMeshInstance3D BuildBuildings(CityGen.City city)
    {
        CityGen.Building[] buildings = CityGen.GetGeometry(city).Buildings.ToArray();

        var multi = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = UnitBox,
        };
        multi.InstanceCount = buildings.Length;

        for (int i = 0; i < buildings.Length; i++)
        {
            CityGen.Building b = buildings[i];
            // Scale the unit box, then rotate it to the city's street angle.
            var rotation = new Basis(new Vector3(0, 1, 0), b.Angle)
                * Basis.FromScale(new Vector3(b.Width, b.Height, b.Depth));
            var origin = new Vector3(b.X, b.Ground + b.Height * 0.5f - b.Foundation, b.Z);
            multi.SetInstanceTransform(i, new Transform3D(rotation, origin));

            var tint = (b.Tint * b.Shade).SrgbToLinear();
            multi.SetInstanceColor(i, new Color(
                Mathf.Clamp(tint.R, 0, 1),
                Mathf.Clamp(tint.G, 0, 1),
                Mathf.Clamp(tint.B, 0, 1)));
        }

        return new MultiMeshInstance3D
        {
            Multimesh = multi,
            MaterialOverride = Material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
    }

    private CityNodes GetOrCreate(CityGen.City city)
    {
        long key = KeyFor(city);
        if (_instances.TryGetValue(key, out CityNodes existing)) return existing;

        // Streets: ground quads whose corners follow the terrain, so they
        // climb the hills rather than cutting through them.
        var mb = new MeshBuilder();
        foreach (CityGen.StreetQuad ground in CityGen.GetGeometry(city).Grounds)
            mb.AddQuad(ground.Corners, ground.Tint);

        var nodes = new CityNodes
        {
            Streets = new MeshInstance3D
            {
                Mesh = mb.Build(),
                MaterialOverride = Material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            },
            Buildings = BuildBuildings(city),
        };

        _root.AddChild(nodes.Streets);
        _root.AddChild(nodes.Buildings);
        _instances[key] = nodes;
        return nodes;
    }

    /**
     * Build the ribbon of a highway: a strip of asphalt that follows the
     * pre-sampled terrain, with a dashed centre line.
     */
    private static MeshInstance3D BuildHighway(CityGen.Highway highway)
    {
        Vector3[] points = highway.Points;
        float half = highway.Width * 0.5f;

        // A perpendicular at every sample, averaged across the two adjoining
        // segments so the ribbon has no wedge gaps at the bends.
        var left = new Vector3[points.Length];
        var right = new Vector3[points.Length];
        var tangent = new Vector3[points.Length];

        for (int i = 0; i < points.Length; i++)
        {
            Vector3 previous = points[Mathf.Max(0, i - 1)];
            Vector3 next = points[Mathf.Min(points.Length - 1, i + 1)];
            Vector3 direction = next - previous;
            direction.Y = 0;
            if (direction.LengthSquared() < 1e-6f) direction = new Vector3(0, 0, 1);
            direction = direction.Normalized();
            var normal = new Vector3(-direction.Z, 0, direction.X);
            tangent[i] = direction;
            left[i] = points[i] + normal * half;
            right[i] = points[i] - normal * half;
        }

        var mb = new MeshBuilder();
        for (int i = 0; i < points.Length - 1; i++)
        {
            // Corners ordered left-start, left-end, right-end, right-start:
            // the quad's normal points up.
            mb.AddQuad(new[] { left[i], left[i + 1], right[i + 1], right[i] }, Config.CITY_HIGHWAY);

            // Dashed centre line, skipping alternate segments.
            if (i % 3 != 0) continue;
            Vector3 a = points[i] + new Vector3(0, 0.03f, 0);
            Vector3 b = points[i + 1] + new Vector3(0, 0.03f, 0);
            Vector3 n = new Vector3(-tangent[i].Z, 0, tangent[i].X);
            const float dashHalf = 0.45f;
            Vector3 a0 = a + tangent[i] * 1.5f;
            Vector3 b0 = b - tangent[i] * 1.5f;
            mb.AddQuad(new[]
            {
                a0 + n * dashHalf,
                b0 + n * dashHalf,
                b0 - n * dashHalf,
                a0 - n * dashHalf,
            }, Config.CITY_ROAD_LINE);
        }

        return new MeshInstance3D
        {
            Mesh = mb.Build(),
            MaterialOverride = Material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
    }

    private MeshInstance3D GetOrCreateHighway(CityGen.Highway highway)
    {
        if (_highways.TryGetValue(highway.Key, out MeshInstance3D existing)) return existing;

        MeshInstance3D node = BuildHighway(highway);
        _root.AddChild(node);
        _highways[highway.Key] = node;
        return node;
    }

    /** Show every city and highway within range of the eye, hide the rest. */
    public void Update(Vector3 eye, float maxDistance)
    {
        var seen = new HashSet<long>();
        foreach (CityGen.City city in CityGen.CitiesNear(eye.X, eye.Z, maxDistance))
        {
            float distance = Mathf.Sqrt((city.X - eye.X) * (city.X - eye.X) + (city.Z - eye.Z) * (city.Z - eye.Z));
            if (distance > maxDistance + city.Radius * 1.45f) continue;

            CityNodes nodes = GetOrCreate(city);
            nodes.Streets.Visible = true;
            nodes.Buildings.Visible = true;
            seen.Add(KeyFor(city));
        }

        foreach (var pair in _instances)
        {
            if (seen.Contains(pair.Key)) continue;
            pair.Value.Streets.Visible = false;
            pair.Value.Buildings.Visible = false;
        }

        // Intercity highways: long ribbons that can be seen from far out.
        var seenHighways = new HashSet<(int, int, int, int)>();
        foreach (CityGen.Highway highway in CityGen.HighwaysNear(eye.X, eye.Z, maxDistance))
        {
            seenHighways.Add(highway.Key);
            MeshInstance3D node = GetOrCreateHighway(highway);
            node.Visible = true;
        }

        foreach (var pair in _highways)
        {
            if (seenHighways.Contains(pair.Key)) continue;
            pair.Value.Visible = false;
        }
    }
}
