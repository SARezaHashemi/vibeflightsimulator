using System;
using Godot;

/**
 * Presentation for the aircraft. The airframe is a single low-poly GLB,
 * assets/models/aircraft/f4_phantom_low_poly.glb, instanced at runtime.
 *
 * The source model is authored nose-down -Z, 7.12 m long, with its origin on
 * the wheel contact plane. It is scaled 2.7× to the real F-4's 19.2 m and
 * lowered so the wheels sit GEAR_HEIGHT below the simulation's centre of
 * gravity. The GLB carries a gear animation pair (`landing_out` / `landing_in`)
 * which is played when the simulated gear state changes.
 */
public class AircraftModel
{
    public const string GlbPath =
        "res://assets/models/aircraft/f4_phantom_low_poly.glb";

    /** Source model is 7.12 m long; the real F-4 is 19.2 m. */
    private const float ModelScale = 2.7f;

    /** Height of the wheel contact plane above the GLB origin, metres. */
    private const float WheelContactY = 0.03f;

    private const string GearDownAnimation = "landing_out";
    private const string GearUpAnimation = "landing_in";

    private AnimationPlayer _gearPlayer;
    private bool _gearDown = true;

    public Node3D BodyNode { get; }

    public AircraftModel(Node3D parent)
    {
        var scene = ResourceLoader.Load<PackedScene>(GlbPath);
        if (scene == null)
        {
            throw new InvalidOperationException(
                $"{GlbPath} is missing; import the asset into the Godot project.");
        }

        Node3D model = scene.Instantiate<Node3D>();

        // Main writes the aircraft's orientation and position onto this node
        // every frame. The visual hangs below it so the model's own transform
        // and the landing-gear animations are left untouched.
        BodyNode = new Node3D();
        parent.AddChild(BodyNode);

        var visual = new Node3D
        {
            // The glTF node chain is authored mirrored along X. Correcting
            // that with a negative X scale would also reverse the imported
            // winding, and because the paint is double-sided Godot then flips
            // the normals inward: the sun misses the skin and the aircraft
            // reads as flat navy. The airframe is symmetric, so leave it
            // mirrored and keep the normals facing out.
            Scale = new Vector3(ModelScale, ModelScale, ModelScale),
            Position = new Vector3(
                0,
                -(Config.GEAR_HEIGHT + WheelContactY * ModelScale),
                0),
        };
        visual.AddChild(model);
        BodyNode.AddChild(visual);

        AdoptImportedMaterials(model);
        FindGearPlayer(model);

        // The GLB's rest pose is gear down. Snap the gear-out clip to its last
        // frame so the doors and struts match that state on spawn.
        PlayGear(GearDownAnimation, immediate: true);
    }

    /** Follow the simulated gear state, playing the matching gear clip. */
    public void SetGear(bool down)
    {
        if (down == _gearDown) return;
        _gearDown = down;
        PlayGear(down ? GearDownAnimation : GearUpAnimation, immediate: false);
    }

    private void FindGearPlayer(Node model)
    {
        foreach (Node node in model.FindChildren("*", "AnimationPlayer", true, false))
        {
            if (node is AnimationPlayer player)
            {
                _gearPlayer = player;
                return;
            }
        }

        GD.PushError($"{GlbPath} has no AnimationPlayer; the gear will not move.");
    }

    private void PlayGear(string animationName, bool immediate)
    {
        if (_gearPlayer == null) return;

        Animation animation = _gearPlayer.GetAnimation(animationName);
        if (animation == null)
        {
            GD.PushError($"{GlbPath} has no '{animationName}' animation.");
            return;
        }

        _gearPlayer.Play(animationName);

        // Full travel takes 1 / GEAR_RATE seconds. The two clips are authored
        // to different lengths, so scale each to share that travel time.
        _gearPlayer.SpeedScale = Mathf.Max(0.01f, (float)animation.Length * Config.GEAR_RATE);

        if (immediate)
        {
            _gearPlayer.Seek(animation.Length, true);
            _gearPlayer.Pause();
        }
    }

    /**
     * The aircraft is small against the 2.6 km shadow map, so its own
     * surfaces self-shadow into blue acne. It still casts a shadow on the
     * ground, but no longer receives shadows. The imported texture keeps its
     * alpha (the canopy glass), while the paint gets a matte, mostly
     * non-metallic finish instead of the authoring tool's chrome.
     */
    private static void AdoptImportedMaterials(Node root)
    {
        foreach (Node node in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D instance || instance.Mesh == null) continue;

            for (int i = 0; i < instance.Mesh.GetSurfaceCount(); i++)
            {
                if (instance.Mesh.SurfaceGetMaterial(i) is not BaseMaterial3D material) continue;

                material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                material.Roughness = 0.55f;
                material.Metallic = 0.05f;
                material.MetallicSpecular = 0.35f;
                material.DisableReceiveShadows = true;
            }
        }
    }
}
