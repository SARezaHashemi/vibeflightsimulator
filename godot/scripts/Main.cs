using Godot;

/**
 * Entry point: wires the simulation, camera and renderers together and runs
 * the frame loop. Port of js/main.js.
 */
public partial class Main : Node3D
{
    private Aircraft _aircraft;
    private InputRig _input;
    private TerrainMesh _terrain;
    private SceneryGen _scenery;
    private CityRender _city;
    private TreeRender _trees;
    private CloudRender _clouds;
    private AircraftModel _model;
    private Hud _hud;

    private Camera3D _camera;
    private bool _cockpit;

    private const float CHASE_GROUND_CLEARANCE = 2.5f;

    public override void _Ready()
    {
        // Sky: a saturated azure zenith falling into a pale blue horizon, with
        // a small, crisp sun disc instead of the old oversized wash.
        var skyMaterial = new ProceduralSkyMaterial
        {
            SkyTopColor = Config.SKY_TOP,
            SkyHorizonColor = Config.SKY_HORIZON,
            SkyCurve = Config.SKY_CURVE,
            SkyEnergyMultiplier = Config.SKY_ENERGY,
            GroundHorizonColor = Config.SKY_GROUND_HORIZON,
            GroundBottomColor = Config.GROUND_BOTTOM,
            GroundCurve = Config.GROUND_CURVE,
            GroundEnergyMultiplier = Config.GROUND_ENERGY,
            SunAngleMax = Config.SUN_DISC_ANGLE,
            SunCurve = Config.SUN_DISC_CURVE,
        };
        var sky = new Sky { SkyMaterial = skyMaterial };

        var environment = new Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,

            // Lighting: a strong warm sun with a cool blue sky fill. The
            // contrast between the two is what makes lit faces glow and
            // shaded faces read as blue rather than grey.
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = Config.AMBIENT_COLOR,
            AmbientLightEnergy = Config.AMBIENT_ENERGY,
            AmbientLightSkyContribution = 0f,

            // Blue aerial perspective with a little warm forward scatter
            // around the sun, so distance reads as depth instead of white.
            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Depth,
            FogLightColor = Config.FOG_COLOR,
            FogLightEnergy = Config.FOG_LIGHT_ENERGY,
            FogSunScatter = Config.FOG_SUN_SCATTER,
            FogAerialPerspective = Config.FOG_AERIAL_PERSPECTIVE,
            FogDepthBegin = Config.FOG_BEGIN,
            FogDepthEnd = Config.FOG_END,
            FogDepthCurve = Config.FOG_DEPTH_CURVE,
            FogSkyAffect = Config.FOG_SKY_AFFECT,

            // ACES with a high white point keeps the sunlit highlights from
            // blowing out, while the grading pass adds punch back.
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = Config.TONEMAP_EXPOSURE,
            TonemapWhite = Config.TONEMAP_WHITE,
            AdjustmentEnabled = true,
            AdjustmentBrightness = Config.ADJUSTMENT_BRIGHTNESS,
            AdjustmentSaturation = Config.ADJUSTMENT_SATURATION,
            AdjustmentContrast = Config.ADJUSTMENT_CONTRAST,

            // A touch of bloom on the sun and the brightest cloud tops.
            GlowEnabled = true,
            GlowNormalized = true,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Screen,
            GlowIntensity = Config.GLOW_INTENSITY,
            GlowStrength = Config.GLOW_STRENGTH,
            GlowBloom = Config.GLOW_BLOOM,
            GlowHdrThreshold = Config.GLOW_HDR_THRESHOLD,

            // Contact shading gives trees, buildings and the airframe weight.
            SsaoEnabled = true,
            SsaoRadius = Config.SSAO_RADIUS,
            SsaoIntensity = Config.SSAO_INTENSITY,
            SsaoPower = Config.SSAO_POWER,
            SsaoDetail = Config.SSAO_DETAIL,
            SsaoLightAffect = 0f,
            SsaoAOChannelAffect = 0f,
        };
        AddChild(new WorldEnvironment { Environment = environment });

        // The sun, from Config.SUN_DIR (up, to the west and north).
        //
        // Two orientation facts about this build, both measured with a
        // colour-keyed reference cube rather than assumed:
        //  * the light is emitted along the node's local +Z axis, so +Z is
        //    aimed at the ground, away from the sun;
        //  * the terrain is one huge camera-following mesh, and Godot's
        //    shadow pancaking flattens it into a shadow that covers
        //    everything above the ground. Pancaking must therefore stay
        //    off, and the split shadow mode handles the distance instead.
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

        // A weak, shadowless fill from the sun's opposite side keeps shaded
        // foliage and the aircraft's blue side from going black. It reads as
        // bounce from the sky and ground rather than a second sun.
        var fill = new DirectionalLight3D
        {
            LightColor = Config.FILL_COLOR,
            LightEnergy = Config.FILL_ENERGY,
            LightSpecular = 0f,
            ShadowEnabled = false,
            SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly,
        };
        AddChild(fill);
        Vector3 toFill = Config.FILL_DIR.Normalized();
        axisZ = -toFill;
        axisX = Vector3.Up.Cross(axisZ).Normalized();
        axisY = axisZ.Cross(axisX).Normalized();
        fill.GlobalTransform = new Transform3D(new Basis(axisX, axisY, axisZ), Vector3.Zero);

        _camera = new Camera3D
        {
            Fov = Config.FOV_DEG,
            Near = 0.1f,
            Far = 40000f,
            Current = true,
        };
        AddChild(_camera);

        _aircraft = new Aircraft();
        _input = new InputRig();

        _terrain = new TerrainMesh(this);
        _scenery = new SceneryGen(this);
        _city = new CityRender(this);
        _trees = new TreeRender(this);
        _clouds = new CloudRender(this);
        _model = new AircraftModel(this);

        var hudLayer = new CanvasLayer();
        AddChild(hudLayer);
        _hud = new Hud(_aircraft);
        hudLayer.AddChild(_hud);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _input.Update();

        if (_input.ResetRequested) _aircraft.Reset();
        if (_input.GearRequested) _aircraft.ToggleGear();
        if (_input.ViewRequested) _cockpit = !_cockpit;
        if (_input.SkinRequested) _model.CycleSkin();

        // No-op once crashed.
        _aircraft.Update(dt, _input.Axes);

        // Optional headless smoke test: --sim-debug prints one line per
        // second of simulated flight.
        if (_simDebug && SimDebugTick())
            GD.Print($"t={_aircraft.Elapsed:F0}s state={_aircraft.state} " +
                     $"speed={_aircraft.Speed * 3.6f:F0}km/h altAGL={_aircraft.AltitudeAgl:F0}m " +
                     $"vs={_aircraft.VerticalSpeed:F1} aoa={_aircraft.AngleOfAttack * 180 / Mathf.Pi:F1}° " +
                     $"g={_aircraft.GLoad:F2} thr={_aircraft.Throttle:F2} reason={_aircraft.CrashReason}");
    }

    private bool _simDebug = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--sim-debug") >= 0;

    private int _debugSecond;

    private bool SimDebugTick()
    {
        int second = (int)_aircraft.Elapsed;
        if (second == _debugSecond) return false;
        _debugSecond = second;
        return true;
    }

    public override void _Process(double delta)
    {
        float time = Time.GetTicksMsec() * 0.001f;
        Vector3 eye = UpdateCamera();

        _terrain.Draw(eye, _aircraft.Position.Y, time);
        _scenery.Update(eye, TerrainMesh.DrawDistanceFor(_aircraft.Position.Y));
        _city.Update(eye, Config.CITY_MAX_DISTANCE);
        _trees.Update(eye);
        _clouds.Update(eye);

        _model.BodyNode.GlobalTransform = new Transform3D(new Basis(_aircraft.Orientation), _aircraft.Position);
        _model.UpdateGear(_aircraft.GearPosition);
        _model.HideGearWhenUp(_aircraft.GearPosition);

        _hud.SkinName = _model.Skin.DisplayName;
        _hud.QueueRedraw();
    }

    /**
     * Point the camera at the aircraft. Two views: `chase` sits behind and
     * above the aircraft and looks at it; `cockpit` puts the eye inside the
     * canopy and looks down the nose. Port of js/camera.js.
     */
    private Vector3 UpdateCamera()
    {
        Vector3 p = _aircraft.Position;
        Vector3 f = _aircraft.Forward;
        Vector3 up = _aircraft.Up;
        Vector3 right = _aircraft.Right;

        Vector3 eye;
        Vector3 camForward;
        Vector3 camUp;
        Vector3 camRight;

        if (_cockpit)
        {
            camForward = f;
            camUp = up;
            camRight = right;
            eye = p + up * Config.EYE_HEIGHT + f * Config.EYE_FORWARD;
        }
        else
        {
            // The reference "up" is mostly the aircraft's own roof with a dash
            // of world up, so the view banks with the aircraft but the
            // horizon does not spin wildly in a steep turn.
            Vector3 upRef = new Vector3(
                up.X * 0.65f,
                up.Y * 0.65f + 0.35f,
                up.Z * 0.65f).Normalized();

            eye = p - f * Config.CHASE_BACK + upRef * Config.CHASE_LIFT;

            // Keep the chase eye out of the hillside.
            float floor = WorldSim.SurfaceHeight(eye.X, eye.Z) + CHASE_GROUND_CLEARANCE;
            if (eye.Y < floor) eye = new Vector3(eye.X, floor, eye.Z);

            Vector3 aim = p + f * Config.CHASE_AIM;
            camForward = (aim - eye).Normalized();

            // A basis built from the view direction keeps the horizon level.
            Vector3 r = camForward.Cross(upRef);
            if (r.Length() < 0.2f) r = camForward.Cross(Vector3.Up);
            camRight = r.Normalized();
            camUp = camRight.Cross(camForward);
        }

        // Godot cameras look along -Z of their basis.
        var basis = new Basis(camRight, camUp, -camForward);
        _camera.GlobalTransform = new Transform3D(basis, eye);
        return eye;
    }
}
