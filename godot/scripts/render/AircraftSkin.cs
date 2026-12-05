using Godot;

/**
 * Paint schemes for the F-4 Phantom II.
 *
 * Every skin is the same airframe (AircraftAsset.Build) painted with a
 * different palette and baked into its own GLB by tools/ExportAircraft.tscn.
 * At runtime AircraftModel loads the selected skin and can swap to another
 * by instancing that skin's GLB; the gear node names are identical across
 * every file, so posing still works.
 */
public sealed class AircraftSkin
{
    public readonly string Id;
    public readonly string DisplayName;
    public readonly string GlbPath;
    public readonly Palette Paint;

    public sealed class Palette
    {
        /** Upper-surface camouflage patch colours, used cyclically. */
        public readonly Color[] Camo;

        public readonly Color Belly;
        public readonly Color Side;
        public readonly Color Accent;
        public readonly Color Nose;
        public readonly Color Intake;
        public readonly Color Glass;
        public readonly Color Metal;
        public readonly Color Tyre;

        /** Country fin flash, painted as three horizontal bands. */
        public readonly bool HasFinFlash;
        public readonly Color Flash1, Flash2, Flash3;

        public Palette(
            Color[] camo, Color belly, Color side, Color accent,
            Color nose, Color intake, Color glass, Color metal, Color tyre,
            bool hasFinFlash = false,
            Color flash1 = default, Color flash2 = default, Color flash3 = default)
        {
            Camo = camo;
            Belly = belly;
            Side = side;
            Accent = accent;
            Nose = nose;
            Intake = intake;
            Glass = glass;
            Metal = metal;
            Tyre = tyre;
            HasFinFlash = hasFinFlash;
            Flash1 = flash1;
            Flash2 = flash2;
            Flash3 = flash3;
        }
    }

    private AircraftSkin(string id, string displayName, Palette paint)
    {
        Id = id;
        DisplayName = displayName;
        Paint = paint;
        GlbPath = $"res://assets/models/aircraft/f4_phantom_{id}.glb";
    }

    private static Color Rgb(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

    /** Every skin, in the order the V key cycles through them. */
    public static readonly AircraftSkin[] All =
    {
        // Classic South-East Asia camouflage: two greens and a tan over a
        // pale grey underside.
        new("usaf_sea", "USAF SEA", new Palette(
            new[]
            {
                Rgb(58, 72, 48),    // olive drab
                Rgb(156, 134, 92),  // tan
                Rgb(104, 84, 58),   // brown
            },
            belly: Rgb(172, 182, 190),
            side: Rgb(58, 72, 48),
            accent: Rgb(42, 50, 40),
            nose: Rgb(38, 42, 38),
            intake: Rgb(26, 28, 28),
            glass: Rgb(44, 70, 92),
            metal: Rgb(126, 132, 136),
            tyre: Rgb(34, 35, 38))),

        // Modern two-tone grey, the scheme most USAF Phantoms retired in.
        new("usaf_grey", "USAF GREY", new Palette(
            new[]
            {
                Rgb(126, 136, 146),
                Rgb(164, 172, 180),
                Rgb(104, 114, 124),
            },
            belly: Rgb(194, 200, 208),
            side: Rgb(126, 136, 146),
            accent: Rgb(72, 80, 88),
            nose: Rgb(44, 46, 48),
            intake: Rgb(26, 28, 30),
            glass: Rgb(44, 70, 92),
            metal: Rgb(132, 138, 142),
            tyre: Rgb(34, 35, 38))),

        // Imperial Iranian / Islamic Republic of Iran Air Force: sand, brown
        // and olive over pale blue, with the green-white-red fin flash.
        new("iran", "IRAN AIR FORCE", new Palette(
            new[]
            {
                Rgb(198, 176, 128), // sand
                Rgb(128, 102, 64),  // brown
                Rgb(92, 104, 70),   // olive
            },
            belly: Rgb(166, 190, 204),
            side: Rgb(198, 176, 128),
            accent: Rgb(76, 84, 58),
            nose: Rgb(40, 44, 36),
            intake: Rgb(26, 28, 28),
            glass: Rgb(44, 70, 92),
            metal: Rgb(126, 132, 136),
            tyre: Rgb(34, 35, 38),
            hasFinFlash: true,
            flash1: Rgb(40, 122, 64),
            flash2: Rgb(232, 236, 238),
            flash3: Rgb(196, 44, 46))),

        // US Navy gull grey over white with a red squadron fin flash.
        new("usn", "US NAVY", new Palette(
            new[]
            {
                Rgb(146, 156, 166), // gull grey
                Rgb(178, 186, 194),
                Rgb(118, 128, 138),
            },
            belly: Rgb(228, 232, 236),
            side: Rgb(146, 156, 166),
            accent: Rgb(176, 38, 42),
            nose: Rgb(42, 44, 46),
            intake: Rgb(26, 28, 30),
            glass: Rgb(44, 70, 92),
            metal: Rgb(150, 154, 158),
            tyre: Rgb(34, 35, 38),
            hasFinFlash: true,
            flash1: Rgb(176, 38, 42),
            flash2: Rgb(232, 236, 238),
            flash3: Rgb(40, 62, 116))),
    };
}
