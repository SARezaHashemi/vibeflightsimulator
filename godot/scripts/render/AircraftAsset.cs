using System.Collections.Generic;
using Godot;

/**
 * The source of the aircraft asset: a low-poly F-4 Phantom II.
 *
 * `Build(skin)` produces the hierarchy that tools/ExportAircraft.tscn bakes
 * into one GLB per paint scheme under res://assets/models/aircraft/. The game
 * loads the selected skin's GLB through AircraftModel.
 *
 * Geometry is authored in body space: +x right, +y up, -z forward (the nose
 * points down -z) and the origin sits at the centre of gravity. The wheels are
 * modelled at y = -WheelBottom below the origin, so a level aircraft sitting
 * that far above the ground rests exactly on them.
 *
 * The gear is split into one node per leg (wheel and strut) rather than a
 * merged mesh, so retraction can pose the imported nodes instead of rebuilding
 * geometry. Those node names are part of the asset contract.
 */
public static class AircraftAsset
{
    public const string GearNodeName = "Gear";
    public const float WheelBottom = -1.6f; // matches GEAR_HEIGHT

    private static readonly Color NAV_RED = new(196f / 255f, 36f / 255f, 32f / 255f);
    private static readonly Color NAV_GREEN = new(36f / 255f, 176f / 255f, 72f / 255f);

    private readonly struct Leg
    {
        public readonly string NodeName, WheelName, StrutName;
        public readonly float X, Z, Radius, HalfWidth, Inward;

        public Leg(string name, float x, float z, float radius, float halfWidth, float inward)
        {
            NodeName = name;
            WheelName = name + "Wheel";
            StrutName = name + "Strut";
            X = x;
            Z = z;
            Radius = radius;
            HalfWidth = halfWidth;
            Inward = inward;
        }
    }

    // F-4 Phantom II gear: a long nose leg and two big main wheels under the
    // wing roots. X is the locked-down position; Inward is the retraction
    // travel towards the centreline.
    private static readonly Leg[] LEGS =
    {
        new("NoseGear", 0.00f, -4.90f, 0.24f, 0.10f, 0.00f),
        new("LeftGear", -1.36f, 0.40f, 0.34f, 0.13f, 0.55f),
        new("RightGear", 1.36f, 0.40f, 0.34f, 0.13f, 0.55f),
    };

    /** Build one exportable aircraft: airframe plus three gear legs. */
    public static Node3D Build(AircraftSkin skin)
    {
        var root = new Node3D { Name = "Aircraft" };
        var material = MeshBuilder.ShadedMaterial();
        AircraftSkin.Palette paint = skin.Paint;

        var body = new MeshBuilder();
        BuildAirframe(body, paint);
        root.AddChild(MeshNode("Airframe", body, material));

        var gear = new Node3D { Name = GearNodeName };
        root.AddChild(gear);
        foreach (Leg leg in LEGS)
        {
            gear.AddChild(BuildLegNode(leg, material, paint));
        }

        // Export in the locked-down pose so the asset also reads correctly in
        // the editor and in any other consumer.
        ApplyGearPose(root, 1f);
        return root;
    }

    private static MeshInstance3D MeshNode(string name, MeshBuilder builder, Material material)
    {
        ArrayMesh mesh = builder.Build();
        mesh.SurfaceSetMaterial(0, material);
        return new MeshInstance3D { Name = name, Mesh = mesh };
    }

    private static Node3D BuildLegNode(Leg leg, Material material, AircraftSkin.Palette paint)
    {
        var legNode = new Node3D { Name = leg.NodeName };

        var wheel = new MeshBuilder();
        MakeWheel(wheel, 0, 0, 0, leg.Radius, leg.HalfWidth, paint.Tyre);
        legNode.AddChild(MeshNode(leg.WheelName, wheel, material));

        // A unit-length strut hanging from y = 0, scaled vertically to reach
        // the wheel as the gear extends.
        var strut = new MeshBuilder();
        MakeBox(strut, 0, -0.5f, 0, 0.07f, 0.5f, 0.07f, paint.Metal);
        legNode.AddChild(MeshNode(leg.StrutName, strut, material));

        return legNode;
    }

    /**
     * Pose the imported gear nodes for an extension, 0 = retracted, 1 = locked
     * down. The legs swing inwards and the wheels travel up into the fuselage.
     * This is the same motion the old merged gear mesh used to be rebuilt for.
     */
    public static void ApplyGearPose(Node3D root, float extension)
    {
        Node3D gear = root.GetNodeOrNull<Node3D>(GearNodeName);
        if (gear == null) return;

        float bottom = WheelBottom * extension;
        foreach (Leg leg in LEGS)
        {
            Node3D legNode = gear.GetNodeOrNull<Node3D>(leg.NodeName);
            if (legNode == null) continue;

            float x = leg.X + Mathf.Sign(leg.X) * leg.Inward * (1 - extension);
            float wheelCentre = bottom + leg.Radius;
            float wheelTop = bottom + leg.Radius * 2;
            float strutLength = 0.05f - wheelTop;

            legNode.Position = new Vector3(x, 0, leg.Z);

            Node3D wheel = legNode.GetNodeOrNull<Node3D>(leg.WheelName);
            if (wheel != null) wheel.Position = new Vector3(0, wheelCentre, 0);

            Node3D strut = legNode.GetNodeOrNull<Node3D>(leg.StrutName);
            if (strut != null)
            {
                strut.Visible = strutLength > 0;
                strut.Position = new Vector3(0, 0.05f, 0);
                strut.Scale = new Vector3(1, Mathf.Max(strutLength, 0.001f), 1);
            }
        }
    }

    // ------------------------------------------------------------- geometry

    private static Vector3 Vec(float x, float y, float z) => new(x, y, z);

    private static Vector3 Centroid(List<Vector3> points)
    {
        Vector3 sum = Vector3.Zero;
        foreach (Vector3 p in points) sum += p;
        return points.Count == 0 ? sum : sum / points.Count;
    }

    /** Newell's method face normal (delegates to MeshBuilder). */
    private static Vector3 FaceNormal(List<Vector3> points) => MeshBuilder.FaceNormal(points);

    /**
     * Close the hull between two matching rings. The outward direction of
     * every face is the face centre minus the hull centre, which is correct
     * for any convex shape.
     */
    private static void MakeSolid(MeshBuilder mb, List<Vector3> front, List<Vector3> back, Color colour)
    {
        var all = new List<Vector3>(front);
        all.AddRange(back);
        Vector3 mid = Centroid(all);

        void Face(List<Vector3> points)
        {
            Vector3 outward = Centroid(points) - mid;
            var oriented = new List<Vector3>(points);
            Vector3 n = FaceNormal(oriented);
            if (n.Dot(outward) < 0) oriented.Reverse();

            if (oriented.Count == 4) mb.AddQuad(oriented, colour);
            else if (oriented.Count == 3) mb.AddTriangle(oriented[0], oriented[1], oriented[2], colour);
        }

        Face(new List<Vector3>(front));
        Face(new List<Vector3>(back));
        for (int i = 0; i < front.Count; i++)
        {
            int j = (i + 1) % front.Count;
            Face(new List<Vector3> { front[i], front[j], back[j], back[i] });
        }
    }

    /** A flat polygon, wound so its normal agrees with `outward`. */
    private static void FlatPolygon(MeshBuilder mb, List<Vector3> points, Color colour, Vector3 outward)
    {
        var oriented = new List<Vector3>(points);
        if (FaceNormal(oriented).Dot(outward) < 0) oriented.Reverse();
        mb.AddFan(oriented.ToArray(), colour);
    }

    private static void MakeBox(MeshBuilder mb, float cx, float cy, float cz, float hx, float hy, float hz, Color colour)
    {
        MakeSolid(mb,
            new List<Vector3>
            {
                Vec(cx - hx, cy + hy, cz - hz),
                Vec(cx + hx, cy + hy, cz - hz),
                Vec(cx + hx, cy + hy, cz + hz),
                Vec(cx - hx, cy + hy, cz + hz),
            },
            new List<Vector3>
            {
                Vec(cx - hx, cy - hy, cz - hz),
                Vec(cx + hx, cy - hy, cz - hz),
                Vec(cx + hx, cy - hy, cz + hz),
                Vec(cx - hx, cy - hy, cz + hz),
            },
            colour);
    }

    /** A wheel: a short octagonal cylinder lying along the body x axis. */
    private static void MakeWheel(MeshBuilder mb, float cx, float cy, float cz, float radius, float halfWidth, Color colour)
    {
        var ring = new List<Vector3>();
        for (int i = 0; i < 8; i++)
        {
            float a = (i / 8f) * Mathf.Pi * 2 + Mathf.Pi / 8;
            ring.Add(Vec(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0));
        }
        var front = new List<Vector3>();
        var back = new List<Vector3>();
        foreach (Vector3 p in ring)
        {
            front.Add(Vec(cx - halfWidth, cy + p.X, cz + p.Y));
            back.Add(Vec(cx + halfWidth, cy + p.X, cz + p.Y));
        }
        MakeSolid(mb, front, back, colour);
    }

    /** An octagonal cylinder lying along the body z axis (engine nozzles). */
    private static void MakeCylinderZ(MeshBuilder mb, float cx, float cy, float cz, float radius, float halfLength, Color colour)
    {
        var front = new List<Vector3>();
        var back = new List<Vector3>();
        for (int i = 0; i < 8; i++)
        {
            float a = (i / 8f) * Mathf.Pi * 2 + Mathf.Pi / 8;
            float x = cx + Mathf.Cos(a) * radius;
            float y = cy + Mathf.Sin(a) * radius;
            front.Add(Vec(x, y, cz - halfLength));
            back.Add(Vec(x, y, cz + halfLength));
        }
        MakeSolid(mb, front, back, colour);
    }

    // --------------------------------------------------------- the airframe

    /** A fuselage ring: eight points around an elliptical tube. */
    private static List<Vector3> Ring(float z, float rx, float ry, float centreY)
    {
        var points = new List<Vector3>();
        for (int i = 0; i < 8; i++)
        {
            float a = (i / 8f) * Mathf.Pi * 2 + Mathf.Pi / 8;
            points.Add(Vec(Mathf.Cos(a) * rx, centreY + Mathf.Sin(a) * ry, z));
        }
        return points;
    }

    // F-4 fuselage stations: long pointed radome, two-seat cockpit, broad
    // intake/wing centre section, and a slim tail cone.
    private static readonly (float z, float rx, float ry, float y)[] FUSELAGE =
    {
        (-7.60f, 0.10f, 0.10f, 0.00f),  // radome tip
        (-7.00f, 0.30f, 0.28f, 0.00f),
        (-6.20f, 0.46f, 0.42f, 0.02f),
        (-5.30f, 0.62f, 0.54f, 0.05f),
        (-4.30f, 0.78f, 0.64f, 0.07f),  // windshield
        (-3.20f, 0.90f, 0.71f, 0.07f),  // cockpit
        (-1.90f, 1.00f, 0.77f, 0.05f),  // intakes
        (-0.40f, 1.06f, 0.82f, 0.03f),  // wing root
        (1.20f, 1.00f, 0.80f, 0.01f),
        (2.60f, 0.90f, 0.73f, 0.00f),
        (4.00f, 0.74f, 0.63f, 0.02f),
        (5.40f, 0.56f, 0.52f, 0.05f),
        (6.60f, 0.46f, 0.46f, 0.10f),
        (7.40f, 0.42f, 0.42f, 0.12f),   // tail
    };

    /**
     * Panels are numbered from the upper right, going anticlockwise:
     * 1 is the roof, 3 and 7 the flanks, 5 the belly. The camouflage is
     * blocked in two-station bands so it reads as large painted patches
     * rather than a checkerboard.
     */
    private static Color FuselageColour(AircraftSkin.Palette p, int panel, int station)
    {
        if (station < 2) return p.Nose; // the radome is always dark

        int block = station / 2;
        if (panel == 5) return p.Belly;
        if (panel == 4 || panel == 6)
            return station % 4 == 0 ? p.Camo[(panel + block) % p.Camo.Length] : p.Belly;
        if (panel == 3 || panel == 7)
            return p.Camo[(panel + block + 1) % p.Camo.Length];
        return p.Camo[(panel + block) % p.Camo.Length];
    }

    private static void BuildAirframe(MeshBuilder mb, AircraftSkin.Palette paint)
    {
        BuildFuselage(mb, paint);
        BuildCanopy(mb, paint);
        BuildIntakes(mb, paint);
        Wing(mb, 1, paint);
        Wing(mb, -1, paint);
        Tailplane(mb, 1, paint);
        Tailplane(mb, -1, paint);
        BuildFin(mb, paint);
        BuildExhausts(mb, paint);
    }

    private static void BuildFuselage(MeshBuilder mb, AircraftSkin.Palette paint)
    {
        // Loft the fuselage through its rings.
        var rings = new List<Vector3>[FUSELAGE.Length];
        for (int i = 0; i < FUSELAGE.Length; i++)
        {
            (float z, float rx, float ry, float y) = FUSELAGE[i];
            rings[i] = Ring(z, rx, ry, y);
        }

        for (int i = 0; i < rings.Length - 1; i++)
        {
            List<Vector3> a = rings[i], b = rings[i + 1];
            var all = new List<Vector3>(a);
            all.AddRange(b);
            Vector3 mid = Centroid(all);

            for (int k = 0; k < 8; k++)
            {
                int k2 = (k + 1) % 8;
                var quad = new List<Vector3> { a[k], a[k2], b[k2], b[k] };
                Vector3 outward = Centroid(quad) - mid;
                Vector3 n = FaceNormal(quad);
                if (n.Dot(outward) < 0) quad.Reverse();

                mb.AddQuad(quad, FuselageColour(paint, k, i));
            }
        }

        // Radome and tail caps.
        {
            var cap = new List<Vector3>(rings[0]);
            if (FaceNormal(cap).Dot(new Vector3(0, -0.2f, -1)) < 0) cap.Reverse();
            mb.AddFan(cap.ToArray(), paint.Nose);
        }
        {
            var cap = new List<Vector3>(rings[^1]);
            if (FaceNormal(cap).Dot(new Vector3(0, 0.2f, 1)) < 0) cap.Reverse();
            mb.AddFan(cap.ToArray(), paint.Metal, reverse: true);
        }

        // Pitot tube on the nose.
        MakeBox(mb, 0, 0, -8.08f, 0.025f, 0.025f, 0.50f, paint.Metal);
    }

    private static void BuildCanopy(MeshBuilder mb, AircraftSkin.Palette paint)
    {
        // Windshield, then the long two-seat canopy.
        MakeSolid(mb,
            new List<Vector3>
            {
                Vec(-0.40f, 0.70f, -5.30f),
                Vec(0.40f, 0.70f, -5.30f),
                Vec(0.44f, 0.72f, -4.20f),
                Vec(-0.44f, 0.72f, -4.20f),
            },
            new List<Vector3>
            {
                Vec(-0.28f, 1.24f, -4.92f),
                Vec(0.28f, 1.24f, -4.92f),
                Vec(0.34f, 1.30f, -4.20f),
                Vec(-0.34f, 1.30f, -4.20f),
            },
            paint.Glass);

        MakeSolid(mb,
            new List<Vector3>
            {
                Vec(-0.44f, 0.72f, -4.20f),
                Vec(0.44f, 0.72f, -4.20f),
                Vec(0.46f, 0.76f, -1.90f),
                Vec(-0.46f, 0.76f, -1.90f),
            },
            new List<Vector3>
            {
                Vec(-0.34f, 1.62f, -3.98f),
                Vec(0.34f, 1.62f, -3.98f),
                Vec(0.38f, 1.46f, -2.10f),
                Vec(-0.38f, 1.46f, -2.10f),
            },
            paint.Glass);

        // Canopy rails and the frame between the two cockpits.
        MakeBox(mb, -0.47f, 0.75f, -3.05f, 0.025f, 0.03f, 1.15f, paint.Side);
        MakeBox(mb, 0.47f, 0.75f, -3.05f, 0.025f, 0.03f, 1.15f, paint.Side);
        MakeBox(mb, 0, 1.05f, -4.18f, 0.30f, 0.03f, 0.03f, paint.Side);

        // Anti-glare panel ahead of the windshield.
        FlatPolygon(mb,
            new List<Vector3>
            {
                Vec(-0.26f, 0.50f, -5.85f),
                Vec(0.26f, 0.50f, -5.85f),
                Vec(0.32f, 0.61f, -5.30f),
                Vec(-0.32f, 0.61f, -5.30f),
            },
            paint.Accent, Vector3.Up);
    }

    private static void BuildIntakes(MeshBuilder mb, AircraftSkin.Palette paint)
    {
        // Big boxy side intakes, with a dark inlet lip at the front.
        foreach (float sign in new[] { -1f, 1f })
        {
            float x = sign * 1.08f;
            MakeBox(mb, x, 0.30f, -0.55f, 0.26f, 0.55f, 1.55f, paint.Side);
            MakeBox(mb, x, 0.30f, -2.18f, 0.26f, 0.55f, 0.10f, paint.Intake);
        }
    }

    private static void Wing(MeshBuilder mb, float sign, AircraftSkin.Palette paint)
    {
        var top = new List<Vector3>
        {
            Vec(sign * 0.45f, 0.12f, -2.20f),
            Vec(sign * 0.45f, 0.12f, 2.40f),
            Vec(sign * 5.30f, 0.55f, 3.15f),
            Vec(sign * 5.30f, 0.55f, 1.05f),
        };
        var bottom = top.ConvertAll(p => Vec(p.X, p.Y - 0.18f, p.Z));
        MakeSolid(mb, top, bottom, paint.Camo[0]);
        FlatPolygon(mb, bottom.ConvertAll(p => Vec(p.X, p.Y - 0.005f, p.Z)), paint.Belly, Vector3.Down);

        // Wingtip navigation light: red to port, green to starboard.
        MakeBox(mb, sign * 5.30f, 0.57f, 2.10f, 0.05f, 0.04f, 0.12f,
            sign < 0 ? NAV_RED : NAV_GREEN);
    }

    private static void Tailplane(MeshBuilder mb, float sign, AircraftSkin.Palette paint)
    {
        // The F-4's horizontal tail has pronounced anhedral (it droops).
        var top = new List<Vector3>
        {
            Vec(sign * 0.30f, 0.42f, 5.40f),
            Vec(sign * 0.30f, 0.42f, 7.15f),
            Vec(sign * 3.30f, -0.30f, 7.45f),
            Vec(sign * 3.30f, -0.30f, 6.50f),
        };
        var bottom = top.ConvertAll(p => Vec(p.X, p.Y - 0.12f, p.Z));
        MakeSolid(mb, top, bottom, paint.Camo[0]);
        FlatPolygon(mb, bottom.ConvertAll(p => Vec(p.X, p.Y - 0.005f, p.Z)), paint.Belly, Vector3.Down);
    }

    private static void BuildFin(MeshBuilder mb, AircraftSkin.Palette paint)
    {
        var starboard = new List<Vector3>
        {
            Vec(0.09f, 0.50f, 4.30f),
            Vec(0.09f, 0.50f, 7.10f),
            Vec(0.09f, 3.55f, 6.95f),
            Vec(0.09f, 3.55f, 6.05f),
        };
        var port = starboard.ConvertAll(p => Vec(-p.X, p.Y, p.Z));
        MakeSolid(mb, starboard, port, paint.Camo[0]);

        if (!paint.HasFinFlash) return;

        // Three horizontal bands on each side of the fin.
        for (int i = 0; i < 3; i++)
        {
            float y0 = 2.40f + i * 0.30f;
            float y1 = y0 + 0.30f;
            Color colour = i == 0 ? paint.Flash1 : i == 1 ? paint.Flash2 : paint.Flash3;
            foreach (float sign in new[] { -1f, 1f })
            {
                float x = sign * 0.095f;
                FlatPolygon(mb,
                    new List<Vector3>
                    {
                        Vec(x, y0, FinLead(y0)),
                        Vec(x, y0, FinTrail(y0)),
                        Vec(x, y1, FinTrail(y1)),
                        Vec(x, y1, FinLead(y1)),
                    },
                    colour, new Vector3(sign, 0, 0));
            }
        }
    }

    // Fin leading / trailing edge positions at a given height.
    private static float FinLead(float y) => 4.30f + (y - 0.50f) * (1.75f / 3.05f);
    private static float FinTrail(float y) => 7.10f + (y - 0.50f) * (-0.15f / 3.05f);

    private static void BuildExhausts(MeshBuilder mb, AircraftSkin.Palette paint)
    {
        foreach (float sign in new[] { -1f, 1f })
        {
            float x = sign * 0.22f;
            MakeCylinderZ(mb, x, 0.00f, 7.55f, 0.23f, 0.35f, paint.Intake);
            MakeCylinderZ(mb, x, 0.00f, 7.18f, 0.26f, 0.08f, paint.Metal);
        }
    }
}
