using System.Collections.Generic;
using Godot;

/**
 * Cities: a street grid, buildings and the intercity highways that tie the
 * settlements together. Port of the generation and collision halves of
 * js/city.js (rendering in CityRender.cs).
 *
 * Two sizes share one generator:
 *   - towns are small, low-rise and spread out, with empty field blocks and
 *     a guaranteed landmark tower at the centre;
 *   - cities (metros) are large, have a dense downtown core with a guaranteed
 *     cluster of towers, mid-rise districts around it and low-rise suburbs.
 *
 * Every settlement is a proper rectangular grid bounded by a ring road, so
 * the streets end on clean intersections instead of the ragged circular
 * stubs the old disc-clipped grid produced. Street and highway quads are
 * subdivided every ~45 m so they follow the terrain instead of cutting
 * through hills.
 */
public static class CityGen
{
    private const int AVENUE_EXTRA = 10;
    private const int AVENUE_EVERY = 4;
    private const float STREET_LIFT = 0.22f;
    private const float HIGHWAY_LIFT = 0.18f;
    private const float FOUNDATION = 2.5f;
    private const float STRIKE_MARGIN = 2.0f;
    private const float ROAD_SEGMENT = 45f;
    private const float HIGHWAY_SEGMENT = 64f;
    private const float RING_EXTRA = 8f;

    public class City
    {
        public float X, Z;      // centre
        public float Radius;    // half-width of the square street grid
        public float Extent;    // extent of the grid, == Radius
        public float Angle;     // street-grid rotation
        public float Block;     // block pitch
        public float Street;    // ordinary street width
        public float Ground;
        public float Core;      // downtown radius (metros only, 0 for towns)
        public bool Metro;
        public int I, K;
    }

    public class StreetQuad
    {
        public Vector3[] Corners;
        public Color Tint;
    }

    public class Building
    {
        public float X, Z, Ground, Width, Depth, Height, Angle;
        public Color Tint;
        public float Shade;
        public float Foundation;
        public float Radius; // rough plan radius for the swept strike test
    }

    public class Geometry
    {
        public List<StreetQuad> Grounds = new();
        public List<Building> Buildings = new();
    }

    /** A long road between two settlements, already sampled to follow terrain. */
    public class Highway
    {
        public Vector3[] Points;
        public float Width;
        public float Radius;
        public Vector3 Centre;
        public (int ai, int ak, int bi, int bk) Key;
    }

    private static readonly Dictionary<long, City> CityCache = new();
    private static readonly Dictionary<long, Geometry> GeometryCache = new();
    private static readonly Dictionary<long, List<City>> LinksCache = new();
    private static readonly Dictionary<(int, int, int, int), Highway> HighwayCache = new();

    private static long CellKey(int i, int k) => (long)i * 1000003 + k;

    /** One deterministic city from a grid cell, or null if the cell is empty. */
    public static City CityCell(int i, int k)
    {
        long key = CellKey(i, k);
        if (CityCache.TryGetValue(key, out City cached)) return cached;

        City city = null;
        if (WorldSim.Hash(i, k, 201) <= Config.CITY_CHANCE)
        {
            bool metro = WorldSim.Hash(i, k, 208) < Config.CITY_METRO_CHANCE;
            float radius = metro
                ? Config.CITY_METRO_MIN_RADIUS +
                    (float)WorldSim.Hash(i, k, 204) * (Config.CITY_METRO_MAX_RADIUS - Config.CITY_METRO_MIN_RADIUS)
                : Config.CITY_MIN_RADIUS +
                    (float)WorldSim.Hash(i, k, 204) * (Config.CITY_MAX_RADIUS - Config.CITY_MIN_RADIUS);

            // Metros sit near the middle of a cell, so the highway network
            // meets at a node; towns scatter like villages.
            float jitter = metro ? 0.30f : 0.78f;
            float x = (float)((i + 0.5 + (WorldSim.Hash(i, k, 202) - 0.5) * jitter) * Config.CITY_SPACING);
            float z = (float)((k + 0.5 + (WorldSim.Hash(i, k, 203) - 0.5) * jitter) * Config.CITY_SPACING);

            // Give airfield plateaus room, but allow a city to sit alongside.
            bool clear = true;
            foreach (WorldSim.Airport airport in WorldSim.AirportsNear(x, z, radius + 4000))
            {
                if (Mathf.Sqrt((airport.X - x) * (airport.X - x) + (airport.Z - z) * (airport.Z - z)) <
                    radius + airport.FlattenInner + Config.CITY_AIRPORT_GAP)
                {
                    clear = false;
                    break;
                }
            }

            if (clear)
            {
                // Coastal sites are fine, but a city needs mostly dry ground
                // and a gradient its streets can follow. Metros are pickier:
                // a downtown needs a wide, gently sloping site.
                int dry = 0, samples = 0;
                float lowest = float.PositiveInfinity, highest = float.NegativeInfinity;
                for (int a = -2; a <= 2; a++)
                {
                    for (int b = -2; b <= 2; b++)
                    {
                        float ground = WorldSim.TerrainHeight(x + a * radius * 0.42f, z + b * radius * 0.42f);
                        samples++;
                        if (ground > Config.SEA_LEVEL + 2)
                        {
                            dry++;
                            lowest = Mathf.Min(lowest, ground);
                            highest = Mathf.Max(highest, ground);
                        }
                    }
                }

                float dryShare = metro ? 0.70f : 0.60f;
                float relief = metro ? 60 + radius * 0.10f : 70 + radius * 0.15f;
                bool gentle = dry >= samples * dryShare && highest - lowest < relief;
                if (gentle)
                {
                    // A real settlement is a grid with a ring road, not a
                    // disc. Choose the block pitch and let the grid define
                    // the footprint: an integer number of blocks each way.
                    float block = metro
                        ? 120 + (float)WorldSim.Hash(i, k, 206) * 55
                        : 88 + (float)WorldSim.Hash(i, k, 206) * 46;
                    int lines = Mathf.Max(2, Mathf.RoundToInt(radius / block));
                    float extent = lines * block;

                    city = new City
                    {
                        X = x, Z = z, Radius = extent, Extent = extent,
                        Angle = (float)WorldSim.Hash(i, k, 205) * Mathf.Pi,
                        Block = block,
                        Street = metro
                            ? 16 + (float)WorldSim.Hash(i, k, 207) * 5
                            : 12 + (float)WorldSim.Hash(i, k, 207) * 6,
                        Ground = WorldSim.TerrainHeight(x, z),
                        Core = metro ? extent * (0.24f + 0.08f * (float)WorldSim.Hash(i, k, 209)) : 0,
                        Metro = metro,
                        I = i, K = k,
                    };
                }
            }
        }

        CityCache[key] = city;
        return city;
    }

    /** Cities whose footprint comes within `radius` of a point. */
    public static List<City> CitiesNear(float x, float z, float radius)
    {
        float pad = radius + Config.CITY_METRO_MAX_RADIUS * 1.5f;
        int i0 = Mathf.FloorToInt((x - pad) / Config.CITY_SPACING) - 1;
        int i1 = Mathf.CeilToInt((x + pad) / Config.CITY_SPACING) + 1;
        int k0 = Mathf.FloorToInt((z - pad) / Config.CITY_SPACING) - 1;
        int k1 = Mathf.CeilToInt((z + pad) / Config.CITY_SPACING) + 1;

        var cities = new List<City>();
        for (int i = i0; i <= i1; i++)
        {
            for (int k = k0; k <= k1; k++)
            {
                City city = CityCell(i, k);
                if (city == null) continue;
                if (Mathf.Sqrt((city.X - x) * (city.X - x) + (city.Z - z) * (city.Z - z)) <=
                    radius + city.Radius * 1.45f)
                    cities.Add(city);
            }
        }
        return cities;
    }

    /** True inside (or within `margin` of) any city's footprint. */
    public static bool NearCity(float x, float z, float margin = 0)
    {
        foreach (City city in CitiesNear(x, z, margin))
        {
            if (Mathf.Sqrt((city.X - x) * (city.X - x) + (city.Z - z) * (city.Z - z)) <=
                city.Radius * 1.42f + margin)
                return true;
        }
        return false;
    }

    // ------------------------------------------------------------- neighbours

    /**
     * The (up to two) nearest settlements this one actually has a usable
     * highway to. Trying the nearest few in order, rather than only the
     * single nearest, keeps the network connected where a direct road would
     * have to cross water or a runway.
     */
    private static List<City> Links(City city)
    {
        long key = CellKey(city.I, city.K);
        if (LinksCache.TryGetValue(key, out List<City> cached)) return cached;

        var candidates = new List<(float distance, City city)>();

        // Search far enough out to reach the longest permitted highway.
        int reach = Mathf.Min(6, Mathf.CeilToInt(Config.CITY_HIGHWAY_MAX_LINK / Config.CITY_SPACING));
        for (int di = -reach; di <= reach; di++)
        {
            for (int dk = -reach; dk <= reach; dk++)
            {
                if (di == 0 && dk == 0) continue;
                City other = CityCell(city.I + di, city.K + dk);
                if (other == null) continue;
                float distance =
                    (other.X - city.X) * (other.X - city.X) +
                    (other.Z - city.Z) * (other.Z - city.Z);
                if (distance > Config.CITY_HIGHWAY_MAX_LINK * Config.CITY_HIGHWAY_MAX_LINK) continue;
                candidates.Add((distance, other));
            }
        }
        candidates.Sort((left, right) => left.distance.CompareTo(right.distance));

        // Metros are the hubs of the network, so they get one more road out
        // of them than a village does.
        int maxLinks = city.Metro ? 3 : 2;
        var links = new List<City>();
        foreach ((float distance, City other) in candidates)
        {
            if (links.Count >= maxLinks) break;
            if (HighwayFor(city, other) != null) links.Add(other);
        }

        // A settlement cut off by water, mountains or a runway still gets the
        // one road its nearest neighbour can offer: a last-resort route is
        // better than an unreachable town.
        if (links.Count == 0 && candidates.Count > 0)
        {
            City nearest = candidates[0].city;
            if (HighwayFor(city, nearest, true) != null) links.Add(nearest);
        }

        LinksCache[key] = links;
        return links;
    }

    // --------------------------------------------------------------- highways

    /** Highways whose extent comes within `radius` of a point. */
    public static List<Highway> HighwaysNear(float x, float z, float radius)
    {
        var roads = new List<Highway>();
        var seen = new HashSet<(int, int, int, int)>();

        // A road near the point has both ends within `max link` of it, and
        // even the furthest city centre is one grid radius beyond its ring.
        float pad = radius + Config.CITY_HIGHWAY_MAX_LINK + Config.CITY_METRO_MAX_RADIUS;
        int i0 = Mathf.FloorToInt((x - pad) / Config.CITY_SPACING) - 1;
        int i1 = Mathf.CeilToInt((x + pad) / Config.CITY_SPACING) + 1;
        int k0 = Mathf.FloorToInt((z - pad) / Config.CITY_SPACING) - 1;
        int k1 = Mathf.CeilToInt((z + pad) / Config.CITY_SPACING) + 1;

        for (int i = i0; i <= i1; i++)
        {
            for (int k = k0; k <= k1; k++)
            {
                City city = CityCell(i, k);
                if (city == null) continue;

                // Walking each city's own links visits every road once from
                // either end, without scanning every cell pair in the area.
                foreach (City other in Links(city))
                {
                    Highway highway = HighwayFor(city, other);
                    if (highway == null) continue;
                    if (!seen.Add(highway.Key)) continue;

                    float distance = Mathf.Sqrt(
                        (highway.Centre.X - x) * (highway.Centre.X - x) +
                        (highway.Centre.Z - z) * (highway.Centre.Z - z));
                    if (distance <= radius + highway.Radius)
                        roads.Add(highway);
                }
            }
        }

        return roads;
    }

    private static Highway HighwayFor(City a, City b, bool force = false)
    {
        var key = CellKey(a.I, a.K) < CellKey(b.I, b.K)
            ? (a.I, a.K, b.I, b.K)
            : (b.I, b.K, a.I, a.K);
        if (HighwayCache.TryGetValue(key, out Highway cached) && (cached != null || !force))
            return cached;

        Highway highway = BuildHighway(a, b, key, force);
        HighwayCache[key] = highway;
        return highway;
    }

    /**
     * Distance from a city centre to where a ray meets its ring road. The
     * grid is a rotated square, so a fixed `Extent + n` offset lands inside
     * the footprint on diagonal links and leaves the road floating outside
     * it on axis links.
     */
    private static float RingDistance(City city, float dirX, float dirZ)
    {
        float cos = Mathf.Cos(city.Angle);
        float sin = Mathf.Sin(city.Angle);
        float localX = dirX * cos + dirZ * sin;
        float localZ = -dirX * sin + dirZ * cos;
        float reach = Mathf.Max(Mathf.Abs(localX), Mathf.Abs(localZ));
        return reach < 1e-5f ? city.Extent : city.Extent / reach;
    }

    private static Highway BuildHighway(City a, City b, (int, int, int, int) key, bool force = false)
    {
        float dx = b.X - a.X, dz = b.Z - a.Z;
        float distance = Mathf.Sqrt(dx * dx + dz * dz);
        if (distance < 400 || distance > Config.CITY_HIGHWAY_MAX_LINK) return null;

        float dirX = dx / distance, dirZ = dz / distance;

        // Meet the ring road exactly: the ribbon overlaps the asphalt at both
        // ends instead of stopping short or cutting through the blocks.
        float startT = RingDistance(a, dirX, dirZ);
        float endT = RingDistance(b, -dirX, -dirZ);
        float span = distance - startT - endT;
        if (span < 150) return null;

        Vector2 start = new(a.X + dirX * startT, a.Z + dirZ * startT);
        Vector2 end = new(b.X - dirX * endT, b.Z - dirZ * endT);

        // Curved roads read better than ruler lines. The route gets a small
        // random sway, then progressively wider detours around obstacles.
        float sway = ((float)WorldSim.Hash(a.I + a.K, b.I + b.K, 411) - 0.5f) * span * 0.10f;
        float swaySign = WorldSim.Hash(a.I, b.K, 412) < 0.5 ? -1f : 1f;
        Vector2 perp = new(-dirZ, dirX);
        int steps = Mathf.Clamp(Mathf.CeilToInt(span * 1.1f / HIGHWAY_SEGMENT), 4, 400);
        float stepLength = span * 1.1f / steps;

        Vector3[] TryRoute(float bend, float maxGradient, float maxWater, bool ignoreRunways = false)
        {
            Vector2 mid = (start + end) * 0.5f + perp * bend;
            var points = new Vector3[steps + 1];
            bool usable = true;
            float waterRun = 0, longestWater = 0;

            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                float u = 1 - t;
                float px = u * u * start.X + 2 * u * t * mid.X + t * t * end.X;
                float pz = u * u * start.Y + 2 * u * t * mid.Y + t * t * end.Y;

                float ground = WorldSim.TerrainHeight(px, pz);
                bool wet = ground <= Config.SEA_LEVEL + 1.5f;
                if (wet)
                {
                    waterRun += stepLength;
                    longestWater = Mathf.Max(longestWater, waterRun);
                }
                else
                {
                    waterRun = 0;
                }

                // Skip roads that would have to climb a cliff or cross a runway.
                if (s % 4 == 0)
                {
                    if (!wet && WorldSim.TerrainGradient(px, pz).Length() > maxGradient)
                    {
                        usable = false;
                        break;
                    }

                    if (!ignoreRunways)
                    {
                        foreach (WorldSim.Airport airport in WorldSim.AirportsNear(px, pz, 300))
                        {
                            if (WorldSim.IsOnRunway(airport, px, pz, 160))
                            {
                                usable = false;
                                break;
                            }
                        }
                        if (!usable) break;
                    }
                }

                // Short water hops ride a low causeway just above the sea;
                // long ones are not roads and the next bend gets tried.
                points[s] = new Vector3(px, Mathf.Max(ground, Config.SEA_LEVEL + 0.4f) + HIGHWAY_LIFT, pz);
            }

            return usable && longestWater <= maxWater ? points : null;
        }

        Highway Finish(Vector3[] points, float bend)
        {
            return new Highway
            {
                Points = points,
                Width = Config.CITY_HIGHWAY_WIDTH,
                Radius = span * 0.6f + Mathf.Abs(bend) + Config.CITY_HIGHWAY_WIDTH,
                Centre = new Vector3((start.X + end.X) * 0.5f, 0, (start.Y + end.Y) * 0.5f),
                Key = key,
            };
        }

        // Detours are measured against the span, not the random sway, so an
        // unlucky hash cannot collapse every attempt onto the same line.
        foreach (float factor in new[] { 0f, 1f, -1f, 0.55f, -0.55f, 1.7f, -1.7f, 2.6f, -2.6f })
        {
            float bend = sway + swaySign * span * 0.10f * factor;
            Vector3[] points = TryRoute(bend, 0.75f, 500f);
            if (points != null) return Finish(points, bend);
        }

        // Last resort for an isolated town: a mountain-pass road that follows
        // whatever ground it finds, plus a longer causeway over water. Losing
        // the settlement from the network is worse than a steep road.
        float water = force ? float.PositiveInfinity : 900f;
        Vector3[] fallback = TryRoute(0, float.PositiveInfinity, water, force);
        return fallback == null ? null : Finish(fallback, 0);
    }

    // --------------------------------------------------------------- geometry

    public static Geometry GetGeometry(City city)
    {
        long key = CellKey(city.I, city.K);
        if (GeometryCache.TryGetValue(key, out Geometry cached)) return cached;

        var geometry = new Geometry();
        float cos = Mathf.Cos(city.Angle);
        float sin = Mathf.Sin(city.Angle);
        float extent = city.Extent;
        float block = city.Block;
        int lines = Mathf.RoundToInt(extent / block);

        Vector2 ToWorld(float a, float b) => new(
            city.X + a * cos - b * sin,
            city.Z + a * sin + b * cos);

        void AddQuad(Vector2[] worldCorners, Color tint)
        {
            var corners = new Vector3[4];
            for (int idx = 0; idx < 4; idx++)
            {
                float ground = WorldSim.TerrainHeight(worldCorners[idx].X, worldCorners[idx].Y);
                corners[idx] = new Vector3(worldCorners[idx].X, ground + STREET_LIFT, worldCorners[idx].Y);
            }

            // Wind the quad up-facing: callers list corners in (+a, then +b)
            // order, which faces down in a Y-up system, so reverse them.
            System.Array.Reverse(corners);

            // No asphalt on the water: coastal blocks stop at the shore.
            foreach (Vector3 corner in corners)
            {
                if (corner.Y - STREET_LIFT <= Config.SEA_LEVEL + 0.6f) return;
            }

            geometry.Grounds.Add(new StreetQuad { Corners = corners, Tint = tint });
        }

        void AddGround(float a0, float a1, float b0, float b1, Color tint)
        {
            AddQuad(new[] { ToWorld(a0, b0), ToWorld(a1, b0), ToWorld(a1, b1), ToWorld(a0, b1) }, tint);
        }

        /* ---- street grid ----
           Every line runs the full width of the grid, so the streets meet the
           ring road at clean right angles instead of the ragged sawtooth edge
           of a disc-clipped network. Half-widths are shared with the block
           layout below, so buildings sit inside the kerbs. */
        float StreetHalf(int line)
        {
            int tier = ((line % AVENUE_EVERY) + AVENUE_EVERY) % AVENUE_EVERY;
            float width = city.Street + (tier == 0 ? AVENUE_EXTRA : 0);
            if (Mathf.Abs(line) == lines) width += RING_EXTRA;
            return width * 0.5f;
        }

        // Split a run of road into ~45 m pieces so the asphalt climbs hills.
        void AddAlong(float a0, float a1, float b0, float b1)
        {
            int segments = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / ROAD_SEGMENT));
            for (int s = 0; s < segments; s++)
            {
                float t0 = a0 + (a1 - a0) * (s / (float)segments);
                float t1 = a0 + (a1 - a0) * ((s + 1) / (float)segments);
                AddGround(t0, t1, b0, b1, Config.CITY_ASPHALT);
            }
        }

        void AddAcross(float b0, float b1, float a0, float a1)
        {
            int segments = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(b1 - b0) / ROAD_SEGMENT));
            for (int s = 0; s < segments; s++)
            {
                float t0 = b0 + (b1 - b0) * (s / (float)segments);
                float t1 = b0 + (b1 - b0) * ((s + 1) / (float)segments);
                AddGround(a0, a1, t0, t1, Config.CITY_ASPHALT);
            }
        }

        for (int m = -lines; m <= lines; m++)
        {
            float offset = m * block;
            float half = StreetHalf(m);

            // Streets running along the first axis cover the full grid, so
            // every intersection is paved exactly once.
            AddAlong(-extent, extent, offset - half, offset + half);

            // The cross streets stop at the kerb of the parallel streets
            // instead of being laid over them (which caused z-fighting).
            for (int q = -lines; q < lines; q++)
            {
                float b0 = q * block + StreetHalf(q);
                float b1 = (q + 1) * block - StreetHalf(q + 1);
                if (b1 <= b0) continue;
                AddAcross(b0, b1, offset - half, offset + half);
            }
        }

        /* ---- blocks: parks and buildings ---- */
        int citySeed = (int)(unchecked((uint)(int)city.X * 73856093u) ^ unchecked((uint)(int)city.Z * 19349663u));
        for (int m = -lines; m < lines; m++)
        {
            for (int q = -lines; q < lines; q++)
            {
                // The buildable part of the block starts at the kerb of the
                // surrounding streets, so no building overhangs the asphalt.
                float a0 = m * block + StreetHalf(m);
                float a1 = (m + 1) * block - StreetHalf(m + 1);
                float b0 = q * block + StreetHalf(q);
                float b1 = (q + 1) * block - StreetHalf(q + 1);
                if (a1 - a0 < 10 || b1 - b0 < 10) continue;

                float centreA = m * block + block * 0.5f;
                float centreB = q * block + block * 0.5f;
                float centreDistance = Mathf.Sqrt(centreA * centreA + centreB * centreB);
                float edge = QMath.Clamp(centreDistance / extent, 0f, 1f);
                float downtown = city.Metro ? QMath.Clamp(1 - centreDistance / city.Core, 0f, 1f) : 0f;

                double roll = WorldSim.Hash(m, q, citySeed ^ 301);
                double parkChance = city.Metro
                    ? (downtown > 0.05f ? 0.02 : 0.08)
                    : 0.15;
                if (roll < parkChance)
                {
                    float inset = Mathf.Min(a1 - a0, b1 - b0) * 0.08f;
                    AddGround(a0 + inset, a1 - inset, b0 + inset, b1 - inset, Config.CITY_PARK);
                    continue;
                }

                // Downtown is dense; the outskirts thin out into sparse
                // suburbs, and towns have whole blocks that are just fields.
                double densityRoll = WorldSim.Hash(m, q, citySeed ^ 302);
                int count;
                if (city.Metro)
                {
                    if (downtown > 0.35f) count = 4;
                    else if (edge < 0.70f) count = densityRoll < 0.30 ? 2 : densityRoll < 0.85 ? 3 : 4;
                    else count = densityRoll < 0.35 ? 0 : densityRoll < 0.78 ? 1 : 2;
                }
                else
                {
                    count = densityRoll < 0.30 ? 0 : densityRoll < 0.80 ? 1 : 2;
                    if (centreDistance < block * 1.5f) count = Mathf.Max(count, 2);
                }
                if (count == 0) continue;

                int cols = count >= 3 ? 2 : 1;
                int rows = count >= 2 ? 2 : 1;
                float lotWidth = (a1 - a0) / cols;
                float lotDepth = (b1 - b0) / rows;

                for (int row = 0; row < rows; row++)
                {
                    for (int col = 0; col < cols; col++)
                    {
                        if (count == 3 && row == 1 && col == 1) continue;

                        int seed = m * 977 + q * 613 + row * 37 + col * 11;
                        float margin = Mathf.Min(lotWidth, lotDepth) * 0.10f;
                        float maxWidth = lotWidth - 2 * margin;
                        float maxDepth = lotDepth - 2 * margin;
                        if (maxWidth < 5 || maxDepth < 5) continue;

                        float width = maxWidth * (0.72f + 0.24f * (float)WorldSim.Hash(seed, citySeed, 303));
                        float depth = maxDepth * (0.72f + 0.24f * (float)WorldSim.Hash(seed, citySeed, 304));

                        float roll306 = (float)WorldSim.Hash(seed, citySeed, 306);
                        bool tower = false;
                        float height;

                        if (city.Metro && downtown > 0.02f)
                        {
                            // The core is guaranteed a skyline: every central
                            // lot has a strong chance of a tower, and the
                            // chance falls away through the mid-rise ring.
                            double towerRoll = WorldSim.Hash(seed, citySeed, 305);
                            tower = downtown > 0.45f ? towerRoll < 0.62 : towerRoll < 0.10;
                            height = tower
                                ? 80 + roll306 * (85 + 95 * downtown)
                                : 18 + roll306 * (22 + 55 * downtown);
                        }
                        else if (city.Metro)
                        {
                            height = 8 + 14 * roll306 + 20 * (1 - edge) * (1 - edge);
                            tower = WorldSim.Hash(seed, citySeed, 305) < 0.012;
                            if (tower) height = 65 + 45 * roll306;
                        }
                        else
                        {
                            height = 6 + 9 * roll306;
                            if (centreDistance < block * 1.4f) height += 6 + 6 * roll306;
                        }

                        if (tower)
                        {
                            height = Mathf.Min(250, height);
                            width *= 0.66f;
                            depth *= 0.66f;
                        }
                        height = Mathf.Clamp(height, 5, 250);

                        // Centre the building in its lot, with a little jitter.
                        float jitterU = ((float)WorldSim.Hash(seed, 7, 309) - 0.5f) * Mathf.Max(0, lotWidth - width - 2 * margin);
                        float jitterV = ((float)WorldSim.Hash(seed, 9, 310) - 0.5f) * Mathf.Max(0, lotDepth - depth - 2 * margin);
                        Vector2 host = ToWorld(
                            a0 + (col + 0.5f) * lotWidth + jitterU,
                            b0 + (row + 0.5f) * lotDepth + jitterV);

                        int tintIndex = tower
                            ? (WorldSim.Hash(seed, citySeed, 311) < 0.5 ? 3 : 6)
                            : Mathf.FloorToInt((float)WorldSim.Hash(seed, citySeed, 311) * Config.BUILDING_TINTS.Length);
                        Color tint = Config.BUILDING_TINTS[tintIndex];
                        float shade = 0.86f + 0.28f * (float)WorldSim.Hash(seed, citySeed, 312);

                        // Sample the footprint corners; skip anything that dips
                        // into water or clings to a cliff.
                        float halfW = width * 0.5f;
                        float halfD = depth * 0.5f;
                        float high = float.NegativeInfinity, low = float.PositiveInfinity;
                        (float ca, float sa) = (Mathf.Cos(city.Angle), Mathf.Sin(city.Angle));
                        foreach ((int su, int sv) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                        {
                            float px = host.X + (su * halfW) * ca - (sv * halfD) * sa;
                            float pz = host.Y + (su * halfW) * sa + (sv * halfD) * ca;
                            float ground = WorldSim.TerrainHeight(px, pz);
                            high = Mathf.Max(high, ground);
                            low = Mathf.Min(low, ground);
                        }

                        if (low <= Config.SEA_LEVEL + 1 || high - low > 24) continue;

                        geometry.Buildings.Add(new Building
                        {
                            X = host.X, Z = host.Y,
                            Ground = high - 0.4f,
                            Width = width, Depth = depth, Height = height,
                            Angle = city.Angle,
                            Tint = tint,
                            Shade = shade,
                            Foundation = FOUNDATION + (high - low) * 0.5f,
                            Radius = Mathf.Sqrt(halfW * halfW + halfD * halfD),
                        });
                    }
                }
            }
        }

        EnsureSkyline(city, geometry);

        GeometryCache[key] = geometry;
        return geometry;
    }

    /**
     * Every metro gets a skyline and every town a landmark. The per-lot tower
     * rolls alone leave the odd city without one (and a town can grow nothing
     * but bungalows), so this promotes the tallest few lots near the centre
     * until the settlement has the landmark its size calls for.
     */
    private static void EnsureSkyline(City city, Geometry geometry)
    {
        if (geometry.Buildings.Count == 0) return;

        var byCentre = new List<Building>(geometry.Buildings);
        byCentre.Sort((left, right) =>
            CentreDistanceSquared(city, left).CompareTo(CentreDistanceSquared(city, right)));

        if (city.Metro)
        {
            int towers = 0;
            foreach (Building building in geometry.Buildings)
                if (building.Height >= 60f) towers++;

            foreach (Building building in byCentre)
            {
                if (towers >= 3) break;
                if (building.Height >= 60f) continue;
                MakeTower(building, 85 + 65 * (float)WorldSim.Hash((int)building.X, (int)building.Z, 641));
                towers++;
            }
        }
        else
        {
            // One clock tower or water tower above the low roofs.
            Building landmark = byCentre[0];
            if (landmark.Height < 24f)
                MakeTower(landmark, 24 + 14 * (float)WorldSim.Hash((int)landmark.X, (int)landmark.Z, 642));
        }
    }

    private static float CentreDistanceSquared(City city, Building building)
    {
        float dx = building.X - city.X;
        float dz = building.Z - city.Z;
        return dx * dx + dz * dz;
    }

    private static void MakeTower(Building building, float height)
    {
        building.Width = Mathf.Max(9f, building.Width * 0.62f);
        building.Depth = Mathf.Max(9f, building.Depth * 0.62f);
        building.Height = Mathf.Clamp(height, 5f, 250f);
        building.Radius = Mathf.Sqrt(building.Width * building.Width + building.Depth * building.Depth) * 0.5f;
        building.Tint = Config.BUILDING_TINTS[building.Height >= 60f ? 3 : 5];
    }

    // -------------------------------------------------------------- collision

    /** The first building struck by moving from `from` to `to`, or null. */
    public static Building CityStrike(Vector3 from, Vector3 to)
    {
        float dx = to.X - from.X;
        float dz = to.Z - from.Z;
        float travelSq = dx * dx + dz * dz;

        float midX = (from.X + to.X) * 0.5f;
        float midZ = (from.Z + to.Z) * 0.5f;
        float reach = Mathf.Sqrt(travelSq) * 0.5f;

        foreach (City city in CitiesNear(midX, midZ, reach))
        {
            // Cheap reject when the segment misses the city altogether.
            float cityPad = city.Radius * 1.45f + 20;
            if (SegmentCircle(from, to, city.X, city.Z, cityPad) == null) continue;

            foreach (Building building in GetGeometry(city).Buildings)
            {
                float radius = building.Radius + STRIKE_MARGIN;
                float? t = SegmentCircle(from, to, building.X, building.Z, radius);
                if (t == null) continue;

                float y = from.Y + (to.Y - from.Y) * t.Value;
                if (y >= building.Ground && y <= building.Ground + building.Height)
                    return building;
            }
        }

        return null;
    }

    /**
     * Closest approach parameter of a segment to a circle, or null when it
     * misses. Returns the midpoint parameter rather than the entry point;
     * either is inside the building for the height test.
     */
    private static float? SegmentCircle(Vector3 from, Vector3 to, float cx, float cz, float radius)
    {
        float dx = to.X - from.X;
        float dz = to.Z - from.Z;
        float fx = from.X - cx;
        float fz = from.Z - cz;
        float travelSq = dx * dx + dz * dz;

        if (travelSq < 1e-9f)
            return fx * fx + fz * fz <= radius * radius ? 0 : null;

        float t = QMath.Clamp(-(fx * dx + fz * dz) / travelSq, 0f, 1f);
        float px = fx + dx * t;
        float pz = fz + dz * t;
        return px * px + pz * pz <= radius * radius ? t : null;
    }
}
