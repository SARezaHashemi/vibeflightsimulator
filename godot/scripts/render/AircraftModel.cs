using System;
using Godot;

/**
 * Presentation for the aircraft. The airframe and gear geometry are baked,
 * committed GLBs — one per paint scheme (see AircraftAsset and
 * tools/ExportAircraft.tscn). This class instances the selected skin and poses
 * the imported gear nodes as the gear moves.
 *
 * Body space is +x right, +y up, -z forward with the origin at the centre of
 * gravity, exactly as authored in the GLB.
 */
public class AircraftModel
{
    private readonly Node3D _parent;

    private Node3D _body;
    private Node3D _gear;
    private float _posedAt = -1;
    private float _gearPosition = 1;
    private int _skinIndex;

    public Node3D BodyNode => _body;
    public AircraftSkin Skin => AircraftSkin.All[_skinIndex];

    public AircraftModel(Node3D parent)
    {
        _parent = parent;
        LoadSkin(0);
    }

    /** Advance to the next paint scheme, in the order listed in AircraftSkin.All. */
    public void CycleSkin()
    {
        SetSkin((_skinIndex + 1) % AircraftSkin.All.Length);
    }

    public void SetSkin(int index)
    {
        if (index < 0 || index >= AircraftSkin.All.Length) return;
        LoadSkin(index);
    }

    private void LoadSkin(int index)
    {
        AircraftSkin skin = AircraftSkin.All[index];
        var scene = ResourceLoader.Load<PackedScene>(skin.GlbPath);
        if (scene == null)
        {
            throw new InvalidOperationException(
                $"{skin.GlbPath} is missing; run tools/ExportAircraft.tscn to rebuild the skins.");
        }

        Node3D next = scene.Instantiate<Node3D>();
        _parent.AddChild(next);
        AdoptImportedMaterials(next);

        // The gear is authored in body space, so the imported nodes inherit
        // the aircraft's transform every frame.
        Node3D nextGear = next.GetNodeOrNull<Node3D>(AircraftAsset.GearNodeName);
        if (nextGear == null)
        {
            GD.PushError($"{skin.GlbPath} has no {AircraftAsset.GearNodeName} node.");
        }

        // Keep the current pose across a skin swap.
        if (_body != null)
        {
            next.GlobalTransform = _body.GlobalTransform;
            _parent.RemoveChild(_body);
            _body.QueueFree();
        }

        _body = next;
        _gear = nextGear;
        _skinIndex = index;
        _posedAt = -1;
        UpdateGear(_gearPosition);
    }

    /**
     * glTF stores vertex colours as COLOR_0, but Godot's importer leaves the
     * material's "use vertex colour as albedo" flag off. Turn it back on so
     * the baked asset uses the same flat, vertex-coloured look as the rest of
     * the world, and restore the project's specular level.
     */
    private static void AdoptImportedMaterials(Node root)
    {
        foreach (Node node in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D instance || instance.Mesh == null) continue;

            for (int i = 0; i < instance.Mesh.GetSurfaceCount(); i++)
            {
                if (instance.Mesh.SurfaceGetMaterial(i) is not BaseMaterial3D material) continue;

                material.VertexColorUseAsAlbedo = true;
                material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                material.Roughness = 1f;
                material.MetallicSpecular = 0.2f;
                // The aircraft is small against the 2.6 km shadow map, so its
                // own facets self-shadow into blue acne. It still casts a
                // shadow on the ground, but no longer receives shadow.
                material.DisableReceiveShadows = true;
            }
        }
    }

    /** Swing the imported gear legs to the requested extension. */
    public void UpdateGear(float gearPosition)
    {
        _gearPosition = gearPosition;
        if (Mathf.Abs(gearPosition - _posedAt) < 0.02f) return;
        _posedAt = gearPosition;
        if (_body != null) AircraftAsset.ApplyGearPose(_body, gearPosition);
        HideGearWhenUp(gearPosition);
    }

    /** Hide the gear nodes once fully retracted. */
    public void HideGearWhenUp(float gearPosition)
    {
        if (_gear != null) _gear.Visible = gearPosition > 0.01f;
    }
}
