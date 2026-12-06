using UnityEngine;

namespace ReelEmpire.Game
{
    /// <summary>
    /// The harbour dressed for Christmas (1-26 December, Sim.ChristmasSeason): a tree by the hall with baubles and a star
    /// that light up at night, presents under it, and a string of coloured lights along the quay. The snow itself is the
    /// world shader's (_SnowCover) and the snowy theme (Theme.Christmas); the snowman is the Christmas Catch's decoration.
    /// Lights and baubles are drawn "lit" (MeshBuilder.Lit): dark glass by day, glowing at night.
    /// </summary>
    public static class ChristmasWorld
    {
        public static readonly Vector3 TreeSpot = new Vector3(13.6f, Layout.QuayY, 17.5f);
        static readonly Color[] Bulbs = { Palette.Hex(0xE8413A), Palette.Hex(0xF2C230), Palette.Hex(0x3D8FE0), Palette.Hex(0x4CC46A), Palette.Hex(0xF27FC2) };

        public static void Build(Transform parent)
        {
            Tree(parent, TreeSpot);
            QuayLights(parent);
        }

        static void Tree(Transform parent, Vector3 at)
        {
            var green = Palette.Hex(0x2C7A46); var deep = Palette.Hex(0x1F5E36);
            Models.Built("Christmas tree", parent, mb =>
            {
                mb.Matte();
                mb.Cylinder(at, at + Vector3.up * 1.3f, 0.34f, 8, Palette.Hex(0x6B4A2E));
                mb.Box(at + Vector3.up * 0.3f, new Vector3(1.4f, 0.6f, 1.4f), Palette.Hex(0xB5432E), Palette.Hex(0xC9563F));     // the tub
                float[] y0 = { 1.0f, 2.7f, 4.3f }, y1 = { 3.9f, 5.5f, 7.3f }, r = { 2.7f, 2.1f, 1.45f };
                for (int k = 0; k < 3; k++) mb.Cylinder(at + Vector3.up * y0[k], at + Vector3.up * y1[k], r[k], 0.05f, 12, k % 2 == 0 ? green : deep, true, false);
            });
            // Shiny baubles and the gold star by day; a spiral of little lights (and the star's heart) glowing at night.
            float[] y0 = { 1.0f, 2.7f, 4.3f }, y1 = { 3.9f, 5.5f, 7.3f }, r = { 2.7f, 2.1f, 1.45f };
            System.Func<float, float> radius = y => { float best = 0; for (int k = 0; k < 3; k++) if (y >= y0[k] && y <= y1[k]) best = Mathf.Max(best, Mathf.Lerp(r[k], 0.05f, (y - y0[k]) / (y1[k] - y0[k]))); return best; };
            Models.Built("Baubles", parent, mb =>
            {
                mb.Mat(0.7f);
                var rng = new System.Random(25);
                for (int k = 0; k < 3; k++)
                    for (int i = 0; i < 10 - k * 2; i++)
                    {
                        float t = 0.2f + 0.6f * (float)rng.NextDouble(), a = i * 2.39996f + k;
                        float y = Mathf.Lerp(y0[k], y1[k], t), rr = Mathf.Lerp(r[k], 0.05f, t) + 0.12f;
                        mb.Sphere(at + new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), Vector3.one * 0.22f, 6, Bulbs[(i + k) % Bulbs.Length]);
                    }
            });
            Models.Built("Tree lights", parent, mb =>
            {
                mb.Lit();
                for (int i = 0; i < 46; i++)
                {
                    float y = 1.3f + i * 0.13f, a = i * 0.75f, rr = radius(y) + 0.06f;
                    if (rr < 0.2f) continue;
                    mb.Sphere(at + new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), Vector3.one * 0.07f, 4, Palette.Hex(0xFFE7A0));
                }
                mb.Sphere(at + Vector3.up * 7.75f, Vector3.one * 0.2f, 6, Palette.Hex(0xFFE7A0));
            });
            Models.Built("Star", parent, mb =>
            {
                mb.Mat(0.7f, 0.3f);
                var star = at + Vector3.up * 7.75f; var gold = Palette.Hex(0xFFD34A);
                for (int p = 0; p < 5; p++)
                {
                    float a0 = p * 72 * Mathf.Deg2Rad, a1 = a0 + 36 * Mathf.Deg2Rad, a2 = a0 - 36 * Mathf.Deg2Rad;
                    var tip = star + new Vector3(Mathf.Sin(a0) * 0.75f, Mathf.Cos(a0) * 0.75f, 0);
                    var l = star + new Vector3(Mathf.Sin(a1) * 0.3f, Mathf.Cos(a1) * 0.3f, 0); var rgt = star + new Vector3(Mathf.Sin(a2) * 0.3f, Mathf.Cos(a2) * 0.3f, 0);
                    var front = star + new Vector3(0, 0, -0.14f); var back = star + new Vector3(0, 0, 0.14f);
                    mb.Tri(tip, l, front, gold); mb.Tri(rgt, tip, front, gold); mb.Tri(l, tip, back, gold); mb.Tri(tip, rgt, back, gold);
                }
            });
            // Presents round the tub.
            Models.Built("Presents", parent, mb =>
            {
                mb.Paint();
                Color[] paper = { Palette.Hex(0xD8403A), Palette.Hex(0x2F7FD0), Palette.Hex(0xF2C230), Palette.Hex(0x3FA35A), Palette.Hex(0xF0EEE6) };
                Color[] ribbon = { Palette.Hex(0xF2C230), Palette.Hex(0xF0EEE6), Palette.Hex(0xD8403A), Palette.Hex(0xD8403A), Palette.Hex(0x2F7FD0) };
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 1.3f + 0.4f, d = 3.1f + (i % 2) * 0.45f, s = 0.55f + (i % 3) * 0.18f;
                    var c = at + new Vector3(Mathf.Cos(a) * d, s * 0.5f, Mathf.Sin(a) * d);
                    mb.Box(c, new Vector3(s, s, s), paper[i]);
                    mb.Box(c, new Vector3(s + 0.02f, s + 0.02f, s * 0.2f), ribbon[i]);
                    mb.Box(c, new Vector3(s * 0.2f, s + 0.02f, s + 0.02f), ribbon[i]);
                }
            });
        }

        /// <summary>A string of coloured bulbs along the quay's lamp line, sagging between the posts.</summary>
        static void QuayLights(Transform parent)
        {
            Models.Built("Quay lights", parent, mb =>
            {
                float y = Layout.QuayY + 3.7f, x = 8.9f;
                mb.Matte();
                for (float z0 = -40; z0 < 40; z0 += 16)
                    for (int i = 0; i < 12; i++)
                    {
                        float t0 = i / 12f, t1 = (i + 1) / 12f;
                        mb.Cylinder(new Vector3(x, y - Mathf.Sin(t0 * Mathf.PI) * 0.9f, z0 + 16 * t0), new Vector3(x, y - Mathf.Sin(t1 * Mathf.PI) * 0.9f, z0 + 16 * t1), 0.025f, 4, Palette.Hex(0x22303C), false);
                    }
                mb.Lit();
                int n = 0;
                // Each bulb: its coloured glass (seen by day) with a glowing tip under it (seen at night).
                for (float z0 = -40; z0 < 40; z0 += 16)
                    for (int i = 1; i < 10; i++)
                    {
                        float t = i / 10f, by = y - Mathf.Sin(t * Mathf.PI) * 0.9f - 0.16f; var c = Bulbs[n++ % Bulbs.Length];
                        mb.Sphere(new Vector3(x, by - 0.12f, z0 + 16 * t), new Vector3(0.1f, 0.12f, 0.1f), 5, c);
                        mb.Paint(); mb.Sphere(new Vector3(x, by + 0.02f, z0 + 16 * t), new Vector3(0.15f, 0.17f, 0.15f), 6, c); mb.Lit();
                    }
            });
        }

        /// <summary>The Christmas Catch's snowman on the quay, in a red scarf.</summary>
        public static void Snowman(Transform parent)
        {
            var at = new Vector3(6.3f, Layout.QuayY, -24f);
            Models.Built("Snowman", parent, mb =>
            {
                mb.Matte();
                var snow = Palette.Hex(0xF4F7FB);
                mb.Sphere(at + Vector3.up * 0.85f, Vector3.one * 0.95f, 12, snow);
                mb.Sphere(at + Vector3.up * 2.15f, Vector3.one * 0.68f, 12, snow);
                mb.Sphere(at + Vector3.up * 3.1f, Vector3.one * 0.48f, 12, snow);
                var coal = Palette.Hex(0x22262B);
                mb.Sphere(at + new Vector3(-0.44f, 3.2f, -0.16f), Vector3.one * 0.07f, 6, coal); mb.Sphere(at + new Vector3(-0.44f, 3.2f, 0.16f), Vector3.one * 0.07f, 6, coal);
                for (int i = 0; i < 3; i++) mb.Sphere(at + new Vector3(-0.66f + i * 0.02f, 1.85f + i * 0.3f, 0), Vector3.one * 0.08f, 6, coal);
                mb.Cylinder(at + new Vector3(-0.45f, 3.08f, 0), at + new Vector3(-0.95f, 3.05f, 0), 0.08f, 0.01f, 6, Palette.Hex(0xF08A24));     // the carrot
                mb.Cylinder(at + Vector3.up * 3.45f, at + Vector3.up * 3.52f, 0.62f, 12, coal);                                                   // the hat
                mb.Cylinder(at + Vector3.up * 3.5f, at + Vector3.up * 4.05f, 0.38f, 12, coal);
                mb.Cylinder(at + Vector3.up * 2.62f, at + Vector3.up * 2.82f, 0.56f, 12, Palette.Hex(0xD8403A));                                 // the scarf
                mb.Box(at + new Vector3(-0.3f, 2.4f, 0.32f), new Vector3(0.14f, 0.6f, 0.22f), Palette.Hex(0xD8403A));
                var twig = Palette.Hex(0x5A3E28);
                mb.Cylinder(at + new Vector3(0, 2.25f, 0.6f), at + new Vector3(0, 2.9f, 1.4f), 0.04f, 4, twig);
                mb.Cylinder(at + new Vector3(0, 2.25f, -0.6f), at + new Vector3(0, 2.8f, -1.45f), 0.04f, 4, twig);
            });
        }
    }
}
