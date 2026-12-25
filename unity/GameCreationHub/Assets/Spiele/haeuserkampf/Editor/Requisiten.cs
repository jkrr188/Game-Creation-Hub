using System;
using UnityEngine;

/// Selbst gebaute Requisiten: Sandsäcke, Schutthaufen, Trümmer, Barrikade, Absperrgitter, Mannschaftswagen, Rauch und Feuer
public static class Requisiten
{
    static void Sack(Netz N, Vector3 p, float yaw, Zufall z)
    {
        const int a = 12, b = 7; var g = new Vector3(.27f + z.Z(-.02f, .02f), .085f, .155f); N.Push(Matrix4x4.TRS(p, Quaternion.Euler(z.Z(-4, 4), yaw, z.Z(-4, 4)), Vector3.one)); N.versatz = new(z.Z(0, 5), z.Z(0, 5)); var ix = new int[a + 1, b + 1]; float s = z.Z(0, 50);
        static float P(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);
        for (int i = 0; i <= a; i++) for (int j = 0; j <= b; j++)
        {
            float u = i * Mathf.PI * 2 / a, w = (j / (float)b - .5f) * Mathf.PI; var q = new Vector3(P(Mathf.Cos(w), .45f) * P(Mathf.Cos(u), .55f), P(Mathf.Sin(w), .7f), P(Mathf.Cos(w), .45f) * P(Mathf.Sin(u), .55f)); float d = 1 + (Mathf.PerlinNoise(s + q.x * 2, s + q.z * 2 + q.y) - .5f) * .22f;
            var nn = new Vector3(q.x / g.x, q.y / g.y, q.z / g.z).normalized; ix[i, j] = N.Ecke(Vector3.Scale(q, g) * d, nn, new Vector2(u * .16f, w * .1f) + N.versatz);
        }
        for (int i = 0; i < a; i++) for (int j = 0; j < b; j++) { N.Dreieck("sandsack", ix[i, j], ix[i, j + 1], ix[i + 1, j]); N.Dreieck("sandsack", ix[i + 1, j], ix[i, j + 1], ix[i + 1, j + 1]); }
        N.Pop();
    }
    /// Mauer der Breite w (X) und Höhe h, Tiefe ein halber Meter
    public static Netz Sandsaecke(float w, float h, int saat)
    {
        var N = new Netz(); var z = new Zufall(saat); int r = Mathf.RoundToInt(h / .148f); for (int j = 0; j < r; j++) for (int t = 0; t < 2; t++) { float o = j % 2 * .25f; int n = Mathf.RoundToInt(w / .5f); for (int i = 0; i < n; i++) { float x = -w / 2 + .25f + i * .5f + o * (j % 2 == 0 ? 0 : 1) - (j % 2) * .125f; if (j == r - 1 && z.Ja(.35f)) continue; Sack(N, new(x + z.Z(-.03f, .03f), .08f + j * .148f, (t - .5f) * .27f + z.Z(-.02f, .02f)), z.Z(-7, 7) + (j % 3 == 2 && t == 0 ? 6 : 0), z); } }
        for (int i = 0; i < 3; i++) Sack(N, new(z.Z(-w / 2, w / 2), .08f, .45f + z.Z(0, .3f)), z.Z(0, 180), z); return N;
    }
    static void ZiegelStein(Netz N, Vector3 p, Zufall z) { N.Push(Matrix4x4.TRS(p, Quaternion.Euler(z.Z(-30, 30), z.Z(0, 360), z.Z(-30, 30)), Vector3.one)); N.versatz = new(z.Z(0, 9), z.Z(0, 9)); N.Kasten("ziegel", Vector3.zero, new(z.Ja(.4f) ? .12f : .24f, .07f, .115f), .006f); N.Pop(); }
    static float Hoch(float x, float y, float s) => Mathf.PerlinNoise(x + s, y + s) - .5f;
    /// Schutthaufen: Halbachsen rx, rz, Höhe h
    public static Netz Haufen(float rx, float rz, float h, int saat, int brocken = 120)
    {
        var N = new Netz(); var z = new Zufall(saat); const int n = 22; float s = z.Z(0, 90); float Y(float u, float v) { float d = Mathf.Sqrt(u * u + v * v); return Mathf.Max(-.04f, h * Mathf.Pow(Mathf.Clamp01(1 - d), .8f) * (1 + Hoch(u * 2.2f, v * 2.2f, s) * .9f) + Hoch(u * 7, v * 7, s) * .10f * Mathf.Clamp01(1.2f - d) - .02f); }
        var ix = new int[n + 1, n + 1]; for (int i = 0; i <= n; i++) for (int j = 0; j <= n; j++) { float u = i / (float)n * 2.3f - 1.15f, v = j / (float)n * 2.3f - 1.15f, e = .03f; var nn = new Vector3(-(Y(u + e, v) - Y(u - e, v)) / (2 * e * rx), 1, -(Y(u, v + e) - Y(u, v - e)) / (2 * e * rz)).normalized; ix[i, j] = N.Ecke(new(u * rx, Y(u, v), v * rz), nn, new(u * rx, v * rz)); }
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) { N.Dreieck("schutt", ix[i, j], ix[i, j + 1], ix[i + 1, j]); N.Dreieck("schutt", ix[i + 1, j], ix[i, j + 1], ix[i + 1, j + 1]); }
        for (int i = 0; i < brocken; i++) { float w = z.Z(0, 6.28f), d = Mathf.Sqrt(z.Z()) * 1.25f, u = Mathf.Cos(w) * d, v = Mathf.Sin(w) * d; var p = new Vector3(u * rx, Mathf.Max(.02f, Y(u, v) + .03f), v * rz); if (z.Ja(.45f)) ZiegelStein(N, p, z); else { N.versatz = new(z.Z(0, 9), z.Z(0, 9)); N.Brocken(z.Aus("bruch", "bruch", "bruch_putz", "ziegel"), p, new Vector3(z.Z(.6f, 1.4f), z.Z(.4f, .9f), z.Z(.6f, 1.3f)) * (z.Ja(.12f) ? z.Z(.3f, .55f) : z.Z(.06f, .26f)), z.r); } }
        for (int i = 0; i < 6; i++) { float u = z.Z(-.6f, .6f), v = z.Z(-.6f, .6f); var p = new Vector3(u * rx, Y(u, v) + .1f, v * rz); var d = Quaternion.Euler(z.Z(-40, 10), z.Z(0, 360), 0) * Vector3.forward * z.Z(.5f, 1.1f); N.Rohr(i % 2 == 0 ? "bretter" : "rost", p - d, p + d, i % 2 == 0 ? .05f : .009f, -1, i % 2 == 0 ? 4 : 5, true); }
        return N;
    }
    /// Flache Trümmerstreu, Radius r
    public static Netz Streu(float r, int n, int saat)
    {
        var N = new Netz(); var z = new Zufall(saat); for (int i = 0; i < n; i++)
        {
            float w = z.Z(0, 6.28f), d = r * Mathf.Pow(z.Z(), .8f); var p = new Vector3(Mathf.Cos(w) * d, .02f, Mathf.Sin(w) * d); float q = z.Z(); N.versatz = new(z.Z(0, 9), z.Z(0, 9));
            if (q < .09f) ZiegelStein(N, p + Vector3.up * .02f, z); else if (q < .95f) N.Brocken(z.Aus("bruch", "bruch_putz", "schutt", "bruch", "ziegel"), p, new Vector3(1, .6f, 1) * (z.Ja(.8f) ? z.Z(.012f, .05f) : z.Z(.05f, .15f)), z.r);
            else { float b = z.Z(.05f, .10f); N.Push(Matrix4x4.TRS(p, Quaternion.Euler(z.Z(-6, 6), z.Z(0, 360), z.Z(-6, 6)), Vector3.one)); N.Flaeche("papier", new(-b, 0, -b * 1.4f), new(-b, .02f, b * 1.4f), new(b, 0, b * 1.4f), new(b, .015f, -b * 1.4f), Vector3.up); N.Pop(); }
        }
        return N;
    }
    static void Palette(Netz N, Zufall z) { for (int i = 0; i < 7; i++) { N.versatz = new(z.Z(0, 9), z.Z(0, 9)); N.Kasten("bretter", new(-.54f + i * .18f, .13f, 0), new(.1f, .022f, .8f), .003f); } for (int i = -1; i <= 1; i++) { N.Kasten("bretter", new(0, .06f, i * .35f), new(1.2f, .09f, .09f), .004f); N.Kasten("bretter", new(0, .01f, i * .35f), new(1.2f, .02f, .1f), .002f); } }
    /// Altes Türblatt, liegt in der XZ-Ebene: Füllungen mit Leisten, Klinke
    static void Tuerblatt(Netz N, string mat)
    {
        N.Kasten(mat, Vector3.zero, new(.85f, .035f, 2), .005f);
        foreach (var s in new[] { -1, 1 }) { foreach (var (z, l) in new[] { (-.5f, .72f), (.45f, .82f) }) { foreach (var a in new[] { -1, 1 }) { N.Kasten(mat, new(a * .28f, s * .021f, z), new(.035f, .014f, l), .004f); N.Kasten(mat, new(0, s * .021f, z + a * l / 2), new(.6f, .014f, .035f), .004f); } } N.Kasten("eisen", new(.36f, s * .05f, 0), new(.12f, .02f, .025f), .006f); }
    }
    /// Kommode mit Schubladen vorn (+Y) und Sockel
    static void Kommode(Netz N, string mat)
    {
        N.Kasten(mat, Vector3.zero, new(.88f, .43f, 1.46f), .008f); N.Kasten(mat, new(0, .01f, .74f), new(.94f, .48f, .04f), .008f);
        for (int i = 0; i < 4; i++) { float z = -.52f + i * .345f; if (i == 2) { N.Kasten("dunkel", new(0, .212f, z), new(.78f, .012f, .3f)); continue; } N.Kasten(mat, new(0, .222f, z), new(.78f, .022f, .31f), .006f); foreach (var a in new[] { -1, 1 }) N.Kasten("eisen", new(a * .2f, .245f, z), new(.1f, .022f, .018f), .005f); }
    }
    /// Barrikade aus Paletten, Türen, Möbeln; Breite w, Höhe h
    public static Netz Barrikade(float w, float h, int saat)
    {
        var N = new Netz(); var z = new Zufall(saat); int n = Mathf.RoundToInt(w * 2.6f);
        for (int i = 0; i < n; i++)
        {
            float x = -w / 2 + w * (i + .5f) / n, lauf = z.Z(); var q = Quaternion.Euler(z.Z(55, 100), z.Z(-35, 35), z.Z(-28, 28)); float y = z.Z(.35f, h * .62f);
            N.Push(Matrix4x4.TRS(new(x, y, z.Z(-.35f, .35f)), q, Vector3.one)); if (lauf < .45f) Palette(N, z); else if (lauf < .65f) Tuerblatt(N, z.Aus("moebel_alt", "tuer_gruen", "moebel_weiss")); else if (lauf < .8f) { N.Kasten("bretter", Vector3.zero, new(1.4f, .04f, .7f), .006f); foreach (var a in new[] { -1, 1 }) foreach (var b in new[] { -1, 1 }) N.Kasten("bretter", new(a * .62f, -.35f, b * .28f), new(.06f, .7f, .06f), .006f); } else Kommode(N, z.Aus("moebel_alt", "holz", "moebel_weiss")); N.Pop();
        }
        for (int i = 0; i < w * 4; i++) { var p = new Vector3(z.Z(-w / 2, w / 2), z.Z(.1f, h * .8f), z.Z(-.5f, .5f)); var d = Quaternion.Euler(z.Z(-70, 70), z.Z(0, 360), 0) * Vector3.forward * z.Z(.5f, 1.2f); N.versatz = new(z.Z(0, 9), z.Z(0, 9)); N.Push(Matrix4x4.TRS(p, Quaternion.LookRotation(d), Vector3.one)); N.Kasten("bretter", Vector3.zero, new(.13f, .03f, d.magnitude * 2), .004f); N.Pop(); }
        return N;
    }
    public static Netz Gitter()
    {
        var N = new Netz(); const float w = 2.3f, h = 1.1f; void R(Vector3 a, Vector3 b, float r) => N.Rohr("blech", a, b, r, -1, 8);
        foreach (var s in new[] { -1, 1 }) { R(new(s * w / 2, .12f, 0), new(s * w / 2, h, 0), .02f); R(new(s * (w / 2 - .3f), .02f, -.32f), new(s * (w / 2 - .3f), .02f, .32f), .018f); R(new(s * (w / 2 - .3f), .02f, 0), new(s * (w / 2 - .3f), .16f, 0), .018f); } R(new(-w / 2, h, 0), new(w / 2, h, 0), .02f); R(new(-w / 2, .16f, 0), new(w / 2, .16f, 0), .02f); for (int i = 1; i < 18; i++) R(new(-w / 2 + w * i / 18, .16f, 0), new(-w / 2 + w * i / 18, h, 0), .007f); return N;
    }
    /// Mannschaftswagen (Kastenwagen), ausgebrannt. Länge 5,4, Breite 2,05, Höhe 2,5
    public static Netz Wagen(int saat)
    {
        var N = new Netz(); var z = new Zufall(saat); // Schnitte: z, halbe Breite unten, halbe Breite oben, Unterkante, Oberkante
        var S = new (float z, float b, float o, float u, float h)[] { (2.68f, .84f, .74f, .55f, .92f), (2.62f, .95f, .84f, .42f, 1.10f), (2.3f, 1.0f, .90f, .38f, 1.25f), (1.95f, 1.01f, .90f, .38f, 1.36f), (1.25f, 1.02f, .84f, .38f, 2.28f), (1.0f, 1.02f, .85f, .38f, 2.44f), (0, 1.02f, .86f, .38f, 2.5f), (-1.4f, 1.02f, .86f, .38f, 2.5f), (-2.55f, 1.02f, .86f, .38f, 2.47f), (-2.7f, .97f, .80f, .45f, 2.36f) }; const int K = 24; float sa = z.Z(0, 50);
        Vector3 P(int i, int k) { var q = S[i]; float w = k / (float)K * Mathf.PI * 2, c = Mathf.Cos(w), s = Mathf.Sin(w); float px = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), .28f), py = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), .28f), t = (py + 1) / 2; var p = new Vector3(px * Mathf.Lerp(q.b, q.o, Mathf.Clamp01((t - .45f) / .55f)), Mathf.Lerp(q.u, q.h, t), q.z); return p + new Vector3(Hoch(p.z * 1.3f, p.y * 1.7f, sa) * .10f, Hoch(p.x * 1.4f, p.z * 1.1f, sa) * .16f * t, 0); }
        var ix = new int[S.Length, K + 1]; for (int i = 0; i < S.Length; i++) for (int k = 0; k <= K; k++) { var p = P(i, k % K); var tz = P(Mathf.Min(i + 1, S.Length - 1), k % K) - P(Mathf.Max(i - 1, 0), k % K); var tk = P(i, (k + 1) % K) - P(i, (k + K - 1) % K); var nn = Vector3.Cross(tz, tk).normalized; if (Vector3.Dot(nn, new Vector3(p.x, p.y - 1.4f, 0)) < 0) nn = -nn; ix[i, k] = N.Ecke(p, nn, new(k * .3f, p.z)); }
        for (int i = 0; i < S.Length - 1; i++) for (int k = 0; k < K; k++) { N.Dreieck("verkohlt", ix[i, k], ix[i, k + 1], ix[i + 1, k]); N.Dreieck("verkohlt", ix[i + 1, k], ix[i, k + 1], ix[i + 1, k + 1]); N.Dreieck("brandblech", ix[i, k], ix[i + 1, k], ix[i, k + 1]); N.Dreieck("brandblech", ix[i + 1, k], ix[i + 1, k + 1], ix[i, k + 1]); }
        foreach (var (i, nn) in new[] { (0, Vector3.forward), (S.Length - 1, Vector3.back) }) { var m = new Vector3(0, (S[i].u + S[i].h) / 2, S[i].z); int c = N.Ecke(m, nn); for (int k = 0; k < K; k++) { int a = N.Ecke(P(i, k), nn), b = N.Ecke(P(i, (k + 1) % K), nn); if (nn.z < 0) N.Dreieck("brandblech", c, a, b); else N.Dreieck("brandblech", c, b, a); } }
        // Fensterlöcher und Türfugen als dunkle, leicht aufgesetzte Flächen mit Rahmen
        void F(float z0, float z1, float y0, float y1, int s) { float X(float y) => s * (Mathf.Lerp(1.02f, .86f, Mathf.Clamp01(((y - .38f) / 2.1f - .45f) / .55f)) + .012f); N.Flaeche("verkohlt", new(X(y0), y0, z0), new(X(y1), y1, z0), new(X(y1), y1, z1), new(X(y0), y0, z1), Vector3.right * s); foreach (var y in new[] { y0, y1 }) N.Rohr("brandblech", new(X(y), y, z0), new(X(y), y, z1), .022f, -1, 6); foreach (var q in new[] { z0, z1 }) N.Rohr("brandblech", new(X(y0), y0, q), new(X(y1), y1, q), .022f, -1, 6); }
        foreach (var s in new[] { -1, 1 }) { F(.45f, 1.25f, 1.45f, 2.12f, s); F(-.75f, .25f, 1.45f, 2.12f, s); F(-1.95f, -.95f, 1.45f, 2.12f, s); foreach (var q in new[] { 1.38f, .35f, -.85f }) N.Rohr("verkohlt", new(s * 1.035f, .5f, q), new(s * 1.03f, 1.42f, q), .008f, -1, 4); }
        N.Flaeche("verkohlt", new(-.78f, 1.47f, 1.90f), new(-.72f, 2.16f, 1.38f), new(.72f, 2.16f, 1.38f), new(.78f, 1.47f, 1.90f), new Vector3(0, .6f, .8f)); foreach (var q in new[] { -1, 1 }) N.Flaeche("verkohlt", new(q * .62f - .16f, .72f, 2.70f), new(q * .62f - .16f, .9f, 2.69f), new(q * .62f + .16f, .9f, 2.69f), new(q * .62f + .16f, .72f, 2.70f), Vector3.forward);
        N.Kasten("brandblech", new(0, .5f, 2.68f), new(1.9f, .2f, .16f), .04f); N.Kasten("verkohlt", new(0, .4f, 0), new(1.7f, .16f, 5), .02f); N.Kasten("eisen", new(0, 2.56f, .8f), new(1.3f, .12f, .3f), .03f);
        foreach (var s in new[] { -1, 1 })
        {
            foreach (var q in new[] { 1.72f, -1.62f })
            {   // Radkasten als dunkler Bogen mit Kante, darin das volle Rad: Reifenrest, Felge, Nabe, Radmuttern
                const int R = 18; float x = s * 1.034f; const float r = .46f, y0 = .40f; int m = N.Ecke(new(x, y0, q), Vector3.right * s); Vector3 B(int i, float rr, float xx) { float w = Mathf.PI * i / R; return new(xx, y0 + Mathf.Sin(w) * rr, q + Mathf.Cos(w) * rr); }
                for (int i = 0; i < R; i++) { int a = N.Ecke(B(i, r, x), Vector3.right * s), b = N.Ecke(B(i + 1, r, x), Vector3.right * s); if (s > 0) N.Dreieck("verkohlt", m, b, a); else N.Dreieck("verkohlt", m, a, b); N.Rohr("brandblech", B(i, r, s * 1.04f), B(i + 1, r, s * 1.04f), .024f, -1, 6); }
                N.Rohr("verkohlt", new(s * .82f, .36f, q), new(s * 1.05f, .36f, q), .35f, -1, 24, true); N.Rohr("rost", new(s * .9f, .36f, q), new(s * 1.062f, .36f, q), .235f, -1, 20, true); N.Rohr("verkohlt", new(s * 1.0f, .36f, q), new(s * 1.066f, .36f, q), .17f, -1, 20, true); N.Rohr("rost", new(s * 1.0f, .36f, q), new(s * 1.085f, .36f, q), .075f, -1, 12, true);
                for (int i = 0; i < 5; i++) { float w = i * Mathf.PI * .4f; var p = new Vector3(0, .36f + Mathf.Sin(w) * .12f, q + Mathf.Cos(w) * .12f); N.Rohr("eisen", p + Vector3.right * s * 1.05f, p + Vector3.right * s * 1.08f, .016f, -1, 6, true); }
            }
            N.Kasten("verkohlt", new(s * 1.03f, .62f, .05f), new(.03f, .07f, 2.2f), .01f); N.Kasten("eisen", new(s * 1.045f, 1.2f, 1.18f), new(.03f, .04f, .16f), .01f); N.Kasten("eisen", new(s * 1.045f, 1.2f, -.68f), new(.03f, .04f, .16f), .01f); N.Rohr("eisen", new(s * 1.035f, 1.36f, .2f), new(s * 1.035f, 1.36f, -2.3f), .014f, -1, 5);
            N.Kasten("verkohlt", new(s * 1.1f, 1.62f, 1.62f), new(.16f, .3f, .1f), .03f); foreach (var q in new[] { .4f, -.6f, -1.6f, -2.4f }) N.Rohr("eisen", new(s * .72f, 2.42f, q), new(s * .72f, 2.62f, q), .018f, -1, 6); N.Rohr("eisen", new(s * .72f, 2.62f, .4f), new(s * .72f, 2.62f, -2.4f), .02f, -1, 6);
        }
        foreach (var q in new[] { .4f, -.6f, -1.6f, -2.4f }) N.Rohr("eisen", new(-.72f, 2.62f, q), new(.72f, 2.62f, q), .018f, -1, 6);
        for (int i = 0; i < 5; i++) N.Kasten("eisen", new(0, .66f + i * .045f, 2.69f), new(.8f, .015f, .03f)); return N;
    }
    public static Netz Absperrung() => Gitter();

    /// Rauchsäule: n Vierecke, die der Shader steigen lässt
    public static Mesh Rauch(string name, int n, float g0, float g1, float hoch, float drift, float dauer, float dichte, int saat, float streu = .3f)
    {
        var z = new Zufall(saat); var v = new Vector3[n * 4]; var u = new Vector2[n * 4]; var a = new Vector4[n * 4]; var b = new Vector4[n * 4]; var t = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            var p = new Vector3(z.Z(-streu, streu), 0, z.Z(-streu, streu)); var A = new Vector4((i + z.Z(0, .6f)) / n, dauer * z.Z(.92f, 1.08f), g0 * z.Z(.8f, 1.2f), g1 * z.Z(.75f, 1.25f)); var B = new Vector4(hoch * z.Z(.85f, 1.15f), drift * z.Z(.7f, 1.3f), drift * z.Z(-.3f, .3f), dichte);
            for (int k = 0; k < 4; k++) { v[i * 4 + k] = p; u[i * 4 + k] = new(k is 2 or 3 ? 1 : 0, k is 1 or 2 ? 1 : 0); a[i * 4 + k] = A; b[i * 4 + k] = B; } int o = i * 4, q = i * 6; t[q] = o; t[q + 1] = o + 1; t[q + 2] = o + 2; t[q + 3] = o; t[q + 4] = o + 2; t[q + 5] = o + 3;
        }
        var m = new Mesh { name = name, vertices = v, uv = u }; m.SetUVs(1, a); m.SetUVs(2, b); m.triangles = t; m.bounds = new Bounds(new(drift / 2, hoch / 2, 0), new(Mathf.Abs(drift) + g1 * 2 + 2, hoch + g1 * 2, Mathf.Abs(drift) + g1 * 2 + 2)); return m;
    }
    public static Mesh Feuer(string name, int n, float w, float h, float streu, int saat)
    {
        var z = new Zufall(saat); var v = new Vector3[n * 4]; var u = new Vector2[n * 4]; var a = new Vector4[n * 4]; var t = new int[n * 6]; for (int i = 0; i < n; i++) { var p = new Vector3(z.Z(-streu, streu), z.Z(-.05f, .05f), z.Z(-streu, streu) * .7f); var A = new Vector4(z.Z(), w * z.Z(.7f, 1.2f), h * z.Z(.6f, 1.15f), z.Z(.7f, 1.1f)); for (int k = 0; k < 4; k++) { v[i * 4 + k] = p; u[i * 4 + k] = new(k is 2 or 3 ? 1 : 0, k is 1 or 2 ? 1 : 0); a[i * 4 + k] = A; } int o = i * 4, q = i * 6; t[q] = o; t[q + 1] = o + 1; t[q + 2] = o + 2; t[q + 3] = o; t[q + 4] = o + 2; t[q + 5] = o + 3; }
        var m = new Mesh { name = name, vertices = v, uv = u }; m.SetUVs(1, a); m.triangles = t; m.bounds = new Bounds(new(0, h / 2, 0), new(streu * 2 + w * 2, h * 1.5f, streu * 2 + w * 2)); return m;
    }
}
