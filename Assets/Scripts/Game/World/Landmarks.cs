using System.Collections.Generic;
using ReelEmpire.Core;
using UnityEngine;

namespace ReelEmpire.Game
{
    /// <summary>
    /// The one thing each water has that no other does, so arriving somewhere new looks new: Stillwater's boathouse on
    /// stilts, the Alder's water mill, the whitewashed cottages of Gull Coast, Lantern Reef's stilt huts and lanterns, the
    /// Deep's container crane, and Frostmere's timber church with racks of stockfish.
    /// </summary>
    public static class Landmarks
    {
        public static void Build(Transform parent, string harbour)
        {
            switch (harbour)
            {
                case "lake": Boathouse(parent); break;
                case "river": Mill(parent); break;
                case "coast": Cottages(parent); break;
                case "reef": StiltHuts(parent); AuctionStilts(parent); break;
                case "deep": Gantry(parent); break;
                case "arctic": Church(parent); QuayRacks(parent); break;
            }
        }

        static float Y => Layout.QuayY;

        static void Boathouse(Transform parent)
        {
            var c = Layout.WaterMark;
            Models.Built("Boathouse", parent, mb =>
            {
                Color wall = Palette.Hex(0x7A4A34), roof = Palette.Hex(0x3E4A56), trim = Palette.White;
                // Stilts, a deck and a shed open to the water at its front.
                mb.Surf = SurfaceKind.Bark;
                for (int i = 0; i < 4; i++) for (int k = 0; k < 3; k++) mb.Cylinder(new Vector3(c.x - 4 + i * 2.6f, -2, c.z - 3 + k * 3), new Vector3(c.x - 4 + i * 2.6f, 1.4f, c.z - 3 + k * 3), 0.2f, 6, Palette.Hex(0x6A4A30));
                mb.Surf = SurfaceKind.Planks;
                mb.Box(new Vector3(c.x, 1.45f, c.z), new Vector3(9, 0.2f, 7.4f), Palette.Hex(0xC8925A));
                mb.Box(new Vector3((c.x + 4.5f + 0.5f) / 2, Y - 0.05f, c.z), new Vector3(0.5f - (c.x + 4.5f), 0.2f, 2), Palette.Hex(0xC8925A));   // the walk to the shore
                mb.Surf = SurfaceKind.WoodGrain;
                mb.Box(new Vector3(c.x + 1.5f, 3.4f, c.z - 3.4f), new Vector3(5.5f, 3.8f, 0.2f), wall);
                mb.Box(new Vector3(c.x + 1.5f, 3.4f, c.z + 3.4f), new Vector3(5.5f, 3.8f, 0.2f), wall);
                mb.Box(new Vector3(c.x + 4.2f, 3.4f, c.z), new Vector3(0.2f, 3.8f, 7f), wall);
                mb.Surf = SurfaceKind.Shingles;
                mb.Push().Translate(c.x + 1.5f, 5.3f, c.z).RotateY(90);
                mb.GableRoof(Vector3.zero, new Vector3(7.2f, 2.4f, 5.8f), roof, wall, 0.5f);
                mb.Pop();
                mb.Surf = SurfaceKind.Auto;
                mb.Box(new Vector3(c.x - 1.3f, 4.6f, c.z), new Vector3(0.1f, 0.3f, 7f), trim);
            });
            Models.Kit("canoe", parent, new Vector3(c.x + 0.5f, 0.05f, c.z - 1.2f), 0, 5.2f).AddComponent<Bobber>();
            Models.Kit("canoe", parent, new Vector3(c.x - 6.2f, 0.05f, c.z + 1.8f), 12, 4.8f).AddComponent<Bobber>();
        }

        static void Mill(Transform parent)
        {
            // The mill stands on a stone footing out in the stream, its wheel turning in the current, a plank walk to shore.
            var c = new Vector3(-8, Y, Layout.WaterMark.z);
            Models.Built("Water mill", parent, mb =>
            {
                mb.Surf = SurfaceKind.Stone;
                mb.Box(new Vector3(c.x, (Y - 2) / 2, c.z), new Vector3(8, Y + 2, 9), Palette.Hex(0x9A9488));
                mb.Box(c + new Vector3(0, 3, 0), new Vector3(7, 6, 8), Palette.Hex(0xB8B0A0));
                mb.Surf = SurfaceKind.Shingles;
                mb.Push().Translate(c + new Vector3(0, 6, 0)).RotateY(90);
                mb.GableRoof(Vector3.zero, new Vector3(8, 3.2f, 7), Palette.Hex(0x4A7356), Palette.Hex(0xB8B0A0), 0.5f);
                mb.Pop();
                mb.Surf = SurfaceKind.Auto;
                mb.Box(c + new Vector3(3.55f, 1.4f, 2), new Vector3(0.1f, 2.6f, 1.6f), Palette.Hex(0x4A3424));
                mb.Lit(); mb.Box(c + new Vector3(3.55f, 4.2f, -1.6f), new Vector3(0.1f, 1.1f, 1.2f), new Color(0.75f, 0.86f, 0.92f, 0)); mb.Matte();
                mb.Surf = SurfaceKind.Planks;
                mb.Box(new Vector3((c.x + 4 + 0.5f) / 2, Y - 0.05f, c.z + 2), new Vector3(0.5f - (c.x + 4), 0.2f, 1.8f), Palette.Wood);
                mb.Surf = SurfaceKind.Auto;
            });
            var wheel = Models.Built("Mill wheel", parent, mb =>
            {
                mb.Surf = SurfaceKind.WoodGrain;
                const float R = 3.1f;
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6, b = (i + 1) * Mathf.PI / 6;
                    foreach (float side in new[] { -0.55f, 0.55f })
                        mb.Cylinder(new Vector3(side, Mathf.Cos(a) * R, Mathf.Sin(a) * R), new Vector3(side, Mathf.Cos(b) * R, Mathf.Sin(b) * R), 0.12f, 5, Palette.Hex(0x6A4A30));
                    mb.Box(new Vector3(0, Mathf.Cos(a) * R, Mathf.Sin(a) * R), new Vector3(1.2f, 0.12f + Mathf.Abs(Mathf.Sin(a)) * 0.5f, 0.12f + Mathf.Abs(Mathf.Cos(a)) * 0.5f), Palette.Wood);
                    mb.Cylinder(Vector3.zero, new Vector3(0, Mathf.Cos(a) * R, Mathf.Sin(a) * R), 0.07f, 4, Palette.Hex(0x6A4A30));
                }
                mb.Cylinder(new Vector3(-0.9f, 0, 0), new Vector3(0.9f, 0, 0), 0.3f, 8, Palette.SteelDark);
                mb.Surf = SurfaceKind.Auto;
            });
            wheel.transform.position = new Vector3(c.x - 4.8f, 0.9f, c.z - 1);
            wheel.AddComponent<Spin>().DegreesPerSecond = new Vector3(-28, 0, 0);
            Models.Kit("crate", parent, new Vector3(c.x + 4.6f, Y, c.z + 3.6f), 20, 1.3f);
            Models.Kit("barrel", parent, new Vector3(c.x + 4.4f, Y, c.z - 3.2f), 0, 1.2f);
        }

        static void Cottages(Transform parent)
        {
            var c = Layout.Landmark;
            Color[] doors = { Palette.Hex(0x2F6FA8), Palette.Hex(0x3E8A6A), Palette.Hex(0xD9503E), Palette.Hex(0xE2B13C), Palette.Hex(0x2F6FA8) };
            Models.Built("Cottages", parent, mb =>
            {
                for (int i = 0; i < 5; i++)
                {
                    var p = c + new Vector3(-8 + i * 4.3f, 0, (i % 2) * 2.4f - 1);
                    mb.Surf = SurfaceKind.Brick;
                    mb.Box(p + new Vector3(0, 1.6f, 0), new Vector3(3.8f, 3.2f, 4.6f), Palette.Hex(0xF4F0E6));
                    mb.Surf = SurfaceKind.RoofTiles;
                    mb.GableRoof(p + new Vector3(0, 3.2f, 0), new Vector3(3.8f, 1.8f, 4.6f), Palette.Hex(0xC2643E), Palette.Hex(0xF4F0E6), 0.35f);
                    mb.Surf = SurfaceKind.Auto;
                    mb.Box(p + new Vector3(0.4f, 1, -2.32f), new Vector3(0.9f, 2, 0.08f), doors[i]);
                    mb.Lit(); mb.Box(p + new Vector3(-1f, 2.1f, -2.32f), new Vector3(0.8f, 0.8f, 0.08f), new Color(0.75f, 0.86f, 0.92f, 0)); mb.Matte();
                    mb.Surf = SurfaceKind.Brick; mb.Box(p + new Vector3(1.2f, 4.9f, 1.2f), new Vector3(0.5f, 1.4f, 0.5f), Palette.Hex(0xE8E2D4)); mb.Surf = SurfaceKind.Auto;
                }
            });
            // Crab pots stacked along the quay.
            Models.Built("Crab pots", parent, mb =>
            {
                for (int s = 0; s < 3; s++)
                    for (int l = 0; l < 3; l++)
                        for (int k = 0; k < 3 - l; k++)
                        {
                            var p = new Vector3(7.6f, Y + 0.35f + l * 0.66f, -30 + s * 26 + k * 0.9f + l * 0.45f);
                            mb.Box(p, new Vector3(0.8f, 0.6f, 0.8f), Palette.Hex(0x2B3A4A), Palette.Hex(0x3E8A6A));
                            mb.Box(p + new Vector3(0, 0.32f, 0), new Vector3(0.82f, 0.05f, 0.82f), Palette.Hex(0xD9503E));
                        }
            });
        }

        static void StiltHuts(Transform parent)
        {
            var c = Layout.WaterMark;
            Models.Built("Stilt huts", parent, mb =>
            {
                Vector3[] at = { c + new Vector3(-3, 0, -3), c + new Vector3(3.5f, 0, 3), c + new Vector3(-4, 0, 6.5f) };
                foreach (var p in at)
                {
                    mb.Surf = SurfaceKind.Bark;
                    foreach (float dx in new[] { -1.4f, 1.4f }) foreach (float dz in new[] { -1.4f, 1.4f }) mb.Cylinder(p + new Vector3(dx, -2, dz), p + new Vector3(dx, 1.6f, dz), 0.14f, 6, Palette.Hex(0x8A6A48));
                    mb.Surf = SurfaceKind.Planks; mb.Box(p + new Vector3(0, 1.65f, 0), new Vector3(4, 0.16f, 4), Palette.Hex(0xD6B07A));
                    mb.Surf = SurfaceKind.WoodGrain; mb.Box(p + new Vector3(0, 2.9f, 0), new Vector3(2.8f, 2.4f, 2.8f), Palette.Hex(0xEAD6AE));
                    mb.Surf = SurfaceKind.Shingles; mb.HipRoof(p + new Vector3(0, 4.1f, 0), new Vector3(3.2f, 2.4f, 3.2f), Palette.Hex(0xD6B464), 0.7f, 0.05f);
                    mb.Surf = SurfaceKind.Auto;
                    mb.Box(p + new Vector3(-1.42f, 2.6f, 0), new Vector3(0.06f, 1.8f, 0.9f), Palette.Hex(0x5A3A28));
                    mb.Lit(); mb.Sphere(p + new Vector3(-1.9f, 3.9f, 1.2f), Vector3.one * 0.28f, 8, new Color(1f, 0.6f, 0.25f, 0)); mb.Matte();
                }
                // Boardwalks joining them to each other and the shore.
                mb.Surf = SurfaceKind.Planks;
                mb.Box((at[0] + at[1]) / 2 + Vector3.up * 1.6f, new Vector3(1.2f, 0.12f, (at[1] - at[0]).magnitude), Palette.Hex(0xD6B07A));
                mb.Box((at[0] + at[2]) / 2 + Vector3.up * 1.6f, new Vector3(1.2f, 0.12f, (at[2] - at[0]).magnitude), Palette.Hex(0xD6B07A));
                var shore = new Vector3(2, Y - 0.05f, at[1].z);
                mb.Box((at[1] + shore) / 2 + Vector3.up * 0.8f, new Vector3((shore - at[1]).magnitude, 0.12f, 1.2f), Palette.Hex(0xD6B07A));
                mb.Surf = SurfaceKind.Auto;
            });
            // Lanterns strung along the quay: the reef's name.
            Models.Built("Lantern strings", parent, mb =>
            {
                Color[] glow = { new Color(1f, 0.55f, 0.25f, 0), new Color(1f, 0.85f, 0.35f, 0), new Color(0.95f, 0.35f, 0.4f, 0) };
                Color[] paper = { Palette.Hex(0xE8763A), Palette.Hex(0xF2C443), Palette.Hex(0xD9503E) };
                for (float z0 = -40; z0 < 40; z0 += 16)
                    for (int i = 1; i < 8; i++)
                    {
                        float t = i / 8f, sag = Mathf.Sin(t * Mathf.PI) * 1.2f;
                        var p = new Vector3(8.6f, Y + 3.6f - sag, z0 + t * 16);
                        int k = (i + (int)((z0 + 40) / 16)) % 3;
                        mb.Matte(); mb.Sphere(p, new Vector3(0.26f, 0.34f, 0.26f), 8, paper[k]);            // the paper, by day
                        mb.Lit(); mb.Sphere(p, new Vector3(0.275f, 0.1f, 0.275f), 8, glow[k]); mb.Matte();   // a band that glows at night
                        mb.Box(p + Vector3.up * 0.36f, new Vector3(0.14f, 0.08f, 0.14f), Palette.Hex(0x2B3A4A));
                    }
            });
        }

        /// <summary>The reef's silhouette: two stilt watch-houses rising behind the auction's corners, a rope walk with
        /// lanterns slung between them over its roof, and a thatched gateway on stilts over the front of its floor.</summary>
        static void AuctionStilts(Transform parent)
        {
            Color pole = Palette.Hex(0x8A6A48), deck = Palette.Hex(0xD6B07A), wall = Palette.Hex(0xEAD6AE), thatch = Palette.Hex(0xD6B464), dark = Palette.Hex(0x5A3A28);
            Vector3[] towers = { new Vector3(86.5f, Y, -4.5f), new Vector3(86.5f, Y, 20.5f) };
            const float deckH = 10.5f;
            Models.Built("Auction stilts", parent, mb =>
            {
                foreach (var t in towers)
                {
                    // Four splayed stilts, cross-braced, up to a deck with a hut on it.
                    mb.Surf = SurfaceKind.Bark;
                    foreach (float dx in new[] { -1.7f, 1.7f }) foreach (float dz in new[] { -1.7f, 1.7f })
                        mb.Cylinder(t + new Vector3(dx * 1.35f, 0, dz * 1.35f), t + new Vector3(dx, deckH, dz), 0.2f, 7, pole);
                    for (int lv = 0; lv < 2; lv++)
                    {
                        float a = 1.5f + lv * 4.2f, b = a + 4f; float sa = 1.7f * (1.35f - 0.35f * a / deckH), sb = 1.7f * (1.35f - 0.35f * b / deckH);
                        foreach (float s2 in new[] { -1f, 1f })
                        {
                            mb.Cylinder(t + new Vector3(-sa, a, s2 * sa), t + new Vector3(sb, b, s2 * sb), 0.07f, 5, pole);
                            mb.Cylinder(t + new Vector3(s2 * sa, a, -sa), t + new Vector3(s2 * sb, b, sb), 0.07f, 5, pole);
                        }
                    }
                    mb.Surf = SurfaceKind.Planks; mb.Box(t + new Vector3(0, deckH + 0.1f, 0), new Vector3(5.2f, 0.22f, 5.2f), deck);
                    mb.Surf = SurfaceKind.Bark;
                    foreach (float dx in new[] { -2.5f, 2.5f }) foreach (float dz in new[] { -2.5f, 2.5f }) mb.Cylinder(t + new Vector3(dx, deckH, dz), t + new Vector3(dx, deckH + 1.1f, dz), 0.07f, 5, pole);
                    foreach (float side in new[] { -2.5f, 2.5f }) { mb.Box(t + new Vector3(side, deckH + 1.05f, 0), new Vector3(0.1f, 0.1f, 5f), pole); mb.Box(t + new Vector3(0, deckH + 1.05f, side), new Vector3(5f, 0.1f, 0.1f), pole); }
                    mb.Surf = SurfaceKind.WoodGrain; mb.Box(t + new Vector3(0.6f, deckH + 1.5f, 0), new Vector3(3f, 2.6f, 3f), wall);
                    mb.Surf = SurfaceKind.Shingles; mb.HipRoof(t + new Vector3(0.6f, deckH + 2.8f, 0), new Vector3(4.6f, 3.4f, 4.6f), thatch, 0.8f, 0.05f);
                    mb.Surf = SurfaceKind.Auto;
                    mb.Box(t + new Vector3(-0.92f, deckH + 1.4f, 0), new Vector3(0.06f, 1.9f, 1f), dark);
                    mb.Lit(); mb.Sphere(t + new Vector3(-1.3f, deckH + 2.6f, 1.1f), Vector3.one * 0.3f, 8, new Color(1f, 0.6f, 0.25f, 0)); mb.Matte();
                    // A ladder up the stilt facing the market.
                    var l0 = t + new Vector3(-2.2f, 0, -0.5f);
                    foreach (float dz in new[] { 0f, 0.7f }) mb.Cylinder(l0 + new Vector3(0, 0, dz), l0 + new Vector3(0.5f, deckH, dz), 0.05f, 4, dark);
                    for (float h = 0.6f; h < deckH; h += 0.7f) mb.Box(l0 + new Vector3(0.5f * h / deckH, h, 0.35f), new Vector3(0.06f, 0.06f, 0.7f), dark);
                }
                // The rope walk between them, sagging over the auction's roof.
                for (int i = 0; i < 24; i++)
                {
                    float t0 = i / 24f, t1 = (i + 1) / 24f;
                    System.Func<float, Vector3> At = t => Vector3.Lerp(towers[0], towers[1], t) + new Vector3(-0.6f, deckH + 0.05f - Mathf.Sin(t * Mathf.PI) * 1.6f, 0);
                    mb.Surf = SurfaceKind.Planks; mb.Box((At(t0) + At(t1)) / 2, new Vector3(1.1f, 0.1f, (At(t1) - At(t0)).magnitude * 0.82f), deck);
                    mb.Surf = SurfaceKind.Auto;
                    foreach (float side in new[] { -0.6f, 0.6f }) mb.Cylinder(At(t0) + new Vector3(side, 0.9f, 0), At(t1) + new Vector3(side, 0.9f, 0), 0.04f, 4, dark);
                }
                // The gateway over the front of the floor: two tall stilts and a thatched crossbeam.
                const float gx = 63.8f, gz0 = -1.2f, gz1 = 15.2f, gh = 9f;
                mb.Surf = SurfaceKind.Bark;
                foreach (float z in new[] { gz0, gz1 }) { mb.Cylinder(new Vector3(gx, Y, z), new Vector3(gx, Y + gh + 0.6f, z), 0.26f, 8, pole); mb.Cylinder(new Vector3(gx, Y + gh - 1.4f, z), new Vector3(gx, Y + gh, z + (z < 5 ? 1.6f : -1.6f)), 0.08f, 5, pole); }
                mb.Box(new Vector3(gx, Y + gh, (gz0 + gz1) / 2), new Vector3(0.4f, 0.4f, gz1 - gz0 + 1.6f), pole);
                mb.Surf = SurfaceKind.Shingles;
                mb.Push().Translate(gx, Y + gh + 0.2f, (gz0 + gz1) / 2).RotateY(90);
                mb.GableRoof(Vector3.zero, new Vector3(gz1 - gz0 + 2.4f, 1.1f, 1.3f), thatch, thatch, 0.2f);
                mb.Pop();
                mb.Surf = SurfaceKind.Auto;
            });
            // Lanterns hung under the rope walk and along the gateway: the reef's colours over the market.
            Models.Built("Auction lanterns", parent, mb =>
            {
                Color[] glow = { new Color(1f, 0.55f, 0.25f, 0), new Color(1f, 0.85f, 0.35f, 0), new Color(0.95f, 0.35f, 0.4f, 0) };
                Color[] paper = { Palette.Hex(0xE8763A), Palette.Hex(0xF2C443), Palette.Hex(0xD9503E) };
                var spots = new List<Vector3>();
                for (int i = 2; i < 23; i += 3) { float t = i / 24f; spots.Add(Vector3.Lerp(towers[0], towers[1], t) + new Vector3(-0.6f, deckH - 0.7f - Mathf.Sin(t * Mathf.PI) * 1.6f, 0)); }
                for (int i = 0; i < 6; i++) spots.Add(new Vector3(63.8f, Y + 8.3f, 0.3f + i * 2.75f));
                for (int i = 0; i < spots.Count; i++)
                {
                    var p = spots[i]; int k = i % 3;
                    mb.Matte(); mb.Sphere(p, new Vector3(0.3f, 0.4f, 0.3f), 8, paper[k]);
                    mb.Lit(); mb.Sphere(p, new Vector3(0.315f, 0.12f, 0.315f), 8, glow[k]); mb.Matte();
                    mb.Box(p + Vector3.up * 0.42f, new Vector3(0.16f, 0.08f, 0.16f), Palette.Hex(0x2B3A4A));
                }
            });
        }

        /// <summary>Frostmere's silhouette: tall racks of stockfish drying in the cold air line the back of the quay from
        /// one end to the other (gaps for the hall's belt and road), so the waterfront reads as the drying grounds.</summary>
        static void QuayRacks(Transform parent)
        {
            Color wood = Palette.Hex(0x5A3C26), fish = Palette.Hex(0xA8865A), fishDark = Palette.Hex(0x7E6040), snow = Palette.Hex(0xF2F6FA);
            const float x = 11.6f, h = 4.6f;
            float[][] runs = { new[] { 20.5f, 47f }, new[] { -47f, -14.5f } };
            Models.Built("Quay stockfish racks", parent, mb =>
            {
                foreach (var run in runs)
                {
                    float z0 = run[0], z1 = run[1];
                    mb.Surf = SurfaceKind.Bark;
                    for (float z = z0; z <= z1 + 0.01f; z += 3.35f)
                        foreach (float side in new[] { -1.3f, 1.3f })
                            mb.Cylinder(new Vector3(x + side, Y, z), new Vector3(x, Y + h, z), 0.12f, 5, wood);
                    mb.Cylinder(new Vector3(x, Y + h - 0.05f, z0 - 0.4f), new Vector3(x, Y + h - 0.05f, z1 + 0.4f), 0.1f, 5, wood);
                    foreach (float side in new[] { -0.65f, 0.65f }) mb.Cylinder(new Vector3(x + side, Y + h * 0.5f, z0), new Vector3(x + side, Y + h * 0.5f, z1), 0.07f, 5, wood);
                    mb.Surf = SurfaceKind.None;
                    mb.Box(new Vector3(x, Y + h + 0.08f, (z0 + z1) / 2), new Vector3(0.34f, 0.12f, z1 - z0 + 0.6f), snow);
                    mb.Surf = SurfaceKind.Auto;
                    // Two tiers of fish hung in pairs over the poles.
                    int n = 0;
                    for (float z = z0 + 0.35f; z < z1 - 0.2f; z += 0.42f, n++)
                    {
                        if (Mathf.Repeat(z - z0, 3.35f) < 0.3f) continue;       // keep clear of the frames
                        foreach (float side in new[] { -0.2f, 0.2f })
                        {
                            Color col = (n + (side > 0 ? 1 : 0)) % 3 == 0 ? fishDark : fish;
                            mb.Sphere(new Vector3(x + side, Y + h - 0.75f, z), new Vector3(0.1f, 0.72f, 0.16f), 6, col);
                            if (n % 2 == 0) mb.Sphere(new Vector3(x + side * 3.6f, Y + h * 0.5f - 0.6f, z), new Vector3(0.09f, 0.6f, 0.14f), 6, col);
                        }
                    }
                }
            });
        }

        /// <summary>The deep water's silhouette: a ship-to-shore container crane straddling the north end of the quay,
        /// three times the height of anything else in the harbour, its boom reaching far out over the water and a trolley
        /// running out and back along it with a container on its cables. Red lights on its peak at night.</summary>
        static void Gantry(Transform parent)
        {
            var c = new Vector3(5f, Y, 49);      // its legs on the quay, its boom out over the water
            Color blue = Palette.Hex(0x2F6FA8), stripe = Palette.Hex(0xE8E4D8);
            const float legH = 22, boomY = 25, apex = 37, boomOut = -46, boomBack = 20;
            Models.Built("Container crane", parent, mb =>
            {
                mb.Paint();
                foreach (float x in new[] { -3.5f, 7.5f }) foreach (float z in new[] { -4.5f, 4.5f })
                {
                    mb.Box(c + new Vector3(x, legH / 2 + 0.6f, z), new Vector3(1f, legH, 1f), blue);
                    for (float h = 3; h < legH; h += 6) mb.Box(c + new Vector3(x, h, z), new Vector3(1.04f, 0.5f, 1.04f), stripe);
                }
                foreach (float z in new[] { -4.5f, 4.5f })
                {
                    mb.Box(c + new Vector3(2, legH + 0.6f, z), new Vector3(12, 1.1f, 1.1f), blue);              // the portal beams
                    mb.Box(c + new Vector3(2, 9, z), new Vector3(11, 0.6f, 0.6f), blue);
                    mb.Cylinder(c + new Vector3(-3.5f, 9, z), c + new Vector3(7.5f, legH, z), 0.22f, 6, blue);   // diagonal braces
                }
                foreach (float x in new[] { -3.5f, 7.5f }) mb.Box(c + new Vector3(x, legH + 0.6f, 0), new Vector3(1.1f, 1.1f, 10), blue);
                // The boom: a long box girder far out over the water and back over the quay, with its trusses.
                foreach (float z in new[] { -1.3f, 1.3f })
                {
                    mb.Box(c + new Vector3((boomOut + boomBack) / 2, boomY, z), new Vector3(boomBack - boomOut, 1.3f, 0.5f), blue);
                    for (float x = boomOut + 2; x < boomBack - 1; x += 4) mb.Cylinder(c + new Vector3(x, boomY + 0.6f, z), c + new Vector3(x + 2, boomY - 0.6f, z), 0.1f, 4, blue);
                }
                for (float x = boomOut + 1; x < boomBack; x += 4) mb.Box(c + new Vector3(x, boomY - 0.6f, 0), new Vector3(0.3f, 0.3f, 2.9f), blue);
                // The A-frame over the legs and the stays that hold the boom.
                foreach (float z in new[] { -1.6f, 1.6f })
                {
                    mb.Cylinder(c + new Vector3(-3.5f, legH + 1, z * 2.6f), c + new Vector3(2f, apex, z), 0.5f, 6, blue);
                    mb.Cylinder(c + new Vector3(7.5f, legH + 1, z * 2.6f), c + new Vector3(2f, apex, z), 0.5f, 6, blue);
                    foreach (float x in new[] { boomOut + 1, boomOut * 0.55f, boomBack - 1 }) mb.Cylinder(c + new Vector3(2f, apex, z), c + new Vector3(x, boomY + 0.6f, z * 0.8f), 0.09f, 4, Palette.SteelDark);
                }
                mb.Box(c + new Vector3(2f, apex + 0.3f, 0), new Vector3(1.4f, 1.2f, 4f), blue);
                mb.Box(c + new Vector3(boomBack - 4, boomY + 2.2f, 0), new Vector3(7, 3.4f, 5.5f), Palette.White);    // the machinery house
                mb.Box(c + new Vector3(boomBack - 4, boomY + 4.1f, 0), new Vector3(7.4f, 0.3f, 5.9f), blue);
                mb.Box(c + new Vector3(boomBack + 0.2f, boomY - 1.8f, 0), new Vector3(4, 3, 3.4f), Palette.Hex(0x4A5560)); // counterweight
                mb.Matte();
                foreach (float x in new[] { -3.5f, 7.5f }) foreach (float z in new[] { -4.5f, 4.5f })
                    mb.Box(c + new Vector3(x, 0.4f, z), new Vector3(2f, 0.8f, 2.4f), Palette.SteelDark);       // the wheel bogies
                // Lights on its peak and boom tip, red at night.
                mb.Lit();
                mb.Sphere(c + new Vector3(2f, apex + 1.1f, 0), Vector3.one * 0.45f, 8, new Color(1f, 0.2f, 0.15f, 0));
                mb.Sphere(c + new Vector3(boomOut + 0.4f, boomY + 0.9f, 0), Vector3.one * 0.38f, 8, new Color(1f, 0.2f, 0.15f, 0));
                mb.Matte();
            });
            // The trolley and its container, running out along the boom, down, and back again.
            var trolley = Models.Built("Crane trolley", parent, mb =>
            {
                mb.Paint();
                mb.Box(new Vector3(0, 0, 0), new Vector3(3.2f, 1.6f, 3.6f), Palette.PaintYellow);
                mb.Matte();
                mb.Box(new Vector3(0.9f, -0.6f, 1.4f), new Vector3(1.2f, 1.2f, 1.2f), Palette.Hex(0x3A4652));
            });
            trolley.transform.position = c + new Vector3(0, boomY - 1.6f, 0);
            var box = Models.Kit("container_red", trolley.transform, Vector3.zero, 90, 6f, new Color(1.2f, 1.2f, 1.2f)) ?? Models.Built("Container", trolley.transform, mb => { mb.Paint(); mb.Box(Vector3.zero, new Vector3(2.4f, 2.6f, 6f), Palette.Hex(0xC2452F)); mb.Matte(); });
            var cable = new GameObject("Cables").AddComponent<LineRenderer>(); cable.transform.SetParent(trolley.transform, false);
            cable.useWorldSpace = false; cable.positionCount = 2; cable.widthMultiplier = 0.08f; cable.material = Materials.Kit; cable.startColor = cable.endColor = Palette.Black;
            var sh = trolley.AddComponent<CraneTrolley>(); sh.Box = box.transform; sh.Cable = cable; sh.Origin = trolley.transform.position;
            sh.Out = boomOut + 5; sh.Back = boomBack - 10; sh.Drop = 12;
            // Stacked containers and the fuel tanks on the rise behind the hall.
            var l = Layout.Landmark;
            string[] kinds = { "container_red", "container", "container_red", "container" };
            for (int i = 0; i < 4; i++)
                for (int k = 0; k < 2 + i % 2; k++)
                    Models.Kit(kinds[(i + k) % 4], parent, l + new Vector3(-6 + i * 3.2f, k * 2.6f, -3), 0, 6f, k % 2 == 0 ? new Color(1.2f, 1.2f, 1.2f) : new Color(1.4f, 1.45f, 1.6f));
            Models.Kit("tank", parent, l + new Vector3(6, 0, 4), 0, 7f, new Color(1.6f, 1.6f, 1.6f));
            Models.Kit("tank", parent, l + new Vector3(1, 0, 6), 0, 6f, new Color(1.6f, 1.6f, 1.6f));
        }

        static void Church(Transform parent)
        {
            var c = Layout.Landmark;
            Models.Built("Church", parent, mb =>
            {
                Color wall = Palette.Hex(0x9A3A30), snow = Palette.Hex(0xF2F6FA), trim = Palette.White;
                mb.Surf = SurfaceKind.WoodGrain;
                mb.Box(c + new Vector3(0, 2.5f, 0), new Vector3(6, 5, 10), wall);
                mb.Surf = SurfaceKind.None;
                mb.GableRoof(c + new Vector3(0, 5, 0), new Vector3(6, 3, 10), snow, wall, 0.5f);
                mb.Surf = SurfaceKind.WoodGrain;
                // The tower at the west end with its spire.
                mb.Box(c + new Vector3(0, 5, -6), new Vector3(3, 10, 3), wall);
                mb.Surf = SurfaceKind.None;
                mb.HipRoof(c + new Vector3(0, 10, -6), new Vector3(3, 5.5f, 3), snow, 0.25f, 0.02f);
                mb.Surf = SurfaceKind.Auto;
                mb.Box(c + new Vector3(0, 16.2f, -6), new Vector3(0.12f, 1.4f, 0.12f), Palette.SteelDark);
                mb.Box(c + new Vector3(0, 16.5f, -6), new Vector3(0.12f, 0.12f, 0.7f), Palette.SteelDark);
                mb.Lit();
                for (int i = 0; i < 3; i++) foreach (float side in new[] { -3.04f, 3.04f }) mb.Box(c + new Vector3(side, 2.8f, -2.5f + i * 2.8f), new Vector3(0.08f, 1.6f, 0.8f), new Color(1f, 0.85f, 0.5f, 0));
                mb.Matte();
                for (int i = 0; i < 4; i++) foreach (float x in new[] { -3.1f, 3.1f }) mb.Box(c + new Vector3(x, 2.5f, -4.9f + i * 3.3f), new Vector3(0.15f, 5, 0.15f), trim);
            });
        }
    }

    /// <summary>The container crane's trolley: out along the boom over a ship, the box lowered and raised, back over the
    /// quay, lowered and raised again; the cables follow the box.</summary>
    public sealed class CraneTrolley : MonoBehaviour
    {
        public Transform Box; public LineRenderer Cable; public Vector3 Origin; public float Out, Back, Drop;
        const float Cycle = 26f;
        void Update()
        {
            float t = Mathf.Repeat(Time.time / Cycle, 1f), x, d;
            // 0-.3 run out, .3-.45 lower and raise, .45-.75 run back, .75-.9 lower and raise, .9-1 rest.
            if (t < 0.3f) { x = Mathf.Lerp(Back, Out, S(t / 0.3f)); d = 0; }
            else if (t < 0.45f) { x = Out; d = Mathf.Sin((t - 0.3f) / 0.15f * Mathf.PI) * Drop; }
            else if (t < 0.75f) { x = Mathf.Lerp(Out, Back, S((t - 0.45f) / 0.3f)); d = 0; }
            else if (t < 0.9f) { x = Back; d = Mathf.Sin((t - 0.75f) / 0.15f * Mathf.PI) * Drop * 0.85f; }
            else { x = Back; d = 0; }
            transform.position = Origin + new Vector3(x, 0, 0);
            if (Box != null) Box.localPosition = new Vector3(0, -2.6f - d, 0);
            if (Cable != null) { Cable.SetPosition(0, new Vector3(0, -0.6f, 0)); Cable.SetPosition(1, new Vector3(0, -1.4f - d, 0)); }
        }
        static float S(float t) { return t * t * (3 - 2 * t); }
    }

    /// <summary>Turns steadily (a mill wheel).</summary>
    public sealed class Spin : MonoBehaviour
    {
        public Vector3 DegreesPerSecond;
        void Update() { transform.Rotate(DegreesPerSecond * Time.deltaTime, Space.Self); }
    }
}
