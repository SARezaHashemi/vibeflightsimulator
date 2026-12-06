using Godot;

/**
 * Central tuning table — every magic number the game uses lives here.
 * Units are metres and seconds. Ported from js/config.js.
 */
public static class Config
{
    /* ---- units --------------------------------------------------------- */
    public const float KNOTS_PER_MPS = 1.94384449f; // 1 m/s = 1.94384449 kt

    /* ---- view ---------------------------------------------------------- */
    public const float FOV_DEG = 62.0f;

    /* ---- terrain ------------------------------------------------------- */
    public const int GRID_RADIUS = 34;   // cells between the aircraft and the edge of the world grid
    public const float CELL_SIZE = 110f; // fixed cell size in metres
    public const float CELL_MIN = 110f;
    public const float CELL_MAX = 300f;
    public const float FOG_START = 0.50f; // fraction of the draw distance where haze begins
    public const float FOG_CURVE = 1.4f;

    /* ---- world generation ---------------------------------------------- */
    public const int AIRPORT_SPACING = 10000;
    public const float AIRPORT_CHANCE = 0.78f;
    public const float AIRPORT_MIN_LENGTH = 950f;
    public const float AIRPORT_MAX_LENGTH = 1950f;
    public const float AIRPORT_MIN_WIDTH = 34f;
    public const float AIRPORT_MAX_WIDTH = 64f;
    public const float AIRPORT_MIN_ELEVATION = 25f;
    public const float AIRPORT_MAX_ELEVATION = 280f;
    public const float AIRPORT_CLEARANCE = 6000f;

    public const int CITY_SPACING = 8000;
    public const float CITY_CHANCE = 0.62f;
    /* Small towns ... */
    public const float CITY_MIN_RADIUS = 480f;
    public const float CITY_MAX_RADIUS = 900f;
    /* ... and the big cities that anchor the road network. */
    public const float CITY_METRO_CHANCE = 0.40f;
    public const float CITY_METRO_MIN_RADIUS = 1250f;
    public const float CITY_METRO_MAX_RADIUS = 2200f;
    public const float CITY_MAX_DISTANCE = 12500f;
    public const float CITY_DETAIL_DISTANCE = 2200f;
    public const float CITY_TREE_CLEARANCE = 80f;
    public const float CITY_AIRPORT_GAP = 700f;

    /* Intercity highways: long roads tying the towns and cities together. */
    public const float CITY_HIGHWAY_WIDTH = 18f;
    public const float CITY_HIGHWAY_MAX_LINK = 40000f;

    /* ---- flight model --------------------------------------------------
       Real F-4E numbers: 18,825 kg gross, 49.2 m² wing, 2 × J79 with
       159 kN of afterburning thrust (thrust/weight 0.86), Mach 2.2 flat
       out, ~120°/s roll. Inertias and control powers are scaled to that
       mass so the handling rates come out where the charts put them. */
    public const float MASS = 18825f;     // kg, gross weight
    public const float GRAVITY = 9.81f;
    public const float TRIM_ALPHA = 0.10f; // rad (~5.7°) hands-off angle of attack
    public const float PITCH_RATE = 0.85f; // rad/s at full stick, ~49°/s
    public const float ROLL_RATE = 2.10f;  // rad/s at full stick, ~120°/s
    public const float YAW_RATE = 0.55f;   // rad/s at full rudder, ~31°/s

    /* ---- aerodynamics --------------------------------------------------- */
    public const float RHO_SEA = 1.225f;
    public const float SCALE_HEIGHT = 8500f;
    public const float WING_AREA = 49.2f;   // m²
    public const float WING_SPAN = 11.7f;   // m
    public const float CL_ALPHA = 3.60f;    // per rad, finite-wing slope (AR 2.77)
    public const float CL_MAX = 1.35f;
    public const float ALPHA_STALL = 0.30f; // rad (~17°)
    public const float CD0 = 0.0224f;       // clean zero-lift drag
    public const float CD_STALL = 0.90f;
    public const float CY_BETA = 0.45f;
    public const float OSWALD = 0.75f;

    /* Transonic wave drag: a bump through Mach 1 that leaves a small
       supersonic residue, so sea level tops out near Mach 1.15 while the
       thin air upstairs still allows the real Mach 2.2. */
    public const float MACH_CRIT = 0.88f;
    public const float MACH_PEAK = 1.08f;
    public const float CD_WAVE = 0.018f;
    public const float SPEED_OF_SOUND = 340f; // m/s, sea-level reference

    /* ---- rotational dynamics -------------------------------------------- */
    public static readonly (float pitch, float roll, float yaw) INERTIA = (260000f, 130000f, 380000f);
    public const float PITCH_DAMP = 150000f;
    public const float ROLL_DAMP = 100000f;
    public const float YAW_DAMP = 160000f;
    public const float STABILITY_PITCH = 400000f;
    public const float STABILITY_YAW = 250000f;
    public const float THROTTLE_RATE = 0.55f;
    public const float CONTROL_SMOOTHING = 9f;

    /* ---- engines: 2 × J79-GE-17A turbojet -------------------------------- */
    public const float THRUST_MIL = 105600f;  // N, both engines dry (2 × 52.8 kN)
    public const float THRUST_AB = 159200f;   // N, both engines in afterburner
    public const float MIL_THROTTLE = 0.85f;  // lever position where AB lights
    public const float RAM_THRUST_PER_MACH = 0.10f; // ram compression adds thrust
    public const float THRUST_CEILING_ALT = 12000f;  // m, above the tropopause
    public const float THRUST_CEILING_FADE = 0.06f;  // thrust loss per 1000 m above it
    public const float ENGINE_IDLE = 0.05f;
    public const float ENGINE_SPOOL_UP = 1.3f;
    public const float ENGINE_SPOOL_DOWN = 2.1f;
    public const float THRUST_LAPSE = 0.48f;  // thrust ∝ density ratio^lapse
    public const float EYE_HEIGHT = 1.45f;
    public const float EYE_FORWARD = 4.6f;

    /* ---- cameras --------------------------------------------------------- */
    public const float CHASE_BACK = 24f;
    public const float CHASE_LIFT = 6f;
    public const float CHASE_AIM = 10f;
    public const float COCKPIT_CULL = 1.6f;

    /* ---- landing gear and ground handling -------------------------------- */
    public const float GEAR_RATE = 1.0f;    // full travel in one second
    public const float GEAR_DRAG = 0.012f;
    public const float GEAR_HEIGHT = 1.6f;
    public const float ROTATE_SPEED = 100f; // m/s, ~194 kt
    public const float WHEELBASE = 8f;
    public const float MAX_STEER = 0.50f;
    public const float STEER_RATE = 2.2f;
    public const float TAKEOFF_GRACE = 0.7f;
    public const float MAX_GROUND_SLOPE = 0.55f;
    public const float MAX_TAXI_SLOPE = 0.28f;
    public const float TAXI_SLOPE_SPEED = 2.0f;

    /* ---- start state ------------------------------------------------------ */
    public static readonly Vector3 START = new(0f, 400f, -300f);
    public const float START_SPEED = 110f;
    public const float START_THROTTLE = 0.72f;

    /* ---- look & lighting -----------------------------------------------------
       Every world colour is named here so the whole look can be tuned in one
       place. The aircraft is an imported, textured GLB, so its colours live
       with the asset. All surface colours are plain albedo — the sun and
       ambient lights (below) do the shading, so what you set is what you get
       under the lit side; the ambient fill lifts the shaded side. */

    /* sky */
    public static readonly Color SKY_TOP = new(38f / 255f, 92f / 255f, 164f / 255f);
    public static readonly Color SKY_HORIZON = new(198f / 255f, 215f / 255f, 229f / 255f);
    public static readonly Color SKY_GROUND_HORIZON = new(164f / 255f, 178f / 255f, 190f / 255f);
    public static readonly Color GROUND_BOTTOM = new(84f / 255f, 98f / 255f, 110f / 255f);
    public const float SKY_CURVE = 0.12f;          // how fast the zenith colour takes over
    public const float GROUND_CURVE = 0.08f;
    public const float SKY_ENERGY = 1.00f;
    public const float GROUND_ENERGY = 0.65f;
    public const float SUN_DISC_ANGLE = 2.0f;      // angular size of the sun in the sky
    public const float SUN_DISC_CURVE = 0.08f;

    /* haze: thin blue aerial perspective, a little warmer towards the sun */
    public const float FOG_BEGIN = 4500f;      // m, where the haze starts
    public const float FOG_END = 28000f;       // m, where it is full
    public const float FOG_DEPTH_CURVE = 1.8f; // how quickly it builds
    public static readonly Color FOG_COLOR = new(176f / 255f, 196f / 255f, 214f / 255f);
    public const float FOG_LIGHT_ENERGY = 1.0f;
    public const float FOG_SUN_SCATTER = 0.15f;
    public const float FOG_AERIAL_PERSPECTIVE = 0.65f;
    public const float FOG_SKY_AFFECT = 0.0f;  // the sky itself is never fogged

    /* lights */
    public static readonly Color SUN_COLOR = new(1.00f, 0.97f, 0.92f);  // near-neutral noon sun
    public const float SUN_ENERGY = 1.00f;
    public const float SUN_ANGULAR_SIZE = 0.5f;                         // degrees, soft shadow edges
    public const float SUN_SHADOW_MAX_DISTANCE = 2600f;                 // m of soft shadows
    public static readonly Color AMBIENT_COLOR = new(0.35f, 0.45f, 0.62f);  // cool sky fill
    public const float AMBIENT_ENERGY = 0.35f;
    public static readonly Color FILL_COLOR = new(0.55f, 0.68f, 0.85f);     // shadow-side bounce
    public const float FILL_ENERGY = 0.22f;
    public static readonly Vector3 FILL_DIR = new(0.40f, 0.20f, 0.55f);     // from the sun's opposite side

    /* tone mapping & grading */
    public const float TONEMAP_EXPOSURE = 1.05f;
    public const float TONEMAP_WHITE = 5.0f;
    public const float ADJUSTMENT_BRIGHTNESS = 1.0f;
    public const float ADJUSTMENT_SATURATION = 1.10f;
    public const float ADJUSTMENT_CONTRAST = 1.10f;

    /* bloom for sunlit clouds and highlights */
    public const float GLOW_INTENSITY = 0.30f;
    public const float GLOW_STRENGTH = 0.90f;
    public const float GLOW_BLOOM = 0.05f;
    public const float GLOW_HDR_THRESHOLD = 1.10f;

    /* screen-space contact shading under trees, buildings and the aircraft */
    public const float SSAO_RADIUS = 6.0f;
    public const float SSAO_INTENSITY = 1.2f;
    public const float SSAO_POWER = 1.5f;
    public const float SSAO_DETAIL = 0.4f;

    /* terrain height bands */
    public static readonly Color WET_SAND = new(150f / 255f, 132f / 255f, 102f / 255f);
    public static readonly Color BEACH_SAND = new(222f / 255f, 205f / 255f, 168f / 255f);
    public static readonly Color DUNE_GRASS = new(138f / 255f, 146f / 255f, 98f / 255f);
    public static readonly Color MEADOW = new(74f / 255f, 105f / 255f, 54f / 255f);
    public static readonly Color PASTURE = new(66f / 255f, 96f / 255f, 52f / 255f);
    public static readonly Color DRY_FIELD = new(158f / 255f, 142f / 255f, 100f / 255f);
    public static readonly Color SCREE_LOW = new(128f / 255f, 120f / 255f, 104f / 255f);
    public static readonly Color SCREE_HIGH = new(150f / 255f, 144f / 255f, 132f / 255f);
    public static readonly Color ROCK = new(160f / 255f, 158f / 255f, 152f / 255f);
    public static readonly Color SNOW_LOW = new(218f / 255f, 224f / 255f, 232f / 255f);
    public static readonly Color SNOW_HIGH = new(248f / 255f, 250f / 255f, 252f / 255f);

    /* per-face terrain modifiers */
    public static readonly Color PATCH_LUSH = new(58f / 255f, 92f / 255f, 50f / 255f);   // deep green forests/pasture
    public static readonly Color PATCH_DRY = new(176f / 255f, 162f / 255f, 112f / 255f);  // straw fields
    public static readonly Color SLOPE_ROCK = new(132f / 255f, 124f / 255f, 110f / 255f); // bare rock under the snow line
    public static readonly Color SLOPE_ROCK_SNOW = new(176f / 255f, 180f / 255f, 188f / 255f);

    /* water */
    public static readonly Color WATER = new(20f / 255f, 70f / 255f, 120f / 255f);
    public static readonly Color WATER_CREST = new(82f / 255f, 140f / 255f, 170f / 255f);
    public static readonly Color WATER_LAGOON = new(62f / 255f, 150f / 255f, 148f / 255f);

    /* trees */
    public const int TREE_RANGE = 24;
    public const float TREE_MAX_DISTANCE = 2400f;
    public const float TREE_PATCH = 0.52f;
    public const float TREE_WOODS_DENSITY = 0.55f;
    public const float TREE_SCATTER_DENSITY = 0.08f;
    public const float TREE_MIN_GROUND = 5f;
    public const float TREE_MAX_GROUND = 290f;
    public const float TREE_MAX_HEIGHT = 24f; // tallest scaled variant, used for collision broad-phase padding
    public const float TREE_RUNWAY_CLEARANCE = 80f;
    public const float TREE_APPROACH_CLEARANCE = 500f;
    public const float TREE_COLLISION_MARGIN = 2.5f;

    /* clouds */
    public static readonly Color CLOUD_LIT = new(255f / 255f, 253f / 255f, 248f / 255f);
    public static readonly Color CLOUD_SHADE = new(205f / 255f, 214f / 255f, 226f / 255f);

    /* city */
    public static readonly Color CITY_ASPHALT = new(92f / 255f, 92f / 255f, 92f / 255f);
    public static readonly Color CITY_HIGHWAY = new(80f / 255f, 80f / 255f, 86f / 255f);
    public static readonly Color CITY_ROAD_LINE = new(198f / 255f, 192f / 255f, 172f / 255f);
    public static readonly Color CITY_PARK = new(74f / 255f, 104f / 255f, 64f / 255f);
    public static readonly Color[] BUILDING_TINTS =
    {
        new(154f / 255f, 152f / 255f, 146f / 255f),  // concrete
        new(134f / 255f, 138f / 255f, 140f / 255f),  // grey stone
        new(162f / 255f, 152f / 255f, 134f / 255f),  // sandstone
        new(118f / 255f, 130f / 255f, 140f / 255f),  // blue-grey glass
        new(140f / 255f, 126f / 255f, 112f / 255f),  // brick
        new(176f / 255f, 174f / 255f, 168f / 255f),  // pale render
        new(108f / 255f, 114f / 255f, 120f / 255f),  // dark steel
    };

    /* airport */
    public static readonly Color RUNWAY_ASPHALT = new(66f / 255f, 67f / 255f, 70f / 255f);
    public static readonly Color CONCRETE = new(148f / 255f, 146f / 255f, 140f / 255f);
    public static readonly Color MARKING = new(235f / 255f, 235f / 255f, 230f / 255f);
    public static readonly Color HANGAR = new(152f / 255f, 148f / 255f, 140f / 255f);
    public static readonly Color TOWER = new(180f / 255f, 178f / 255f, 172f / 255f);
    public static readonly Color TOWER_GLASS = new(110f / 255f, 140f / 255f, 160f / 255f);

    public const float SEA_LEVEL = 0f;

    // Direction the sun sits in the sky (used by the light and any baked shading).
    // ~46° elevation, south-west: shadows are readable but the ground still
    // catches a strong key across the whole map.
    public static readonly Vector3 SUN_DIR = new(-0.42f, 0.72f, -0.55f);

    /* ---- clouds ------------------------------------------------------------ */
    public const float CLOUD_CELL = 1600f;
    public const int CLOUD_RANGE = 7;
    public const float CLOUD_DENSITY = 0.48f;
    public const float CLOUD_BASE_MIN = 850f;
    public const float CLOUD_BASE_MAX = 1900f;
    public const float CLOUD_MAX_DISTANCE = 11000f;
}
