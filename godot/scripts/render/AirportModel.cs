using System;
using Godot;

/**
 * Airfield buildings from the authored airport model,
 * assets/models/airfield/low_poly_airport.glb.
 *
 * The GLB is a small airport diorama: runway, markings, approach lights,
 * a terminal, two warehouses and a control tower. The simulation already owns
 * the runway (it is a real landing surface with its own markings and
 * collision), so only the buildings are used here: the ground plane, runway
 * paint and light strips are hidden and the remaining terminal complex is
 * scaled up and set down on the apron beside the simulated runway.
 *
 * The model is authored in metres on a 1 m grid, with its buildings at
 * x 4.54–8.54, z -22.25–9.76 and a base at y ≈ 1.89. Those bounds are
 * measured from the committed GLB and are used to recentre the complex on the
 * apron, so the wrapper origin is the terminal rather than the model origin.
 */
public static class AirportModel
{
    public const string GlbPath =
        "res://assets/models/airfield/low_poly_airport.glb";

    /** Centre of the building cluster in model space (x, z). */
    private static readonly Vector2 BuildingCentre = new(6.5408f, -6.2445f);

    /** Height of the model's ground plane, in model space. */
    private const float ModelGroundY = 1.95f;

    private static PackedScene _scene;

    /**
     * Build one airfield's terminal complex. `side` is the hand the apron is
     * on (+1 or -1 across the runway), matching SceneryGen.
     */
    public static Node3D Create(WorldSim.Airport airport, float side)
    {
        PackedScene scene = LoadScene();
        Node3D model = scene.Instantiate<Node3D>();
        HideGroundPaint(model);

        // Scale with the field: a 950 m strip gets a ~274 m terminal and a
        // 27 m tower; a 1950 m strip gets ~310 m and ~31 m.
        float scale = 7.5f + airport.Length / 900f;

        // Local +Z runs down the runway, local +X points at the apron. With
        // `side` flipping the model, the jet bridges always face the runway.
        Vector2 along = airport.Along;
        Vector3 zAxis = new(-side * along.X, 0, -side * along.Y);
        Vector3 xAxis = Vector3.Up.Cross(zAxis).Normalized();
        Vector3 yAxis = zAxis.Cross(xAxis).Normalized();
        var basis = new Basis(xAxis * scale, yAxis * scale, zAxis * scale);

        // The apron sits on the low-side quarter of the runway, matching the
        // slab SceneryGen draws, with the terminal centred on it.
        float taxiAlong = -airport.Length * 0.5f * 0.28f;
        Vector3 along3 = new(along.X, 0, along.Y);
        Vector3 across3 = new(airport.Across.X, 0, airport.Across.Y);
        Vector3 origin = new Vector3(airport.X, airport.Elevation + 0.05f, airport.Z)
            + along3 * (taxiAlong + 30)
            + across3 * (side * (airport.Width * 0.5f + 80));

        // Recentre the building cluster on the wrapper origin, and put its
        // ground plane on the airfield's ground.
        var visual = new Node3D
        {
            Position = new Vector3(-BuildingCentre.X, -ModelGroundY, -BuildingCentre.Y),
        };
        visual.AddChild(model);

        var wrapper = new Node3D { Transform = new Transform3D(basis, origin) };
        wrapper.AddChild(visual);
        return wrapper;
    }

    private static PackedScene LoadScene()
    {
        if (_scene != null) return _scene;

        _scene = ResourceLoader.Load<PackedScene>(GlbPath);
        if (_scene == null)
        {
            throw new InvalidOperationException(
                $"{GlbPath} is missing; import the asset into the Godot project.");
        }

        return _scene;
    }

    /**
     * Hide the diorama's ground plane, runway and everything painted on or
     * standing at runway level (markings, approach signs, lights, arrows).
     * The remaining nodes are the terminal, warehouses, tower and glass.
     */
    private static void HideGroundPaint(Node3D model)
    {
        foreach (Node node in model.FindChildren("*", "", true, false))
        {
            string name = node.Name.ToString().ToLowerInvariant();
            bool paint = name.Contains("sign")
                || name.Contains("light")
                || name.Contains("arrow")
                || name.StartsWith("ground")
                || name.StartsWith("runway")
                || name.StartsWith("curve");

            if (paint)
            {
                if (node is Node3D node3D) node3D.Visible = false;
                continue;
            }

            if (node is MeshInstance3D mesh)
                mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
        }
    }
}
