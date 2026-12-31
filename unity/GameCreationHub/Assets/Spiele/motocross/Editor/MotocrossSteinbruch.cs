using System;
using System.Collections.Generic;
using System.Linq;
using Basis.Hub.Editor;
using UnityEngine;
using Ding = Kulissenplan.Ding;

/// Netze für das Gerät der Roten Grube: Brecheranlage mit Förderbändern, Bagger, Radlader, Muldenkipper, Container, Teamtransporter,
/// Werbewände und Halden. Reiner Netzbau; wo es steht, sagt Laufzeit/Kulissenplan.cs, aufgestellt wird es in MotocrossOrt.Bauen.
/// Eigenes Maß jedes Stücks: x quer, y hoch, z nach vorn, Boden bei y = 0.
public static class MotocrossSteinbruch
{
    const string LACK = "maschinenlack", DUNKEL = "maschinendunkel", GLAS = "fensterglas", GUMMI = "gummi", STAHL = "traverse", ERDE = "halde";

    /// tief = so weit müssen Stützen und Sockel unter den Boden reichen, damit am Hang nichts schwebt
    public static void Baue(Netz N, Ding was, int nr, float tief)
    {
        switch (was)
        {
            case Ding.Brecher: Brecher(N, tief); break;
            case Ding.Bagger: Bagger(N, nr); break;
            case Ding.Radlader: Radlader(N); break;
            case Ding.Kipper: Kipper(N, nr); break;
            case Ding.Traktor: Traktor(N, nr); break;
            case Ding.Container: Container(N, CONTAINER[nr % CONTAINER.Length], tief); break;
            case Ding.Buero: Buero(N, tief); break;
            case Ding.Transporter: Transporter(N, nr); break;
            case Ding.Bannerwand: Bannerwand(N, nr, tief); break;
            case Ding.Rohrstapel: Rohrstapel(N, nr); break;
            case Ding.Altreifen: Muldenreifen(N, nr); break;
            case Ding.Schachtringe: Schachtringe(N, nr); break;
            case Ding.Kabeltrommel: Kabeltrommeln(N, nr); break;
            case Ding.Paletten: Paletten(N, nr); break;
            case Ding.Schranke: Schranken(N, nr); break;
            case Ding.Felsgruppe: Felsgruppe(N, nr); break;
        }
    }
    static readonly string[] CONTAINER = { "container_blau", "container_rot", "container_grau" };

    // ---------- Bausteine ----------
    /// Gewölbter Körper aus einem Umriss in der Seitenansicht (z, y), quer von x0 bis x1. Die Reihenfolge der Punkte ist egal, solange sie herumläuft
    public static void Koerper(Netz N, string stoff, float x0, float x1, params Vector2[] p)
    {
        float mz = 0, my = 0;
        foreach (var q in p) { mz += q.x / p.Length; my += q.y / p.Length; }
        for (int i = 0; i < p.Length; i++)
        {
            Vector2 a = p[i], b = p[(i + 1) % p.Length];
            var nn = new Vector3(0, b.x - a.x, a.y - b.y).normalized;
            if (nn.z * ((a.x + b.x) / 2 - mz) + nn.y * ((a.y + b.y) / 2 - my) < 0) nn = nn * -1;
            N.Flaeche(stoff, new(x0, a.y, a.x), new(x0, b.y, b.x), new(x1, b.y, b.x), new(x1, a.y, a.x), nn);
            foreach (int s in new[] { -1, 1 })
            {
                float x = s < 0 ? x0 : x1;
                Vector3 A = new(x, a.y, a.x), B = new(x, b.y, b.x), M = new(x, my, mz), n = new(s, 0, 0);
                int k = N.Ecke(M, n), l = N.Ecke(A, n), m = N.Ecke(B, n);
                if (Vector3.Dot(Vector3.Cross(A - M, B - M), n) >= 0) N.Dreieck(stoff, k, l, m); else N.Dreieck(stoff, k, m, l);
            }
        }
    }
    /// Kastenträger zwischen zwei Punkten der Seitenansicht (z, y), h0 und h1 = Bauhöhe an den Enden
    static void Traeger(Netz N, string stoff, float x, float breit, Vector2 a, Vector2 b, float h0, float h1)
    {
        var d = (b - a).normalized;
        Vector2 q = new(-d.y, d.x);
        Koerper(N, stoff, x - breit / 2, x + breit / 2, a + q * (h0 / 2), b + q * (h1 / 2), b - q * (h1 / 2), a - q * (h0 / 2));
    }
    /// Hydraulikzylinder: dickes dunkles Rohr, blanke Stange
    static void Zylinder(Netz N, float x, Vector2 a, Vector2 b, float r = .075f)
    {
        var m = a + (b - a) * .58f;
        N.Rohr(DUNKEL, new(x, a.y, a.x), new(x, m.y, m.x), r, -1, 10, true);
        N.Rohr("chrom", new(x, m.y, m.x), new(x, b.y, b.x), r * .55f, -1, 8);
    }
    static void Rad(Netz N, float x, float y, float z, float r, float breit)
    {
        float s = Mathf.Sign(x), innen = x - s * breit;
        N.Rohr(GUMMI, new(innen, y, z), new(x, y, z), r, -1, 20, true);
        N.Rohr(LACK, new(x, y, z), new(x + s * .03f, y, z), r * .52f, -1, 14, true);
        for (int i = 0; i < 20; i++) // Stollen
        {
            float w = i * Mathf.PI / 10;
            N.Push(Matrix4x4.TRS(new(x - s * breit * (i % 2 == 0 ? .3f : .7f), y + Mathf.Cos(w) * r, z + Mathf.Sin(w) * r), Quaternion.Euler(w * Mathf.Rad2Deg, 0, 0), Vector3.one));
            N.Kasten(GUMMI, Vector3.zero, new(breit * .52f, .07f, r * .16f));
            N.Pop();
        }
    }
    static void Kette(Netz N, float x, float lang, float hoch, float breit)
    {
        float h = lang / 2, r = hoch / 2;
        var p = new List<Vector2>();
        for (int i = 0; i <= 6; i++) { float w = -Mathf.PI / 2 + i * Mathf.PI / 6; p.Add(new(h - r + Mathf.Cos(w) * r, r + Mathf.Sin(w) * r)); }
        for (int i = 0; i <= 6; i++) { float w = Mathf.PI / 2 + i * Mathf.PI / 6; p.Add(new(-h + r + Mathf.Cos(w) * r, r + Mathf.Sin(w) * r)); }
        Koerper(N, DUNKEL, x - breit / 2, x + breit / 2, p.ToArray());
        Koerper(N, LACK, x - breit * .52f, x + breit * .52f, new(-h + r, hoch * .30f), new(-h + r * 1.2f, hoch * .70f), new(h - r * 1.2f, hoch * .70f), new(h - r, hoch * .30f));
        int n = Mathf.RoundToInt(lang / .20f); // Kettenglieder oben und unten
        for (int i = 0; i < n; i++) foreach (float y in new[] { .0f, hoch }) N.Kasten(DUNKEL, new(x, y, -h + r + (lang - 2 * r) * i / (n - 1)), new(breit * 1.04f, .06f, .11f));
        for (int i = 0; i < 6; i++) N.Rohr(STAHL, new(x - breit * .55f, r * .75f, -h + r + (lang - 2 * r) * i / 5), new(x + breit * .55f, r * .75f, -h + r + (lang - 2 * r) * i / 5), r * .42f, -1, 10, true);
    }
    /// Geländer entlang einer Linie
    static void Gelaender(Netz N, Vector3 a, Vector3 b)
    {
        float l = Vector3.Distance(a, b);
        int n = Mathf.Max(1, Mathf.RoundToInt(l / 1.5f));
        var o = Vector3.up;
        for (int i = 0; i <= n; i++) { var p = a + (b - a) * (i / (float)n); N.Rohr("ocker", p, p + o * 1.05f, .022f, -1, 6); }
        foreach (float h in new[] { .55f, 1.05f }) N.Rohr("ocker", a + o * h, b + o * h, .02f, -1, 6);
    }

    // ---------- Bagger, Lader, Kipper ----------
    static void Bagger(Netz N, int nr)
    {
        foreach (int s in new[] { -1, 1 }) Kette(N, s * 1.25f, 4.6f, .95f, .62f);
        N.Kasten(DUNKEL, new(0, .78f, 0), new(1.9f, .5f, 2.4f), .06f);
        N.Rohr(DUNKEL, new(0, .9f, 0), new(0, 1.22f, 0), .85f, -1, 20, true);
        N.Push(new Vector3(0, 0, 0), nr % 2 == 0 ? 28 : -35); // Oberwagen gedreht: so liest man ihn von überall
        Koerper(N, LACK, -1.35f, 1.35f, new(-2.75f, 1.35f), new(-2.9f, 1.75f), new(-2.8f, 2.45f), new(-1.1f, 2.55f), new(-.2f, 2.2f), new(1.35f, 2.05f), new(1.35f, 1.22f));
        N.Kasten(DUNKEL, new(1.365f, 1.95f, -1.8f), new(.03f, .7f, 1.1f));
        for (int i = 0; i < 6; i++) N.Kasten(STAHL, new(1.385f, 1.68f + i * .11f, -1.8f), new(.02f, .03f, 1.0f));
        N.Rohr(DUNKEL, new(.7f, 2.4f, -2.1f), new(.7f, 3.0f, -2.1f), .07f, -1, 10, true);
        // Kabine links vorn, rundum Glas
        Koerper(N, GLAS, -1.32f, -.32f, new(-.25f, 1.45f), new(-.25f, 2.95f), new(1.0f, 2.95f), new(1.5f, 2.1f), new(1.42f, 1.45f));
        Koerper(N, LACK, -1.36f, -.28f, new(-.35f, 2.93f), new(-.35f, 3.06f), new(1.08f, 3.06f), new(1.12f, 2.93f));
        foreach (float x in new[] { -1.33f, -.31f }) foreach (var (a, b) in new[] { (new Vector2(-.27f, 1.4f), new Vector2(-.27f, 2.95f)), (new(.45f, 1.4f), new(.45f, 2.95f)), (new(1.45f, 2.1f), new(1.02f, 2.95f)), (new(1.44f, 1.4f), new(1.5f, 2.1f)) }) Traeger(N, DUNKEL, x, .06f, a, b, .08f, .08f);
        // Ausleger, Stiel, Löffel
        Vector2 fuss = new(.7f, 1.7f), knick = new(2.9f, 4.55f), kopf = new(5.4f, 4.75f), ende = new(6.35f, 1.85f);
        Traeger(N, LACK, .22f, .46f, fuss, knick, .55f, .78f);
        Traeger(N, LACK, .22f, .46f, knick, kopf, .78f, .42f);
        Traeger(N, LACK, .22f, .34f, kopf + new Vector2(-.42f, .95f), kopf, .30f, .62f);
        Traeger(N, LACK, .22f, .34f, kopf, ende, .62f, .32f);
        Zylinder(N, -.06f, new(1.3f, 1.55f), new(2.75f, 3.9f)); Zylinder(N, .50f, new(1.3f, 1.55f), new(2.75f, 3.9f));
        Zylinder(N, .22f, new(3.1f, 5.1f), kopf + new Vector2(-.40f, .95f)); Zylinder(N, .22f, new(5.75f, 4.75f), new(6.55f, 2.35f), .06f);
        Loeffel(N, ende);
        N.Pop();
    }
    static void Loeffel(Netz N, Vector2 e)
    {
        var p = new[] { e + new Vector2(.15f, .10f), e + new Vector2(.42f, -.35f), e + new Vector2(.30f, -.95f), e + new Vector2(-.25f, -1.20f), e + new Vector2(-.85f, -1.02f), e + new Vector2(-.30f, -.25f) };
        Koerper(N, DUNKEL, -.42f, .86f, p);
        for (int i = 0; i < 5; i++) Traeger(N, STAHL, -.34f + i * .28f, .09f, e + new Vector2(-.80f, -1.0f), e + new Vector2(-1.08f, -.92f), .10f, .03f);
    }
    static void Radlader(Netz N)
    {
        foreach (float z in new[] { -2.0f, 1.35f }) foreach (int s in new[] { -1, 1 }) Rad(N, s * 1.42f, .84f, z, .84f, .62f);
        Koerper(N, LACK, -.95f, .95f, new(-3.7f, 1.05f), new(-3.75f, 1.9f), new(-3.4f, 2.25f), new(-.9f, 2.45f), new(-.9f, .8f), new(-2.9f, .7f));
        Koerper(N, LACK, -.62f, .62f, new(-.9f, .75f), new(-.9f, 1.7f), new(.3f, 2.1f), new(2.0f, 1.55f), new(2.1f, .7f));
        foreach (float z in new[] { -2.0f, 1.35f }) foreach (int s in new[] { -1, 1 }) Koerper(N, LACK, s * 1.12f - .32f, s * 1.12f + .32f, new(z - .95f, 1.62f), new(z - .75f, 1.84f), new(z + .75f, 1.84f), new(z + .95f, 1.62f));
        Koerper(N, GLAS, -.78f, .78f, new(-.95f, 2.4f), new(-.85f, 3.22f), new(.45f, 3.22f), new(.75f, 2.0f), new(-.1f, 1.95f));
        Koerper(N, LACK, -.86f, .86f, new(-1.0f, 3.2f), new(-1.0f, 3.36f), new(.6f, 3.36f), new(.62f, 3.2f));
        foreach (float x in new[] { -.79f, .79f }) foreach (var (a, b) in new[] { (new Vector2(-.95f, 2.3f), new Vector2(-.85f, 3.25f)), (new(-.05f, 1.95f), new(-.05f, 3.25f)), (new(.76f, 1.95f), new(.46f, 3.25f)) }) Traeger(N, DUNKEL, x, .06f, a, b, .08f, .08f);
        N.Rohr(DUNKEL, new(.5f, 2.3f, -2.6f), new(.5f, 3.1f, -2.6f), .06f, -1, 10, true);
        foreach (int s in new[] { -1, 1 }) { Traeger(N, LACK, s * .55f, .16f, new(.7f, 1.95f), new(2.4f, 1.55f), .30f, .42f); Traeger(N, LACK, s * .55f, .16f, new(2.4f, 1.55f), new(3.15f, .62f), .42f, .26f); Zylinder(N, s * .55f, new(.9f, 1.0f), new(2.2f, 1.45f), .06f); }
        // Schaufel, angehoben und voll
        Koerper(N, DUNKEL, -1.45f, 1.45f, new(3.05f, .25f), new(3.0f, .95f), new(3.25f, 1.45f), new(3.75f, 1.05f), new(4.25f, .38f), new(4.2f, .25f));
        Koerper(N, ERDE, -1.36f, 1.36f, new(3.12f, 1.1f), new(3.35f, 1.62f), new(3.75f, 1.45f), new(4.15f, .55f), new(3.6f, .5f));
    }
    /// Älterer Schlepper mit Kabine. Nr. 0 trägt hinten eine Egge zum Auflockern der Bahn, die anderen eine Transportkiste
    static void Traktor(Netz N, int nr)
    {
        const string HAUT = "traktorlack";
        foreach (int s in new[] { -1, 1 })
        {
            Rad(N, s * 1.12f, .80f, -1.05f, .80f, .46f);
            Rad(N, s * .98f, .50f, 1.30f, .50f, .30f);
            // Kotflügel über dem Hinterrad, darunter die Achse
            Koerper(N, HAUT, s * .90f - .25f, s * .90f + .25f, new(-1.95f, 1.30f), new(-1.65f, 1.70f), new(-1.0f, 1.82f), new(-.35f, 1.62f), new(-.42f, 1.54f), new(-1.0f, 1.72f), new(-1.6f, 1.60f), new(-1.88f, 1.26f));
            N.Rohr(DUNKEL, new(0, .80f, -1.05f), new(s * .72f, .80f, -1.05f), .13f, -1, 10);
            N.Rohr(DUNKEL, new(0, .50f, 1.30f), new(s * .72f, .50f, 1.30f), .07f, -1, 8);
            N.Kasten(DUNKEL, new(s * .62f, .72f, -.15f), new(.34f, .04f, .40f)); // Trittstufe
            N.Rohr("pfosten", new(s * .22f, 1.12f, 2.02f), new(s * .22f, 1.12f, 2.05f), .075f, -1, 12, true);
        }
        Koerper(N, DUNKEL, -.30f, .30f, new(-1.5f, .55f), new(-1.5f, 1.10f), new(1.75f, .95f), new(1.75f, .50f));
        Koerper(N, HAUT, -.36f, .36f, new(-.05f, .92f), new(-.05f, 1.52f), new(.6f, 1.50f), new(1.75f, 1.36f), new(2.0f, 1.20f), new(2.0f, .80f), new(1.6f, .74f));
        for (int i = 0; i < 6; i++) N.Kasten(DUNKEL, new(0, .84f + i * .06f, 2.005f), new(.34f, .03f, .02f)); // Kühlergrill
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 5; i++) N.Kasten(DUNKEL, new(s * .365f, 1.02f + i * .06f, 1.1f), new(.012f, .03f, .62f));
        N.Rohr(DUNKEL, new(.26f, 1.4f, .75f), new(.26f, 2.25f, .75f), .035f, -1, 10, true);
        // Kabine: Glas mit Pfosten und Dach
        Koerper(N, GLAS, -.66f, .66f, new(-1.45f, 1.55f), new(-1.40f, 2.52f), new(-.10f, 2.52f), new(.08f, 1.50f), new(-.10f, .95f), new(-.55f, .95f), new(-.75f, 1.55f));
        Koerper(N, HAUT, -.76f, .76f, new(-1.58f, 2.50f), new(-1.52f, 2.64f), new(-.05f, 2.66f), new(.08f, 2.50f));
        foreach (float x in new[] { -.67f, .67f }) foreach (var (a, b) in new[] { (new Vector2(-1.46f, 1.5f), new Vector2(-1.41f, 2.52f)), (new(-.72f, 1.55f), new(-.72f, 2.52f)), (new(.09f, 1.45f), new(-.09f, 2.52f)) }) Traeger(N, DUNKEL, x, .05f, a, b, .06f, .06f);
        // Dreipunkt hinten
        foreach (float x in new[] { -.36f, .36f }) Traeger(N, DUNKEL, x, .06f, new(-1.3f, .62f), new(-2.25f, .58f), .09f, .07f);
        if (nr == 0)
        {
            for (int k = 0; k < 2; k++)
            {
                N.Kasten(STAHL, new(0, .55f, -2.25f - k * .42f), new(2.3f, .08f, .08f));
                for (int i = 0; i < 9; i++) Traeger(N, DUNKEL, -1.05f + i * .262f + k * .06f, .035f, new(-2.25f - k * .42f, .55f), new(-2.38f - k * .42f, .06f), .05f, .025f);
            }
            foreach (float x in new[] { -.8f, 0, .8f }) N.Kasten(STAHL, new(x, .60f, -2.46f), new(.06f, .06f, .46f));
            return;
        }
        N.Kasten("holzbank", new(0, .60f, -2.55f), new(1.5f, .05f, .70f));
        foreach (float v in new[] { -2.22f, -2.90f }) N.Kasten("holzbank", new(0, .80f, v), new(1.5f, .38f, .04f));
        foreach (float x in new[] { -.74f, .74f }) N.Kasten("holzbank", new(x, .80f, -2.56f), new(.04f, .38f, .66f));
    }
    static void Kipper(Netz N, int nr)
    {
        foreach (float z in new[] { 2.7f, -1.3f, -2.95f }) foreach (int s in new[] { -1, 1 }) Rad(N, s * 1.45f, .80f, z, .80f, .58f);
        N.Kasten(DUNKEL, new(0, 1.0f, -.4f), new(.9f, .42f, 7.4f), .05f);
        Koerper(N, LACK, -1.15f, 1.15f, new(1.9f, 1.2f), new(1.9f, 1.95f), new(3.3f, 2.0f), new(4.45f, 1.75f), new(4.55f, 1.0f), new(3.7f, .9f));
        N.Kasten(DUNKEL, new(0, 1.42f, 4.53f), new(1.5f, .5f, .06f));
        Koerper(N, GLAS, -.95f, .75f, new(1.75f, 1.95f), new(1.8f, 2.98f), new(3.05f, 2.98f), new(3.4f, 1.98f));
        Koerper(N, LACK, -1.02f, .82f, new(1.65f, 2.96f), new(1.65f, 3.12f), new(3.18f, 3.12f), new(3.2f, 2.96f));
        // Mulde: außen Lack mit Rippen, innen dunkel, oben Ladung
        Vector2[] m = { new(1.55f, 1.55f), new(1.75f, 3.05f), new(-3.3f, 2.95f), new(-4.3f, 2.55f), new(-3.4f, 1.35f), new(-.6f, 1.25f) };
        Koerper(N, LACK, -1.5f, 1.5f, m);
        for (int i = 0; i < 6; i++) foreach (int s in new[] { -1, 1 }) N.Kasten(LACK, new(s * 1.53f, 2.15f, 1.2f - i * .88f), new(.09f, 1.45f, .14f));
        foreach (int s in new[] { -1, 1 }) N.Kasten(LACK, new(s * 1.52f, 3.0f, -.8f), new(.16f, .14f, 5.0f), .03f);
        if (nr % 2 == 0) Koerper(N, ERDE, -1.38f, 1.38f, new(1.55f, 2.95f), new(.7f, 3.45f), new(-1.0f, 3.7f), new(-2.6f, 3.3f), new(-3.5f, 2.8f));
        else Koerper(N, DUNKEL, -1.36f, 1.36f, new(1.6f, 3.04f), new(1.6f, 3.07f), new(-3.2f, 2.98f), new(-3.2f, 2.94f));
    }

    // ---------- Brecheranlage ----------
    static void Brecher(Netz N, float tief)
    {
        foreach (int s in new[] { -1, 1 }) Kette(N, s * 1.5f, 6.5f, 1.05f, .6f);
        foreach (int s in new[] { -1, 1 }) { N.Kasten(LACK, new(s * .95f, 1.45f, .5f), new(.35f, .55f, 15.5f), .04f); }
        for (int i = 0; i < 7; i++) N.Kasten(LACK, new(0, 1.45f, -6.5f + i * 2.3f), new(1.7f, .3f, .22f));
        // Aufgabetrichter hinten: umgedrehte Pyramide auf vier Stützen, randvoll
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 u0 = new(s * .75f, 2.6f, -7.6f), u1 = new(s * .75f, 2.6f, -3.6f), o0 = new(s * 2.35f, 4.9f, -8.9f), o1 = new(s * 2.35f, 4.9f, -2.9f);
            var nn = Vector3.Cross(u1 - u0, o0 - u0).normalized; if (nn.x * s < 0) nn = nn * -1;
            N.Flaeche(LACK, u0, o0, o1, u1, nn); N.Flaeche(DUNKEL, u0 - nn * .06f, o0 - nn * .06f, o1 - nn * .06f, u1 - nn * .06f, nn * -1);
            for (int i = 0; i < 5; i++) { float t = i / 4f; var a = u0 + (u1 - u0) * t; var b = o0 + (o1 - o0) * t; N.Rohr(LACK, a + nn * .05f, b + nn * .05f, .07f, -1, 6); }
            foreach (float z in new[] { -8.3f, -3.4f }) N.Rohr(LACK, new(s * 2.0f, -tief - .4f, z), new(s * 1.9f, 4.3f, z), .12f, -1, 10);
        }
        foreach (var (z0, z1, s) in new[] { (-7.6f, -8.9f, -1), (-3.6f, -2.9f, 1) })
        {
            var nn = new Vector3(0, -.45f, s).normalized;
            N.Flaeche(LACK, new(-.75f, 2.6f, z0), new(-2.35f, 4.9f, z1), new(2.35f, 4.9f, z1), new(.75f, 2.6f, z0), nn);
            N.Flaeche(DUNKEL, new Vector3(-.75f, 2.6f, z0) - nn * .06f, new Vector3(-2.35f, 4.9f, z1) - nn * .06f, new Vector3(2.35f, 4.9f, z1) - nn * .06f, new Vector3(.75f, 2.6f, z0) - nn * .06f, nn * -1);
        }
        Koerper(N, ERDE, -2.0f, 2.0f, new(-8.5f, 4.55f), new(-7.2f, 5.3f), new(-5.4f, 5.6f), new(-3.4f, 4.6f));
        N.Kasten(LACK, new(0, 2.35f, -5.6f), new(1.6f, .6f, 5), .05f);
        // Brechergehäuse mit Schwungrädern
        Koerper(N, LACK, -1.35f, 1.35f, new(-2.9f, 1.8f), new(-2.7f, 4.7f), new(-1.2f, 5.1f), new(.4f, 4.4f), new(.7f, 1.8f));
        foreach (int s in new[] { -1, 1 }) { N.Rohr(DUNKEL, new(s * 1.37f, 3.6f, -1.1f), new(s * 1.72f, 3.6f, -1.1f), .95f, -1, 24, true); N.Rohr(LACK, new(s * 1.72f, 3.6f, -1.1f), new(s * 1.80f, 3.6f, -1.1f), .30f, -1, 14, true); }
        // Motorhaus und Sieb
        N.Kasten(LACK, new(0, 3.0f, 2.9f), new(2.7f, 2.3f, 3.6f), .06f);
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 9; i++) N.Kasten(DUNKEL, new(s * 1.36f, 2.35f + i * .16f, 2.7f), new(.03f, .08f, 2.4f));
        N.Rohr(DUNKEL, new(.8f, 4.1f, 3.6f), new(.8f, 5.3f, 3.6f), .11f, -1, 12, true);
        Koerper(N, LACK, -1.2f, 1.2f, new(5.1f, 1.9f), new(4.9f, 3.3f), new(8.2f, 4.0f), new(8.4f, 2.6f));
        // Laufsteg mit Geländer rechts, Leiter
        N.Kasten(STAHL, new(2.05f, 2.3f, 1.0f), new(1.0f, .06f, 8.4f));
        Gelaender(N, new(2.5f, 2.33f, -3.1f), new(2.5f, 2.33f, 5.1f));
        foreach (float z in new[] { -2.6f, .8f, 4.4f }) N.Rohr(LACK, new(1.1f, 1.5f, z), new(2.5f, 2.27f, z), .05f, -1, 6);
        foreach (float z in new[] { 5.2f, 5.65f }) N.Rohr("ocker", new(2.35f, -tief - .2f, z), new(2.35f, 3.2f, z), .03f, -1, 6);
        for (float y = .2f; y < 2.3f; y += .3f) N.Rohr("ocker", new(2.35f, y, 5.2f), new(2.35f, y, 5.65f), .018f, -1, 6);
        foreach (var (ab, richtung, lang, hoch) in Kulissenplan.BAENDER) { N.Push(ab, richtung); Band(N, lang, hoch - ab.y, ab.y + tief); N.Pop(); }
    }
    /// Förderband: Gitterträger, Gurt mit Schüttgut, Stützen. Beginnt im Ursprung und steigt nach vorn auf hoch
    static void Band(Netz N, float lang, float hoch, float boden)
    {
        Vector3 P(float t, float x, float y) => new(x, hoch * t + y, lang * t);
        int n = Mathf.RoundToInt(lang / 1.1f);
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * .62f;
            N.Rohr(LACK, P(0, x, 0), P(1, x, 0), .055f, -1, 6); N.Rohr(LACK, P(0, x, -.62f), P(1, x, -.62f), .055f, -1, 6);
            for (int i = 0; i < n; i++) { N.Rohr(LACK, P(i / (float)n, x, i % 2 == 0 ? 0 : -.62f), P((i + 1f) / n, x, i % 2 == 0 ? -.62f : 0), .03f, -1, 5); N.Rohr(LACK, P(i / (float)n, x, 0), P(i / (float)n, x, -.62f), .03f, -1, 5); }
        }
        for (int i = 0; i <= n; i++) { N.Rohr(STAHL, P(i / (float)n, -.6f, .02f), P(i / (float)n, .6f, .02f), .05f, -1, 8); N.Rohr(LACK, P(i / (float)n, -.62f, -.62f), P(i / (float)n, .62f, -.62f), .03f, -1, 5); }
        float g = Mathf.Sqrt(lang * lang + hoch * hoch), w = Mathf.Atan2(hoch, lang) * Mathf.Rad2Deg;
        N.Push(Matrix4x4.TRS(P(.5f, 0, .10f), Quaternion.Euler(-w, 0, 0), Vector3.one));
        N.Kasten(GUMMI, Vector3.zero, new(1.02f, .04f, g + .4f));
        Koerper(N, ERDE, -.34f, .34f, new(-g / 2, .02f), new(-g / 2 + .3f, .17f), new(g / 2 - .2f, .15f), new(g / 2, .02f));
        N.Kasten(GUMMI, new(0, -.5f, 0), new(1.02f, .04f, g));
        N.Pop();
        N.Rohr(DUNKEL, P(1, -.72f, -.12f), P(1, .72f, -.12f), .28f, -1, 16, true); N.Rohr(DUNKEL, P(0, -.72f, -.12f), P(0, .72f, -.12f), .28f, -1, 16, true);
        foreach (float t in new[] { .48f, .84f }) foreach (int s in new[] { -1, 1 })
        {
            var o = P(t, s * .62f, -.62f);
            N.Rohr(LACK, o, new(s * (1.1f + .10f * o.y), -boden - .4f, o.z), .075f, -1, 8);
            N.Rohr(LACK, new(o.x, o.y * .45f - boden * .5f, o.z), new(-o.x, o.y * .45f - boden * .5f, o.z), .04f, -1, 6);
        }
        // Wartungssteg an der linken Seite
        N.Flaeche(STAHL, P(.05f, -.7f, -.55f), P(1, -.7f, -.55f), P(1, -1.3f, -.55f), P(.05f, -1.3f, -.55f), Vector3.up);
        N.Flaeche(STAHL, P(.05f, -.7f, -.58f), P(1, -.7f, -.58f), P(1, -1.3f, -.58f), P(.05f, -1.3f, -.58f), Vector3.down);
        Gelaender(N, P(.05f, -1.3f, -.55f), P(1, -1.3f, -.55f));
    }

    // ---------- Container, Transporter, Werbung ----------
    static void Container(Netz N, string stoff, float tief)
    {
        const float L = 3.03f, B = 1.22f, H = 2.59f;
        foreach (int s in new[] { -1, 1 })
        {
            // Wellblech der langen Seiten: echte Sicken, weil man an Containern vorbeifährt
            const int n = 22;
            for (int i = 0; i < n; i++)
            {
                float x0 = -L + .12f + (2 * L - .24f) * i / n, d = (2 * L - .24f) / n, t0 = B - .05f, t1 = B - .012f;
                foreach (var (a, b, ta, tb) in new[] { (0f, .32f, t0, t0), (.32f, .5f, t0, t1), (.5f, .82f, t1, t1), (.82f, 1f, t1, t0) })
                {
                    var nn = new Vector3(-(tb - ta), 0, (b - a) * d).normalized; nn.z *= s;
                    N.Flaeche(stoff, new(x0 + a * d, .15f, s * ta), new(x0 + a * d, H - .12f, s * ta), new(x0 + b * d, H - .12f, s * tb), new(x0 + b * d, .15f, s * tb), nn);
                }
            }
            foreach (float y in new[] { .08f, H - .06f }) N.Kasten(stoff, new(0, y, s * (B - .06f)), new(2 * L, y < 1 ? .16f : .12f, .12f));
            foreach (int q in new[] { -1, 1 }) N.Kasten(stoff, new(q * (L - .07f), H / 2, s * (B - .07f)), new(.15f, H, .15f), .01f);
        }
        N.Kasten(stoff, new(0, H - .03f, 0), new(2 * L - .02f, .04f, 2 * B - .05f)); N.Kasten(stoff, new(-L + .05f, H / 2, 0), new(.05f, H - .1f, 2 * B - .1f));
        foreach (int s in new[] { -1, 1 }) { N.Kasten(stoff, new(L - .05f, H / 2, s * B / 2), new(.05f, H - .2f, B - .12f), .01f); foreach (float z in new[] { .28f, .82f }) N.Rohr(STAHL, new(L, .15f, s * z), new(L, H - .15f, s * z), .018f, -1, 6); }
        foreach (int s in new[] { -1, 1 }) foreach (int q in new[] { -1, 1 }) N.Kasten(DUNKEL, new(s * (L - .3f), -tief / 2 - .1f, q * (B - .2f)), new(.4f, tief + .2f, .3f)); // Unterlegklötze
    }
    static void Buero(Netz N, float tief)
    {
        Container(N, "container_grau", tief);
        foreach (float x in new[] { -1.7f, 1.6f }) { N.Kasten(DUNKEL, new(x, 1.55f, 1.23f), new(1.3f, 1.0f, .05f)); N.Kasten(GLAS, new(x, 1.55f, 1.25f), new(1.18f, .88f, .05f)); }
        N.Kasten("zelt_blau", new(0, 1.12f, 1.24f), new(.92f, 2.0f, .06f), .01f); N.Rohr(STAHL, new(.36f, 1.0f, 1.3f), new(.36f, 1.2f, 1.3f), .02f, -1, 6);
        for (int i = 0; i < 2; i++) N.Kasten(STAHL, new(0, .10f - i * .22f, 1.5f + i * .28f), new(1.1f, .05f, .30f));
        foreach (int s in new[] { -1, 1 }) N.Kasten(STAHL, new(s * .5f, -tief / 2 - .05f, 1.62f), new(.06f, tief + .4f, .5f));
        N.Kasten("zelt_weiss", new(2.2f, 2.85f, 0), new(.9f, .5f, .7f), .03f);
        N.Flaeche("banden", new(1.3f, 2.62f, 1.18f), new(1.3f, 3.32f, 1.18f), new(-1.3f, 3.32f, 1.18f), new(-1.3f, 2.62f, 1.18f), Vector3.forward, new Rect(0, .5f, 1, .25f));
        N.Kasten(DUNKEL, new(0, 2.97f, 1.14f), new(2.64f, .74f, .04f));
    }
    static readonly string[] TEAM = { "zelt_blau", "zelt_rot", "zelt_ocker", "zelt_schwarz" };
    /// Koffer-Lkw eines Teams mit ausgefahrener Markise zur rechten Seite
    static void Transporter(Netz N, int nr)
    {
        string f = TEAM[nr % 4];
        N.Push(new Vector3(-1.1f, 0, 0));
        foreach (float z in new[] { 2.9f, -1.9f }) foreach (int s in new[] { -1, 1 }) Rad(N, s * 1.12f, .48f, z, .48f, .30f);
        N.Kasten(DUNKEL, new(0, .72f, -.6f), new(1.0f, .25f, 7.2f), .03f);
        N.Kasten("zelt_weiss", new(0, 2.15f, -1.25f), new(2.46f, 2.45f, 5.9f), .05f);
        foreach (int s in new[] { -1, 1 })
        {
            N.Kasten(f, new(s * 1.235f, 1.35f, -1.25f), new(.02f, .75f, 5.8f));
            N.Flaeche("banden", new(1.24f * s, 1.95f, -1.25f + 1.8f * s), new(1.24f * s, 2.9f, -1.25f + 1.8f * s), new(1.24f * s, 2.9f, -1.25f - 1.8f * s), new(1.24f * s, 1.95f, -1.25f - 1.8f * s), new(s, 0, 0), new Rect(1, .25f * (nr % 4), -1, .25f));
        }
        Koerper(N, f, -1.15f, 1.15f, new(1.75f, .55f), new(1.75f, 2.75f), new(3.05f, 2.75f), new(3.65f, 1.75f), new(3.8f, 1.4f), new(3.8f, .5f));
        Koerper(N, GLAS, -1.02f, 1.02f, new(3.02f, 2.62f), new(3.14f, 2.66f), new(3.70f, 1.76f), new(3.55f, 1.72f));
        foreach (int s in new[] { -1, 1 }) { Koerper(N, GLAS, s * 1.16f - .012f, s * 1.16f + .012f, new(2.1f, 1.75f), new(2.1f, 2.55f), new(2.95f, 2.55f), new(3.35f, 1.75f)); N.Kasten("zelt_weiss", new(s * .85f, .95f, 3.81f), new(.32f, .22f, .04f)); N.Kasten(DUNKEL, new(s * 1.38f, 2.0f, 3.25f), new(.2f, .4f, .1f), .02f); }
        N.Kasten(DUNKEL, new(0, .55f, 3.82f), new(2.3f, .28f, .12f), .03f);
        N.Pop();
        // Markise, Tisch und Werkbank darunter
        N.Flaeche(f, new(.13f, 2.75f, -3.6f), new(.13f, 2.75f, 1.0f), new(2.45f, 2.3f, 1.0f), new(2.45f, 2.3f, -3.6f), new Vector3(.19f, .98f, 0));
        N.Flaeche(f, new(.13f, 2.74f, -3.6f), new(.13f, 2.74f, 1.0f), new(2.45f, 2.29f, 1.0f), new(2.45f, 2.29f, -3.6f), new Vector3(-.19f, -.98f, 0));
        foreach (float z in new[] { -3.55f, .95f }) N.Rohr(STAHL, new(2.42f, -.5f, z), new(2.42f, 2.3f, z), .02f, -1, 6);
        N.Kasten("holzbank", new(1.2f, .82f, -2.7f), new(1.7f, .05f, .7f)); foreach (float x in new[] { .45f, 1.95f }) N.Kasten(STAHL, new(x, .4f, -2.7f), new(.05f, .8f, .6f));
        N.Kasten("zelt_rot", new(.8f, .98f, -2.7f), new(.5f, .28f, .3f), .02f);
    }
    static void Bannerwand(Netz N, int nr, float tief)
    {
        const float B = 4.0f, u = .85f, o = 2.98f;
        foreach (int s in new[] { 1, -1 }) N.Flaeche(s > 0 ? "banden" : DUNKEL, new(B * s, u, .03f * s), new(B * s, o, .03f * s), new(-B * s, o, .03f * s), new(-B * s, u, .03f * s), new(0, 0, s), new Rect(0, .25f * (nr % 4), 1, .25f));
        for (int i = 0; i < 4; i++) { float x = -B + 2 * B * i / 3; N.Rohr(STAHL, new(x, -tief - .5f, 0), new(x, o + .1f, 0), .035f); N.Rohr(STAHL, new(x, -tief - .5f, -1.5f), new(x, 2.2f, -.03f), .028f); }
        foreach (float y in new[] { u, o }) N.Rohr(STAHL, new(-B, y, 0), new(B, y, 0), .03f);
    }

    // ---------- Altes Material an den Pisten ----------
    const string BETON = "altbeton", ROST = "rostrohr", BRETT = "trommelholz";
    /// Stoffe, die nur diese Stücke und die Schlammsenken brauchen. BRAUCHT = Kennungen im Repertoire
    public static readonly string[] BRAUCHT = { "rep:beton_abgeplatzt", "rep:rost", "rep:bretter_verwittert", "rep:lehm_rissig", "rep:piste_steinig", "rep:reifen_erde" };
    public static void Material()
    {
        Stoffe.Lit(BETON, MotocrossOrt.Satz("rep:beton_abgeplatzt"), 1.5f, new(.88f, .80f, .72f), 0, .4f);
        Stoffe.Lit(ROST, MotocrossOrt.Satz("rep:rost"), 2.2f, new(.90f, .80f, .74f), 0, .5f);
        Stoffe.Lit(BRETT, MotocrossOrt.Satz("rep:bretter_verwittert"), 1, new(.90f, .80f, .70f), 0, .5f);
        Stoffe.Lit("rissrand", MotocrossOrt.Satz("rep:lehm_rissig"), 2.4f, new(.70f, .45f, .33f), 0, .5f, 1.2f);
        Stoffe.Lit("haldenstein", MotocrossNatur.Boden("fels_grau"), 1.6f, new(1.05f, .70f, .54f), 0, .35f, 1.1f);
        Stoffe.Glatt("grubenwasser", "#3b2517", .95f);
        Stoffe.Glatt("schranke_rot", "#a32318", .4f);
        Stoffe.Glatt("schranke_weiss", "#cfcabf", .4f);
    }
    static float Zufall(int nr, int i, int saat) => Bewuchs.Zahl(nr, i, saat);
    /// Offenes Rohr entlang a–b mit Wandstärke, innen dunkel
    static void Hohlrohr(Netz N, string stoff, Vector3 a, Vector3 b, float r, float wand, int ecken = 16)
    {
        N.Rohr(stoff, a, b, r, -1, ecken);
        var v = (b - a).normalized; var q = Mathf.Abs(v.y) > .9f ? Vector3.right : Vector3.Cross(Vector3.up, v).normalized; var h = Vector3.Cross(v, q);
        for (int i = 0; i < ecken; i++)
        {
            float w0 = i * 2 * Mathf.PI / ecken, w1 = (i + 1) * 2 * Mathf.PI / ecken; Vector3 p = q * Mathf.Cos(w0) + h * Mathf.Sin(w0), s = q * Mathf.Cos(w1) + h * Mathf.Sin(w1), innen = (p + s).normalized * -1;
            foreach (var (e, n) in new[] { (a, v * -1), (b, v) }) N.Flaeche(stoff, e + p * r, e + s * r, e + s * (r - wand), e + p * (r - wand), n);
            N.Flaeche(DUNKEL, a + p * (r - wand), a + s * (r - wand), b + s * (r - wand), b + p * (r - wand), innen);
        }
    }
    /// Pyramide aus rostigen Rohren auf Kanthölzern, zwei sind heruntergerollt
    static void Rohrstapel(Netz N, int nr)
    {
        const float R = .27f;
        foreach (float z in new[] { -1.8f, 1.7f }) N.Kasten(BRETT, new(0, .05f, z), new(2.3f, .16f, .16f));
        foreach (int s in new[] { -1, 1 }) foreach (float z in new[] { -1.8f, 1.7f }) N.Kasten(BRETT, new(s * 1.12f, .16f, z), new(.14f, .22f, .16f));
        for (int j = 0; j < 3; j++) for (int i = 0; i < 4 - j; i++)
        {
            if (j == 2 && nr % 3 == 1) continue;
            float x = (i - (3 - j) / 2f) * R * 2.02f, y = .13f + R + j * R * 1.75f, z = .35f * (Zufall(nr, j * 7 + i, 351) - .5f), l = 2.7f;
            Hohlrohr(N, ROST, new(x, y, z - l), new(x, y, z + l), R, .035f);
            foreach (int s in new[] { -1, 1 }) N.Rohr(ROST, new(x, y, z + s * l), new(x, y, z + s * (l - .06f)), R * 1.05f, -1, 16);
        }
        Hohlrohr(N, ROST, new(1.35f, R - .08f, -2.4f), new(1.75f, R - .04f, 2.3f), R, .035f);
    }
    /// Reifen eines Muldenkippers, Achse nach oben (Lage 0) oder angelehnt
    static void Grossreifen(Netz N, float r, float breit)
    {
        Vector2[] p = { new(r * .56f, -.34f), new(r * .60f, -.48f), new(r * .86f, -.50f), new(r * .98f, -.38f), new(r, 0), new(r * .98f, .38f), new(r * .86f, .50f), new(r * .60f, .48f), new(r * .56f, .34f) };
        const int E = 28; float W(int i) => i % E * 2 * Mathf.PI / E;
        for (int k = 0; k < p.Length; k++)
        {
            Vector2 a = p[k], b = p[(k + 1) % p.Length]; float ay = a.y * breit, by = b.y * breit; var n2 = new Vector2(by - ay, a.x - b.x).normalized; // zeigt aus dem Gummi heraus
            string stoff = k == p.Length - 1 ? DUNKEL : GUMMI;
            for (int i = 0; i < E; i++)
            {
                Vector3 u = new(Mathf.Cos(W(i)), 0, Mathf.Sin(W(i))), v = new(Mathf.Cos(W(i + 1)), 0, Mathf.Sin(W(i + 1))), n = (u + v).normalized * n2.x + Vector3.up * n2.y;
                N.Flaeche(stoff, u * a.x + Vector3.up * ay, v * a.x + Vector3.up * ay, v * b.x + Vector3.up * by, u * b.x + Vector3.up * by, n);
            }
        }
        for (int i = 0; i < E; i++) foreach (int s in new[] { -1, 1 }) // Stollen, oben und unten versetzt
        {
            float w = (i + (s > 0 ? .5f : 0)) * 360f / E; N.Push(Matrix4x4.TRS(Quaternion.Euler(0, w, 0) * new Vector3(0, s * breit * .24f, r * .985f), Quaternion.Euler(0, w, 0) * Quaternion.Euler(0, 0, s * 24), Vector3.one));
            N.Kasten(GUMMI, Vector3.zero, new(r * .115f, breit * .46f, .09f)); N.Pop();
        }
    }
    static void Muldenreifen(Netz N, int nr)
    {
        const float R = .92f, B = .56f;
        int n = 2 + nr / 4 % 2;
        for (int i = 0; i < n; i++) { N.Push(Matrix4x4.TRS(new(-.75f + .16f * (Zufall(nr, i, 352) - .5f), B * (i + .47f), -.9f + .16f * (Zufall(nr, i, 353) - .5f)), Quaternion.Euler(0, Zufall(nr, i, 354) * 90, 0), Vector3.one)); Grossreifen(N, R, B); N.Pop(); }
        // Einer lehnt am Stapel, einer liegt halb im Dreck
        N.Push(Matrix4x4.TRS(new(.52f, .80f, -.75f), Quaternion.Euler(0, 0, -68), Vector3.one)); Grossreifen(N, R, B); N.Pop();
        N.Push(Matrix4x4.TRS(new(.05f, .16f, 1.25f), Quaternion.Euler(9, 40, 0), Vector3.one)); Grossreifen(N, R, B); N.Pop();
    }
    /// Schachtringe aus Beton, gestapelt und umgekippt, dazu gebrochene Platten
    static void Schachtringe(Netz N, int nr)
    {
        const float R = .78f, H = .72f;
        for (int i = 0; i < 2; i++) { float x = -.75f + .10f * (Zufall(nr, i, 355) - .5f); Hohlrohr(N, BETON, new(x, -.1f + i * (H + .02f), -1.6f), new(x, H * (i + 1), -1.6f), R, .13f, 22); }
        Hohlrohr(N, BETON, new(.95f, .30f, -1.9f), new(.95f, H + .02f, -1.7f), R * .95f, .13f, 22);
        Hohlrohr(N, BETON, new(-.35f, R - .08f, .55f), new(.35f, R - .10f, .90f), R, .13f, 22);
        for (int i = 0; i < 4; i++)
        {
            N.Push(Matrix4x4.TRS(new(-.5f + .28f * i, .10f + i * .13f, 2.15f + .15f * (i % 2)), Quaternion.Euler(-3 + 5 * Zufall(nr, i, 356), 18 * i + 30 * Zufall(nr, i, 357), i == 3 ? 14 : 2), Vector3.one));
            N.Kasten(BETON, Vector3.zero, new(1.7f - .2f * i, .13f, 1.05f), .02f); N.Pop();
        }
    }
    /// Kabeltrommeln aus Holz: eine steht, eine liegt auf der Seite als Tisch, eine ist noch bewickelt
    static void Kabeltrommeln(Netz N, int nr)
    {
        void Trommel(float r, float breit, bool voll)
        {
            foreach (int s in new[] { -1, 1 })
            {
                N.Rohr(BRETT, new(0, s * breit / 2, 0), new(0, s * (breit / 2 + .07f), 0), r, -1, 24, true); N.Rohr(BRETT, new(0, s * (breit / 2 + .07f), 0), new(0, s * breit / 2, 0), r, -1, 24, true);
                for (int i = -1; i <= 1; i += 2) N.Kasten(BRETT, new(i * r * .42f, s * (breit / 2 + .09f), 0), new(.16f, .05f, r * 1.75f));
                N.Rohr(ROST, new(0, s * (breit / 2 + .07f), 0), new(0, s * (breit / 2 + .10f), 0), r * .16f, -1, 12, true);
            }
            if (!voll) { N.Rohr(BRETT, new(0, -breit / 2, 0), new(0, breit / 2, 0), r * .46f, -1, 16); return; }
            int n = Mathf.RoundToInt(breit / .11f); for (int i = 0; i < n; i++) { float y = -breit / 2 + (i + .5f) * breit / n; N.Rohr(GUMMI, new(0, y - .05f, 0), new(0, y, 0), r * .74f, r * .79f, 18); N.Rohr(GUMMI, new(0, y, 0), new(0, y + .05f, 0), r * .79f, r * .74f, 18); }
        }
        void Stell(Vector3 p, Quaternion q, float r, float breit, bool voll) { N.Push(Matrix4x4.TRS(p, q, Vector3.one)); Trommel(r, breit, voll); N.Pop(); }
        Stell(new(-.25f, .88f, -1.15f), Quaternion.Euler(0, 12, 90), .92f, .85f, nr / 4 % 2 == 0);
        Stell(new(.10f, .44f, .85f), Quaternion.Euler(0, 30, 2), .85f, .68f, false);
        Stell(new(-.75f, .52f, 2.05f), Quaternion.Euler(0, 64, 90), .58f, .5f, true);
    }

    /// Palettenstapel, eine Ladung Betonsteine und eine Palette, die am Stapel lehnt
    static void Paletten(Netz N, int nr)
    {
        void Palette()
        {
            for (int i = 0; i < 6; i++) N.Kasten(BRETT, new(-.5f + i * .2f, .125f, 0), new(.14f, .022f, .8f));
            foreach (float z in new[] { -.35f, 0, .35f }) { N.Kasten(BRETT, new(0, .065f, z), new(1.14f, .09f, .10f)); N.Kasten(BRETT, new(0, .011f, z), new(1.14f, .022f, .12f)); }
        }
        void Stell(Vector3 p, Quaternion q) { N.versatz = new(p.x * 1.7f + p.y * 5.3f, p.z * 2.3f + p.y * 3.1f); N.Push(Matrix4x4.TRS(p, q, Vector3.one)); Palette(); N.Pop(); N.versatz = default; }
        int hoch = 5 + (int)(4 * Zufall(nr, 1, 381));
        for (int i = 0; i < hoch; i++) Stell(new(-.55f + .09f * (Zufall(nr, i, 382) - .5f), i * .138f, -1.35f + .09f * (Zufall(nr, i, 383) - .5f)), Quaternion.Euler(0, 7 * (Zufall(nr, i, 384) - .5f), 0));
        Stell(new(.55f, .50f, -1.25f), Quaternion.Euler(4, 6, -64)); // lehnt am Stapel
        for (int i = 0; i < 2; i++) Stell(new(.35f, i * .138f, .65f + i * .05f), Quaternion.Euler(0, 22 + i * 9, 0));
        // Betonsteine auf der niedrigen Palette, die oberste Lage angebrochen
        N.Push(new Vector3(.35f, .28f, .70f), 31);
        for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) for (int k = 0; k < 2; k++)
            if (j < 3 || Zufall(nr, i * 2 + k, 385) < .45f) N.Kasten(BETON, new(-.42f + i * .28f, .10f + j * .195f, -.19f + k * .38f + .02f * (j % 2)), new(.27f, .19f, .365f));
        N.Pop();
        for (int i = 0; i < 4; i++) { N.Push(Matrix4x4.TRS(new(-.9f + 1.0f * Zufall(nr, i, 386), .07f, 1.45f + .7f * Zufall(nr, i, 387)), Quaternion.Euler(10 * i, 77 * i, 5), Vector3.one)); N.Kasten(BETON, Vector3.zero, new(.27f, .19f, .365f)); N.Pop(); }
    }
    /// Rot-weiße Absperrschranken in einer lockeren Reihe, eine ist umgefallen
    static void Schranken(Netz N, int nr)
    {
        const float LANG = 2.0f; const int FELDER = 8;
        for (int i = 0; i < 3; i++)
        {
            bool liegt = i == (int)(3 * Zufall(nr, 1, 388)) && nr % 2 == 0;
            N.Push(Matrix4x4.TRS(new(.35f * (Zufall(nr, i, 389) - .5f), liegt ? .10f : 0, (i - 1) * 2.25f), Quaternion.Euler(0, 90 + 26 * (Zufall(nr, i, 390) - .5f), 0) * Quaternion.Euler(liegt ? 84 : 3 * (Zufall(nr, i, 391) - .5f), 0, 0), Vector3.one));
            foreach (float y in new[] { .92f, .42f }) for (int k = 0; k < FELDER; k++) N.Kasten((k + (y > .5f ? 0 : 1)) % 2 == 0 ? "schranke_rot" : "schranke_weiss", new(-LANG / 2 + (k + .5f) * LANG / FELDER, y, 0), new(LANG / FELDER, y > .5f ? .20f : .12f, .035f));
            foreach (int s in new[] { -1, 1 }) { N.Rohr(STAHL, new(s * .82f, .06f, -.03f), new(s * .82f, 1.04f, -.03f), .02f, -1, 6); N.Kasten(GUMMI, new(s * .82f, .05f, 0), new(.26f, .10f, .72f)); }
            N.Pop();
        }
    }
    /// Drei große Blöcke dicht beieinander und Bruch darum herum, wie aus der Wand geholt und zur Seite geschoben
    static void Felsgruppe(Netz N, int nr)
    {
        var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i < 3; i++) { float r = new[] { 1.15f, .82f, .62f }[i] * (.8f + .35f * Zufall(nr, i, 392)); Stein(v, u, t, new(new[] { -.35f, .75f, -.45f }[i] + .4f * (Zufall(nr, i, 393) - .5f), r * .30f, new[] { -.9f, .55f, 1.55f }[i] + .4f * (Zufall(nr, i, 394) - .5f)), r, nr * 31 + i); }
        for (int i = 0; i < 12; i++) { float w = Zufall(nr, i, 395) * 6.2832f, z = Zufall(nr, i, 396), r = .08f + .22f * z * z; Stein(v, u, t, new(Mathf.Cos(w) * 1.7f * (.7f + .5f * z), r * .2f, Mathf.Sin(w) * 2.5f * (.7f + .5f * z)), r, nr * 31 + 5 + i); }
        for (int i = 0; i < t.Count; i += 3) { Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], n = Vector3.Cross(b - a, c - a).normalized; N.Dreieck("haldenstein", N.Ecke(a, n, u[t[i]]), N.Ecke(b, n, u[t[i + 1]]), N.Ecke(c, n, u[t[i + 2]])); }
    }

    // ---------- Schlammsenken und Reifenspuren ----------
    /// Trüber Tümpel mit aufgerissenem Rand. Gibt zwei Netze je Senke: Wasser und Risse, beide relativ zur Mitte
    public static (Vector3 ort, Mesh wasser, Mesh rand) Tuempel(Strecke T, Vector4 m, int nr)
    {
        const int RUND = 64, RING = 9;
        float unten = 1e9f; for (int i = -4; i <= 4; i++) for (int j = -4; j <= 4; j++) unten = Mathf.Min(unten, T.Sicht(m.x + i * .1f * m.w, m.y + j * .1f * m.w));
        var ort = new Vector3(m.x, unten + .34f * m.z, m.y);
        var w = new Netz(); for (int i = 0; i < RUND; i++) { float a = i * 2 * Mathf.PI / RUND, b = (i + 1) * 2 * Mathf.PI / RUND, r = m.w * .72f; Vector3 p = new(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), q = new(Mathf.Cos(b) * r, 0, Mathf.Sin(b) * r); w.Dreieck("grubenwasser", w.Ecke(Vector3.zero, Vector3.up), w.Ecke(q, Vector3.up), w.Ecke(p, Vector3.up)); }
        var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
        for (int j = 0; j <= RING; j++) for (int i = 0; i <= RUND; i++)
        {
            float a = i % RUND * 2 * Mathf.PI / RUND, q = j / (float)RING, aussen = m.w * (.88f + .36f * (Bewuchs.Rausch(Mathf.Cos(a) * 2.3f + nr * 5.1f, Mathf.Sin(a) * 2.3f, 361) - .5f) + .22f * (Bewuchs.Rausch(Mathf.Cos(a) * 7 + nr * 3.3f, Mathf.Sin(a) * 7, 362) - .5f)), r = Mathf.Lerp(m.w * .1f, aussen, q);
            float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, tief = j == RING ? -.12f : j == RING - 1 ? .01f : .045f;
            v.Add(new(x, T.Sicht(m.x + x, m.y + z) - ort.y + tief, z)); u.Add(new(m.x + x, m.y + z));
        }
        for (int j = 0; j < RING; j++) for (int i = 0; i < RUND; i++) { int a = j * (RUND + 1) + i, b = a + RUND + 1; t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); }
        var rand = new Mesh { name = "Rissrand " + nr }; rand.SetVertices(v); rand.SetUVs(0, u); rand.subMeshCount = 1; rand.SetTriangles(t, 0); rand.RecalculateNormals(); rand.RecalculateTangents(); rand.RecalculateBounds();
        return (ort, w.AlsMesh("Tümpel " + nr, out _), rand);
    }
    /// Reifenprofil auf den Pisten: je Stück Mitte, Richtung in Grad, Länge. Zwei Räder eines Lasters nebeneinander, mehrere Stücke hintereinander
    public static List<(Vector3 ort, float yaw, float lang)> Reifenspuren(Strecke T, List<Kulissenplan.Stueck> stuecke)
    {
        var o = new List<(Vector3, float, float)>(); if (T.vorlage.kern is not Grubenkern g) return o;
        const float SCHRITT = 5.5f; int zuege = 0;
        // Zuerst zwischen Bagger, Kipper, Radlader und Brecher: Da fahren sie den ganzen Tag, die Züge überlagern sich
        foreach (var w in Kulissenplan.Wege(stuecke))
        {
            if (w.l < 14 * 14 || zuege >= 12) continue; float lang = Mathf.Sqrt(w.l), rx = w.ex / lang, rz = w.ez / lang; int n = 0;
            for (float a = 5; a < lang - 5; a += SCHRITT)
            {
                float bogen = 2.2f * Mathf.Sin(a / lang * Mathf.PI) * (zuege % 2 == 0 ? 1 : -1), x = w.x + rx * a - rz * bogen, z = w.z + rz * a + rx * bogen; if (T.lat[T.Zelle(x, z)] < T.W + 6 || g.HinterFuss(x, z) > -3) continue;
                foreach (int s in new[] { -1, 1 }) { float X = x - rz * s * 1.05f, Z = z + rx * s * 1.05f; o.Add((new(X, T.Sicht(X, Z), Z), Mathf.Atan2(rx, rz) * Mathf.Rad2Deg, SCHRITT + .3f)); n++; }
            }
            if (n > 0) zuege++;
        }
        for (int j = 1; j < 19 && zuege < 22; j++) for (int i = 1; i < 19 && zuege < 22; i++)
        {
            float x = T.x0 + (i + Bewuchs.Zahl(i, j, 371)) * T.weit / 20, z = T.z0 + (j + Bewuchs.Zahl(i, j, 372)) * T.weit / 20; if (Bewuchs.Zahl(i, j, 374) > .75f || g.HinterFuss(x, z) > -4 || Mathf.Abs(g.Piste(x, z)) > 4) continue;
            float ziel = Bewuchs.Zahl(i, j, 373) < .5f ? -1.6f : 1.6f; int n = 0;
            for (int k = 0; k < 6; k++)
            {
                float p = g.Piste(x, z), gx = g.Piste(x + .5f, z) - p, gz = g.Piste(x, z + .5f) - p, l = Mathf.Sqrt(gx * gx + gz * gz); if (l < .1f || l > 1.6f) break;
                gx /= l; gz /= l; x -= gx * (p - ziel) * .8f; z -= gz * (p - ziel) * .8f; int c = T.Zelle(x, z);
                if (T.lat[c] > T.W + 5) foreach (int s in new[] { -1, 1 }) { float X = x + gx * s * 1.05f, Z = z + gz * s * 1.05f; o.Add((new(X, T.Sicht(X, Z), Z), Mathf.Atan2(-gz, gx) * Mathf.Rad2Deg, SCHRITT + .3f)); n++; }
                x += -gz * SCHRITT; z += gx * SCHRITT;
            }
            if (n > 0) zuege++;
        }
        return o;
    }
    /// Stellt Tümpel und Spuren auf. Ab SICHT Metern bleibt nur die Farbe im Gelände
    public static void Boden(Transform welt, Strecke T, Bewuchs plan)
    {
        if (T.vorlage.kern is not Grubenkern g) return;
        const float SICHT = 170; var e = new GameObject("Grubenboden").transform; e.SetParent(welt, false); int nr = 0;
        foreach (var m in g.mulden)
        {
            var (ort, wasser, rand) = Tuempel(T, m, ++nr); var o = new GameObject("Schlammsenke"); o.transform.SetParent(e, false); o.transform.position = ort;
            GameObject Teil(string name, Mesh netz, string stoff) { netz.RecalculateUVDistributionMetrics(); var q = new GameObject(name); q.transform.SetParent(o.transform, false); q.AddComponent<MeshFilter>().sharedMesh = MotocrossBau.Lege(netz); var r = q.AddComponent<MeshRenderer>(); r.sharedMaterial = Stoffe.Hol(stoff); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return q; }
            var a = Teil("Tümpel", wasser, "grubenwasser"); var b = Teil("Rissrand", rand, "rissrand");
            var gruppe = o.AddComponent<LODGroup>(); gruppe.SetLODs(new[] { new LOD(.05f, new Renderer[] { a.GetComponent<MeshRenderer>(), b.GetComponent<MeshRenderer>() }) }); gruppe.RecalculateBounds();
            var st = gruppe.GetLODs(); st[0].screenRelativeTransitionHeight = Mathf.Clamp(gruppe.size * 1.5f / (1.155f * SICHT), .001f, .9f); gruppe.SetLODs(st);
        }
        foreach (var (ort, yaw, lang) in Reifenspuren(T, plan.stuecke)) Basis.Repertoire.Repertoire.Aufkleber("reifen_erde", ort, Vector3.down, breite: .62f, drehung: -yaw, deckung: .8f, hoehe: lang, tiefe: 1.0f, sicht: 60, reihenfolge: 3, eltern: e);
    }

    // ---------- Lack ----------
    /// Baumaschine im Einsatz statt Schrott: sauberer Lack mit Staub und nur einzelnen Rostnestern. Das Scanbild aus dem Repertoire ist zur Hälfte Rost
    /// und sah auf ganzen Maschinen aus wie ein Tarnmuster. gelb = Lack an Grün gegen Rot erkennen, sonst (weißer Lack) an Blau gegen Rot
    public static Stoffe.Satz Lack(string rep, Color lack, bool gelb)
    {
        string id = RepertoireKatalog.Kennung(rep), ziel = $"{MotocrossBau.Aus}/Texturen/lack_{id}.png";
        if (!System.IO.File.Exists(ziel))
        {
            var p = Stoffe.Pixel($"{RepertoireKatalog.Ordner(rep)}/{id}_color.jpg", out int w, out int h); BodenBild.Kleiner(ref p, ref w, ref h, 2048);
            double summe = 0; foreach (var c in p) summe += c.r + c.g + c.b; float mittel = (float)(summe / p.Length / 765);
            Color staub = new(.56f, .40f, .29f);
            System.Threading.Tasks.Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    var c = p[y * w + x]; float u = x * 2 * Mathf.PI / w, v = y * 2 * Mathf.PI / h, hell = (c.r + c.g + c.b) / 765f;
                    float anteil = (gelb ? c.g : c.b) / Mathf.Max(1f, c.r), rost = 1 - Mathf.Clamp01((anteil - .52f) / .16f);
                    // Rost nur in wenigen Nestern, die nahtlos kacheln; Schlieren und Staub überall ein wenig
                    float fx = x / (float)w, fy = y / (float)h, nest = .45f * Kachelrausch(fx, fy, 3, 431) + .30f * Kachelrausch(fx, fy, 9, 432) + .25f * Kachelrausch(fx, fy, 31, 433), da = rost * Mathf.Clamp01((nest - (gelb ? .64f : .67f)) * 10);
                    float dreck = .10f + .14f * Mathf.Clamp01(.5f + .5f * Mathf.Sin(u * 2 + 2 * Mathf.Sin(v)) + (hell - mittel) * -1.5f);
                    var o = Color.Lerp(lack * (.90f + .10f * Mathf.Clamp(hell / mittel, .4f, 1.6f)), staub, dreck); o = Color.Lerp(o, new Color(c.r / 255f, c.g / 255f, c.b / 255f), da); o.a = 1; p[y * w + x] = o;
                }
            });
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.SetPixels32(p); System.IO.File.WriteAllBytes(ziel, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); UnityEditor.AssetDatabase.ImportAsset(ziel);
        }
        return new() { farbe = Stoffe.Tex(ziel) };
    }

    /// Wertrauschen 0..1, das nach n Zellen nahtlos kachelt (x, y von 0 bis 1)
    static float Kachelrausch(float x, float y, int n, int saat)
    {
        x *= n; y *= n; int i = (int)x, j = (int)y; float a = x - i, b = y - j; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b);
        float Z(int p, int q) => Bewuchs.Zahl(p % n, q % n, saat);
        return Mathf.Lerp(Mathf.Lerp(Z(i, j), Z(i + 1, j), a), Mathf.Lerp(Z(i, j + 1), Z(i + 1, j + 1), a), b);
    }

    // ---------- Halden ----------
    /// Stoffe eines Kegels in der Reihenfolge seiner Teilnetze
    public static readonly string[] KEGEL = { ERDE, "haldenstein" };
    /// Schüttkegel auf dem Gelände, Netz um seine Mitte. boden(x, z) = Höhe darunter in Weltmaßen
    public static Mesh Kegel(string name, Vector3 mitte, float hoch, float r, int keim, Func<float, float, float> boden)
    {
        const int RUND = 56, RING = 15;
        var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>(); var weg = new float[RUND + 1];
        static float Rund(float q) => (Mathf.Sqrt(q * q + .05f) - .2236f) / (1.0247f - .2236f); // 0 an der Spitze, 1 am Fuß, oben abgerundet statt spitz
        // Der Hang fällt gerade von der Spitze zum Boden am Fuß. Dem Gelände darunter darf er nicht folgen: Liegt der Kegel an einer Wand, bekäme er deren Knick als Flaschenhals
        float Hang(float x, float z, float q, float h) { float f = q > .05f ? 1 / q : 0, fuss = boden(mitte.x + x * f, mitte.z + z * f) - mitte.y; return Mathf.Max(fuss * Mathf.Min(1, Rund(q)) + h, boden(mitte.x + x, mitte.z + z) - mitte.y - .25f); }
        for (int j = 0; j <= RING; j++) for (int i = 0; i <= RUND; i++)
        {
            float w = i % RUND * Mathf.PI * 2 / RUND, q = j / (float)RING * 1.12f, c = Mathf.Cos(w), s = Mathf.Sin(w);
            float buckel = 1 + .32f * (Bewuchs.Rausch(c * 1.6f + keim * 3.1f, s * 1.6f, 401) - .5f) + .16f * q * (Bewuchs.Rausch(c * 6 + keim * 1.7f, s * 6, 404) - .5f);
            float x = c * r * q * buckel, z = s * r * q * buckel, X = mitte.x + x, Z = mitte.z + z;
            // Schüttwinkel gut 33°, oben rund; der Fuß läuft flach aus, dorthin rollt das Grobe. Feine Rinnen vom abrutschenden Material
            float a = Mathf.Max(0, 1 - Rund(q)), form = Mathf.Lerp(Mathf.Sin(a * Mathf.PI / 2), a, .62f) - .06f * Mathf.Sin(a * Mathf.PI) + .035f * Mathf.Clamp01(1 - Mathf.Abs(q - .98f) / .14f);
            float rinne = .16f * Mathf.Min(1, q * 2) * (Bewuchs.Rausch(c * 4.6f + keim, s * 4.6f + q * 1.3f, 402) - .5f) + .12f * (Bewuchs.Rausch(X * 1.9f, Z * 1.9f, 403) - .5f) + .55f * Mathf.Min(1, q * 2) * (Bewuchs.Rausch(X * .55f, Z * .55f, 405) - .5f), h = hoch * form + rinne * Mathf.Min(1, a * 5) * Mathf.Min(1, hoch / 3);
            var p = new Vector3(x, j == RING ? boden(X, Z) - mitte.y - .15f : Hang(x, z, q, h) - .02f, z);
            // Das Bild wird abgewickelt, nicht von oben aufgelegt: Abstand zur Spitze = Weg über den Hang. Sonst zieht es sich am steilen Teil zu Streifen
            if (j > 0) weg[i] += (p - v[v.Count - RUND - 1]).magnitude;
            v.Add(p); u.Add(new(mitte.x + c * weg[i], mitte.z + s * weg[i]));
        }
        for (int j = 0; j < RING; j++) for (int i = 0; i < RUND; i++) { int a = j * (RUND + 1) + i, b = a + RUND + 1; t.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); }
        // Steine: am Fuß viele und große, weiter oben wenige kleine
        var steine = new List<int>(); int zahl = 16 + Mathf.RoundToInt(r * 4);
        for (int k = 0; k < zahl; k++)
        {
            float w = Zufall(keim, k, 411) * Mathf.PI * 2, tief = Zufall(keim, k, 412), q = k % 4 == 0 ? .35f + .5f * tief : .86f + .36f * tief * tief, z0 = Zufall(keim, k, 413), g = q < .85f ? .07f + .08f * z0 : .09f + .34f * z0 * z0 * z0;
            float x = Mathf.Cos(w) * r * q, z = Mathf.Sin(w) * r * q, a = Mathf.Max(0, 1 - Rund(q)), h = hoch * (Mathf.Lerp(Mathf.Sin(a * Mathf.PI / 2), a, .62f) - .06f * Mathf.Sin(a * Mathf.PI));
            Stein(v, u, steine, new(x, Mathf.Max(Hang(x, z, q, h), boden(mitte.x + x, mitte.z + z) - mitte.y) + g * .25f, z), g, keim * 97 + k);
        }
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, u); m.subMeshCount = 2; m.SetTriangles(t, 0); m.SetTriangles(steine, 1); m.RecalculateNormals();
        // Naht und Spitze haben doppelte Ecken: ohne gemeinsame Normale liefe dort ein harter Knick den Hang hinunter
        var nor = m.normals; var oben = Vector3.zero; for (int i = 0; i <= RUND; i++) oben += nor[i] + nor[RUND + 1 + i]; for (int i = 0; i <= RUND; i++) nor[i] = oben.normalized;
        for (int j = 1; j <= RING; j++) { int a = j * (RUND + 1), b = a + RUND; nor[a] = nor[b] = (nor[a] + nor[b]).normalized; }
        m.normals = nor; m.RecalculateTangents(); m.RecalculateBounds(); return m;
    }
    /// Mehrere Schüttungen, die zu einer Halde zusammenwachsen: ein Höhenfeld im halben Meter Raster statt einzelner Kegel. kegel = Mitte x, y = Höhe, z, w = Halbmesser.
    /// Was unter dem Gelände läge, bleibt weg; an der Wand taucht die Halde einfach in den Fels. Gibt die Mitte und das Netz relativ dazu, Stoffe wie KEGEL
    public static (Vector3 mitte, Mesh netz) Schutthalde(string name, List<Vector4> kegel, int keim, Func<float, float, float> boden)
    {
        const float RASTER = .5f, UEBER = 1.25f; const int RICHTUNGEN = 24;
        static float Rund(float q) => (Mathf.Sqrt(q * q + .05f) - .2236f) / (1.0247f - .2236f);
        Vector4 k0 = kegel[0], kn = kegel[^1]; var laengs = kegel.Count > 1 ? new Vector2(kn.x - k0.x, kn.z - k0.z).normalized : new Vector2(1, 0); var quer = new Vector2(-laengs.y, laengs.x);
        float u0 = 1e9f, u1 = -1e9f, v0 = 1e9f, v1 = -1e9f; foreach (var k in kegel) { float a = k.x * laengs.x + k.z * laengs.y, b = k.x * quer.x + k.z * quer.y, r = k.w * UEBER; u0 = Mathf.Min(u0, a - r); u1 = Mathf.Max(u1, a + r); v0 = Mathf.Min(v0, b - r); v1 = Mathf.Max(v1, b + r); }
        // Spitze und Fußpunkte jedes Kegels: Dazwischen fällt der Hang gerade, statt den Knick der Wand darunter nachzuzeichnen
        var spitze = new float[kegel.Count]; var fuss = new float[kegel.Count, RICHTUNGEN];
        for (int i = 0; i < kegel.Count; i++) { var k = kegel[i]; float tief = 1e9f; for (int j = 0; j < RICHTUNGEN; j++) { float w = j * 2 * Mathf.PI / RICHTUNGEN; tief = Mathf.Min(tief, fuss[i, j] = boden(k.x + Mathf.Cos(w) * k.w, k.z + Mathf.Sin(w) * k.w)); }
            // Die Höhe zählt ab dem Grubenboden davor, nicht ab der Stelle in der Wand: sonst stünde dort ein steiler Zapfen
            spitze[i] = Mathf.Min(boden(k.x, k.z), tief + .5f); for (int j = 0; j < RICHTUNGEN; j++) fuss[i, j] = Mathf.Min(fuss[i, j], spitze[i] + .6f); }
        float Feld(float x, float z)
        {
            float h = -1e9f, grob = 1.0f * (Bewuchs.Rausch(x * .30f, z * .30f, 405) - .5f) + .34f * (Bewuchs.Rausch(x * 1.05f, z * 1.05f, 403) - .5f);
            for (int i = 0; i < kegel.Count; i++)
            {
                var k = kegel[i]; float dx = x - k.x, dz = z - k.z, d = Mathf.Sqrt(dx * dx + dz * dz); if (d > k.w * UEBER) continue;
                float c = d > .01f ? dx / d : 1, s = d > .01f ? dz / d : 0, q = d / k.w * (1 + .45f * (Bewuchs.Rausch(c * 1.5f + (keim + i) * 3.1f, s * 1.5f, 401) - .5f)), rund = Rund(q), a = Mathf.Max(0, 1 - rund);
                float w = Mathf.Repeat(Mathf.Atan2(dz, dx) / (2 * Mathf.PI), 1) * RICHTUNGEN; int e = (int)w % RICHTUNGEN; w -= (int)w; float unten = Mathf.Lerp(fuss[i, e], fuss[i, (e + 1) % RICHTUNGEN], w);
                // Rinnen laufen vom oberen Drittel bis über den Fuß, einzelne sind tief ausgewaschen
                float grat = 1 - Mathf.Abs(2 * Bewuchs.Rausch(c * 4.2f + keim + i * 1.7f, s * 4.2f + q * .5f, 402) - 1), rinne = grat * grat * grat * grat * Mathf.Clamp01(q * 2.2f - .5f) * Mathf.Clamp01((1.15f - q) * 3) * Mathf.Min(.85f, .20f * k.y);
                h = Mathf.Max(h, Mathf.Lerp(spitze[i], unten, Mathf.Min(1, rund)) + k.y * (a - .07f * Mathf.Sin(a * Mathf.PI)) - rinne + grob * Mathf.Min(1, .25f + k.y * .28f) - (q > 1 ? (q - 1) * k.y : 0));
            }
            return h;
        }
        int nu = Mathf.CeilToInt((u1 - u0) / RASTER) + 1, nv = Mathf.CeilToInt((v1 - v0) / RASTER) + 1; float um = (u0 + u1) / 2, vm = (v0 + v1) / 2; Vector3 mitte = new(laengs.x * um + quer.x * vm, 0, laengs.y * um + quer.y * vm); mitte.y = boden(k0.x, k0.z);
        var hoch = new float[nu * nv]; var frei = new bool[nu * nv]; var nummer = new int[nu * nv]; (float x, float z) Ort(int i, int j) => (laengs.x * (u0 + i * RASTER) + quer.x * (v0 + j * RASTER), laengs.y * (u0 + i * RASTER) + quer.y * (v0 + j * RASTER));
        for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { var (x, z) = Ort(i, j); float f = Feld(x, z), b = boden(x, z); int n = j * nu + i; frei[n] = f > b; hoch[n] = Mathf.Max(f, b - .35f); nummer[n] = -1; }
        var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
        int Ecke(int i, int j) { int n = j * nu + i; if (nummer[n] < 0) { var (x, z) = Ort(i, j); nummer[n] = v.Count; v.Add(new(x - mitte.x, hoch[n] - mitte.y, z - mitte.z)); u.Add(new(u0 + i * RASTER, (v0 + j * RASTER) * 1.2f)); } return nummer[n]; }
        for (int j = 0; j < nv - 1; j++) for (int i = 0; i < nu - 1; i++)
        {
            int n = j * nu + i; if (!frei[n] && !frei[n + 1] && !frei[n + nu] && !frei[n + nu + 1]) continue; int a = Ecke(i, j), b = Ecke(i + 1, j), c = Ecke(i, j + 1), d = Ecke(i + 1, j + 1);
            // Diagonale entlang des flacheren Knicks, sonst zackt der Grat
            if (Mathf.Abs(hoch[n] - hoch[n + nu + 1]) < Mathf.Abs(hoch[n + 1] - hoch[n + nu])) t.AddRange(new[] { a, c, d, a, d, b }); else t.AddRange(new[] { a, c, b, b, c, d });
        }
        if (t.Count > 0 && Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]).y < 0) for (int i = 0; i < t.Count; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
        // Grobes rollt am weitesten: Blöcke in Nestern vor dem Fuß der großen Kegel, feiner Bruch darum herum
        var steine = new List<int>();
        for (int i = 0; i < kegel.Count; i++)
        {
            var k = kegel[i]; if (k.y < 1.1f) continue; float nest = Zufall(keim, i, 416) * 6.2832f; int zahl = 3 + Mathf.RoundToInt(k.y * 1.7f), gross = k.y > 2.6f ? 1 + (int)(3 * Zufall(keim, i, 417)) : 0;
            for (int j = 0; j < zahl + gross; j++)
            {
                bool block = j >= zahl; int nr = i * 37 + j; float z0 = Zufall(keim, nr, 413), w = block ? nest + .5f * (Zufall(keim, nr, 411) - .5f) : Zufall(keim, nr, 411) * 6.2832f, q = (block ? 1.02f : .80f) + .38f * Zufall(keim, nr, 412), g = block ? .38f + .55f * z0 : .08f + .16f * z0 * z0;
                float x = k.x + Mathf.Cos(w) * k.w * q, z = k.z + Mathf.Sin(w) * k.w * q, b = boden(x, z); if (b > spitze[i] + .7f) continue; // steckt in der Wand
                Stein(v, u, steine, new(x - mitte.x, Mathf.Max(Feld(x, z), b) - mitte.y + g * .12f, z - mitte.z), g, keim * 97 + nr);
            }
        }
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, u); m.subMeshCount = 2; m.SetTriangles(t, 0); m.SetTriangles(steine, 1); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); return (mitte, m);
    }
    /// Geröll am Fuß der Abraumhaufen, die im Gelände stecken: ein Netz je KACHEL Meter
    public static List<(Vector3 ort, Mesh netz)> Geroell(Strecke T)
    {
        const float KACHEL = 64; var o = new List<(Vector3, Mesh)>(); if (T.vorlage.kern is not Grubenkern g) return o;
        foreach (var feld in g.Abraumhaufen().Select((k, i) => (k, i)).GroupBy(q => ((int)Mathf.Floor(q.k.x / KACHEL), (int)Mathf.Floor(q.k.y / KACHEL))).OrderBy(f => f.Key))
        {
            var erster = feld.First().k; var ort = new Vector3(erster.x, T.Sicht(erster.x, erster.y), erster.y); var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
            foreach (var (k, i) in feld)
            {
                int zahl = 2 + Mathf.RoundToInt(k.z * 2.4f);
                for (int j = 0; j < zahl; j++) { float w = Zufall(i, j, 418) * 6.2832f, z0 = Zufall(i, j, 419), q = .55f + .65f * Zufall(i, j, 420), r = j == 0 && k.z > 1.4f ? .24f + .30f * z0 : .06f + .13f * z0 * z0, x = k.x + Mathf.Cos(w) * k.w * q, z = k.y + Mathf.Sin(w) * k.w * q; if (T.lat[T.Zelle(x, z)] < T.W + 6) continue; Stein(v, u, t, new(x - ort.x, T.Sicht(x, z) - ort.y + r * .15f, z - ort.z), r, 5000 + i * 23 + j); }
            }
            if (t.Count == 0) continue; var m = new Mesh { name = "Geröll " + (o.Count + 1) }; m.SetVertices(v); m.SetUVs(0, u); m.subMeshCount = 1; m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); o.Add((ort, m));
        }
        return o;
    }
    static readonly Vector3[] ZWANZIG = Zwanzigflach();
    /// Ecken der 20 Dreiecke eines Ikosaeders, je drei hintereinander, von außen gesehen im Uhrzeigersinn
    static Vector3[] Zwanzigflach()
    {
        float g = (1 + Mathf.Sqrt(5)) / 2; Vector3[] e = { new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g), new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1) };
        int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
        var o = new Vector3[60];
        for (int i = 0; i < 60; i += 3)
        {
            Vector3 a = e[f[i]].normalized, b = e[f[i + 1]].normalized, c = e[f[i + 2]].normalized; bool gut = Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) > 0;
            o[i] = a; o[i + 1] = gut ? b : c; o[i + 2] = gut ? c : b;
        }
        return o;
    }
    /// Kantiger Brocken: 20 Flächen, die großen 80. Jede Fläche hat eigene Ecken, so bleiben die Bruchkanten scharf
    static void Stein(List<Vector3> v, List<Vector2> u, List<int> t, Vector3 ort, float r, int keim)
    {
        var dreh = Quaternion.Euler(360 * Zufall(keim, 1, 414), 360 * Zufall(keim, 2, 414), 0); Vector3 form = new(.75f + .5f * Zufall(keim, 3, 414), .55f + .3f * Zufall(keim, 4, 414), .75f + .5f * Zufall(keim, 5, 414));
        Vector3 P(Vector3 d) { d = d.normalized; float dick = .72f + .56f * Bewuchs.Rausch(d.x * 1.3f + d.y * .9f + keim * 2.3f, d.z * 1.3f - d.y * .7f, 415); var q = dreh * d * (dick * r); return ort + new Vector3(q.x * form.x, q.y * form.y, q.z * form.z); }
        void Flaeche(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 A = P(a), B = P(b), C = P(c), n = Vector3.Cross(B - A, C - A); float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
            foreach (var p in new[] { A, B, C }) { t.Add(v.Count); v.Add(p); u.Add((y >= x && y >= z ? new Vector2(p.x, p.z) : x > z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y)) + new Vector2(keim * .37f % 3, keim * .61f % 3)); }
        }
        for (int i = 0; i < 60; i += 3)
        {
            Vector3 a = ZWANZIG[i], b = ZWANZIG[i + 1], c = ZWANZIG[i + 2]; if (r < .22f) { Flaeche(a, b, c); continue; }
            Vector3 d = a + b, e = b + c, f = c + a; Flaeche(a, d, f); Flaeche(d, b, e); Flaeche(f, e, c); Flaeche(d, e, f);
        }
    }
}
