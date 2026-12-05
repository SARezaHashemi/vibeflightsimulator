using Godot;

public partial class _ShadowTest : Node3D
{
    private int _frame;

    public override void _Ready()
    {
        var env = new Environment
        {
            BackgroundMode = Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial
            {
                SkyTopColor = Config.SKY_TOP,
                SkyHorizonColor = Config.SKY_HORIZON,
            } },
            AmbientLightSource = Environment.AmbientSource.Color,
            AmbientLightColor = Config.AMBIENT_COLOR,
            AmbientLightEnergy = Config.AMBIENT_ENERGY,
            TonemapMode = Environment.ToneMapper.Aces,
            AdjustmentEnabled = true,
            AdjustmentSaturation = Config.ADJUSTMENT_SATURATION,
            AdjustmentContrast = Config.ADJUSTMENT_CONTRAST,
        };
        AddChild(new WorldEnvironment { Environment = env });

        var sun = new DirectionalLight3D
        {
            LightColor = Config.SUN_COLOR,
            LightEnergy = Config.SUN_ENERGY,
            LightAngularDistance = Config.SUN_ANGULAR_SIZE,
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowMaxDistance = Config.SUN_SHADOW_MAX_DISTANCE,
            ShadowNormalBias = 1.5f,
            ShadowBlur = 1f,
            DirectionalShadowPancakeSize = 0f,
        };
        AddChild(sun);
        Vector3 toSun = Config.SUN_DIR.Normalized();
        Vector3 axisZ = -toSun;
        Vector3 axisX = Vector3.Up.Cross(axisZ).Normalized();
        Vector3 axisY = axisZ.Cross(axisX).Normalized();
        sun.GlobalTransform = new Transform3D(new Basis(axisX, axisY, axisZ), Vector3.Zero);

        var ground = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(2000, 2, 2000) },
        };
        var mat = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.5f, 0.22f), Roughness = 1f };
        ground.MaterialOverride = mat;
        AddChild(ground);
        ground.Position = new Vector3(0, -1, 0);

        for (int i = -3; i <= 3; i++)
        {
            for (int k = -3; k <= 3; k++)
            {
                var box = new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(2, 6, 2) },
                };
                box.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.35f, 0.14f), Roughness = 1f };
                box.Position = new Vector3(i * 14, 3, k * 14);
                AddChild(box);
            }
        }

        var cam = new Camera3D { Current = true, Fov = 60 };
        AddChild(cam);
        cam.Position = new Vector3(-30, 18, 38);
        cam.LookAt(new Vector3(0, 2, 0));

        _frame = 0;
    }

    public override void _Process(double delta)
    {
        _frame++;
        if (_frame == 20)
        {
            GetViewport().GetTexture().GetImage().SavePng("/tmp/opencode/shadow_test.png");
            GD.Print("saved");
            GetTree().Quit();
        }
    }
}
