using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Gezimmertes im Freeride-Park: Startrampe und Startplatz am Gipfel, Absprünge aus Brettern, Knüppeldämme, Holzwände außen in Kurven,
/// Randstämme an Schrägfahrten und Bäume, die über dem Trail hängen. Den Boden darunter rechnet Strecke.cs. Bretter liegen knapp darüber, das Rad rollt also sichtbar auf Holz
public static class MotocrossHolz
{
    const string BRETT = "rampenbretter", BALKEN = "rampenbalken", RINDE = "rampenstamm", SCHNITT = "hirnholz";
    /// Oberkante der Bretter über dem Boden · Breite und Dicke eines Bretts · Fuge (Meter)
    const float LIEGT = Relief.BRETTER, BREIT = .19f, DICK = .045f, FUGE = .018f;
    /// So weit reicht das Holz an Rampen über die Fahrbahn hinaus (Meter)
    const float UEBER = Rillenplan.UEBER;
    /// Ab so vielen Metern steht die einfache Fassung da, ab SICHT gar keine mehr (bei 60° Bildwinkel). Vereinfacht: GROB Bretter zu einem, Rundholz mit KANTEN Ecken
    const float FERN = 45, SICHT = 450;
    const int GROB = 3, KANTEN = 5;
    /// Gerade entsteht die einfache Fassung
    static bool grob;
    static int Ecken(int n) => grob ? KANTEN : n;

    public static void Bauen(Transform welt, Strecke T, Bewuchs plan)
    {
        static void Ohne(Material m) => m.SetFloat("_SupportDecals", 0); // sonst läge die Spur aus Erde auch auf dem Holz
        MotocrossOrt.Bauwerkstoffe();
        Stoffe.Lit(BRETT, MotocrossOrt.Satz("rep:bretter_verwittert"), 1, new(.92f, .82f, .70f), 0, .5f, 1.2f, Ohne);
        Stoffe.Lit(BALKEN, MotocrossNatur.Rinde(), 1.2f, new(.86f, .76f, .66f), 0, .5f, 1, Ohne);
        Stoffe.Lit(RINDE, MotocrossNatur.Rinde(), 1, new(.78f, .72f, .66f), 0, .6f, 1.3f, Ohne);
        var e = MotocrossBau.Leer("Holz", welt); int nr = 0;
        foreach (var f in T.teile)
        {
            var l = T.LinieBei(T.Index(f.s));
            var mitte = T.Ort(f.s, 0, out _);
            nr++;
            Netz Zimmere(bool einfach)
            {
                grob = einfach;
                var N = new Netz();
                var z = new Zufall(900 + nr);
                N.Push(-mitte);
                if (f.art == "deck") Startrampe(N, T, l, f, z);
                else if (f.art == "sprung" && f.holz) Absprung(N, T, l, f, z);
                else if (f.art == "knueppel") Knueppel(N, T, l, f, z);
                else if (f.art == "wand") Wand(N, T, l, f, z);
                else if (f.art == "schraeg") Randstamm(N, T, l, f, z);
                N.Pop();
                grob = false;
                return N;
            }
            Stufen(Zimmere(false), Zimmere(true), e, "Holz " + f.name, mitte);
        }
        foreach (string name in new[] { "Wurzelgasse", "Fuchsbau", "Krähennest", "Holzweg" }) Torbaum(e, T, name, nr++);
        Gipfel(e, T, plan);
        Debug.Log($"HOLZ: {T.teile.Count(f => f.holz)} Absprünge, {T.teile.Count(f => f.art == "knueppel")} Knüppeldämme, {T.teile.Count(f => f.art == "wand")} Holzwände, {T.teile.Count(f => f.art == "schraeg")} Schrägfahrten");
    }
    static void Stell(Netz N, Transform e, string name, Vector3 ort, float yaw)
    {
        if (N.Ecken == 0) return; var m = N.AlsMesh(name, out var stoffe); m.RecalculateUVDistributionMetrics();
        MotocrossBau.Ding(name, e, MotocrossBau.Lege(m), stoffe, ort).transform.localRotation = Quaternion.Euler(0, yaw, 0);
    }

    /// Zwei Detailstufen, am Übergang blendet Unity weich um
    static void Stufen(Netz fein, Netz einfach, Transform e, string name, Vector3 ort)
    {
        if (fein.Ecken == 0) return;
        var o = MotocrossBau.Leer(name, e, ort).gameObject;
        Renderer Teil(Netz N, string teil)
        {
            var m = N.AlsMesh(name + teil, out var stoffe);
            m.RecalculateUVDistributionMetrics();
            return MotocrossBau.Ding(name + teil, o.transform, MotocrossBau.Lege(m), stoffe).GetComponent<MeshRenderer>();
        }
        var nah = Teil(fein, "");
        var fern = Teil(einfach, " fern");
        var g = o.AddComponent<LODGroup>();
        g.fadeMode = LODFadeMode.CrossFade;
        g.SetLODs(new[] { new LOD(.5f, new[] { nah }), new LOD(.01f, new[] { fern }) });
        g.RecalculateBounds();
        float Hoehe(float meter) => g.size * 1.5f / (1.155f * meter); // 1,5 = LOD-Einstellung des Spiels, siehe MotocrossOrt.Hoehe
        g.SetLODs(new[] { new LOD(Mathf.Min(.9f, Hoehe(FERN)), new[] { nah }) { fadeTransitionWidth = .12f }, new LOD(Hoehe(SICHT), new[] { fern }) { fadeTransitionWidth = .12f } });
    }

    // ---------- Bretter und Rundholz ----------
    /// Punkt auf dem Boden, q Meter rechts der Linie. Strecke.Ort springt in Schritten von einem halben Meter, für Bretter muss es dazwischen weitergehen
    static Vector3 Boden(Strecke T, float s, float q)
    {
        int i = T.Index(s); var a = T.Ort(i * Strecke.DS + .01f, q, out _); var b = T.Ort((i + 1) * Strecke.DS + .01f, q, out _); var p = Vector3.Lerp(a, b, s / Strecke.DS - i); p.y = T.Sicht(p.x, p.z); return p;
    }
    /// Wie Boden, aber außerhalb von ±rand auf der Höhe des Rands: Dort fällt die Erde schon ab, das Holz läuft gerade weiter und steht über
    static Vector3 Eben(Strecke T, float s, float q, float rand) { var p = Boden(T, s, q); if (Mathf.Abs(q) > rand) p.y = Boden(T, s, Mathf.Sign(q) * rand).y; return p; }
    /// Brett von a nach b (Oberkante), vorn = Fahrtrichtung
    static void Brett(Netz N, Vector3 a, Vector3 b, Vector3 vorn, float breit, Zufall z)
    {
        var quer = (b - a).normalized; var hoch = Vector3.Cross(vorn, quer).normalized; if (hoch.y < 0) hoch = -hoch;
        N.Push(Matrix4x4.TRS((a + b) / 2, Quaternion.LookRotation(Vector3.Cross(quer, hoch), hoch), Vector3.one));
        N.versatz = new(z.Z(0, 3), z.Z(0, 3)); N.Kasten(BRETT, new(0, -DICK / 2, 0), new(Vector3.Distance(a, b), DICK, breit)); N.versatz = default; N.Pop();
    }
    static void Stamm(Netz N, Vector3 a, Vector3 b, float r0, float r1, int ecken = 9)
    {
        if (grob) { N.Rohr(RINDE, a, b, r0, r1, KANTEN, true); return; }
        var d = (b - a).normalized; N.Rohr(RINDE, a, b, r0, r1, ecken); N.Rohr(SCHNITT, a - d * .012f, a, r0 * .99f, -1, ecken, true); N.Rohr(SCHNITT, b, b + d * .012f, r1 * .99f, -1, ecken, true);
    }
    /// Bretterbelag quer zur Fahrt von s0 bis s1, je Seite halb Meter breit. In der Querrichtung biegt er sich mit dem Boden
    static void Belag(Netz N, Strecke T, float s0, float s1, float links, float rechts, int stuecke, Zufall z, float rand = 99)
    {
        float breit = grob ? GROB * BREIT + (GROB - 1) * FUGE : BREIT;
        for (float s = s0 + breit / 2; s < s1; s += breit + FUGE) for (int k = 0; k < stuecke; k++)
        {
            float qa = Mathf.Lerp(links, rechts, k / (float)stuecke), qb = Mathf.Lerp(links, rechts, (k + 1f) / stuecke); if (k == 0) qa -= z.Z(0, .07f); if (k == stuecke - 1) qb += z.Z(0, .07f);
            Vector3 a = Eben(T, s, qa, rand), b = Eben(T, s, qb, rand), m = Boden(T, s, (qa + qb) / 2); float mehr = Mathf.Max(0, m.y - (a.y + b.y) / 2) + LIEGT + z.Z(0, .006f); a.y += mehr; b.y += mehr;
            Brett(N, a, b, (Boden(T, s + .15f, (qa + qb) / 2) - Boden(T, s - .15f, (qa + qb) / 2)).normalized, breit, z);
        }
    }
    /// Balken an einer Kante des Belags entlang, alle zwei Meter ein Pfosten in den Grund
    static void Kante(Netz N, Strecke T, float s0, float s1, float q, Zufall z, float rand = 99)
    {
        const float r = .075f; for (float s = s0; s < s1 - .1f; s += 1) { Vector3 a = Eben(T, s, q, rand), b = Eben(T, Mathf.Min(s + 1.05f, s1), q, rand); a.y += .01f; b.y += .01f; N.Rohr(BALKEN, a, b, r, -1, Ecken(8), true); }
        for (float s = s0 + .3f; s < s1; s += 2) { var p = Boden(T, s, q + Mathf.Sign(q) * .12f); N.Rohr(BALKEN, p + Vector3.down * .5f, new Vector3(p.x, Mathf.Max(p.y, Eben(T, s, q, rand).y) + z.Z(.10f, .18f), p.z), .055f, .05f, Ecken(7), true); }
        // Bretterschürze, wo das Holz frei über der Erde steht
        float schritt = grob ? GROB * .21f : .21f;
        for (float s = s0 + schritt / 2; s < s1 && rand < 90; s += schritt)
        {
            var u = Boden(T, s, q); float deck = Eben(T, s, q, rand).y; if (deck - u.y < .07f) continue; T.Ort(s, 0, out float yaw); N.Push(new Vector3(u.x, 0, u.z), yaw * Mathf.Rad2Deg);
            N.versatz = new(z.Z(0, 3), z.Z(0, 3)); N.Kasten(BRETT, new(0, (deck + u.y) / 2 - .14f, 0), new(.035f, deck - u.y + .24f, schritt - .02f)); N.versatz = default; N.Pop();
        }
    }

    // ---------- Auf den Linien ----------
    static void Absprung(Netz N, Strecke T, Linie l, Hindernis f, Zufall z)
    {
        float halb = l.Breite + UEBER, von = f.s + Mathf.Min(1, f.rampe * .15f), bis = f.s + f.rampe + .22f; Belag(N, T, von, bis - .12f, -halb, halb, l.Breite > 2.5f ? 2 : 1, z, l.Breite - .25f);
        foreach (int q in new[] { -1, 1 }) Kante(N, T, von, bis - .15f, q * (halb + .10f), z, l.Breite - .25f);
        // Querbalken an der Kante: Sie soll man früh sehen
        Vector3 a = Eben(T, f.s + f.rampe, -halb - .15f, l.Breite - .25f), b = Eben(T, f.s + f.rampe, halb + .15f, l.Breite - .25f); T.Ort(f.s, 0, out float yaw); var vorn = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * .20f; float y = Mathf.Max(a.y, b.y) - .07f; a.y = b.y = y; Stamm(N, a + vorn, b + vorn, .085f, .08f);
    }
    /// Knüppeldamm: dünne Stämme dicht an dicht quer über den nassen Boden
    static void Knueppel(Netz N, Strecke T, Linie l, Hindernis f, Zufall z)
    {
        float halb = l.Breite + .25f; for (float s = f.s + .5f; s < f.ende - .4f;)
        {
            float r = z.Z(.075f, .105f), schraeg = z.Z(-.05f, .05f); Vector3 a = Boden(T, s - schraeg, -halb - z.Z(0, .28f)), b = Boden(T, s + schraeg, halb + z.Z(0, .28f)), m = Boden(T, s, 0); float rand = z.Z(-.012f, .014f) + LIEGT;
            // In der Mitte auf Höhe der Spur, außen läuft der Stamm gerade weiter
            float steig = Mathf.Clamp((b.y - a.y) / (2 * halb), -.4f, .4f); foreach (float q in new[] { -.8f, -.4f, .4f, .8f }) rand = Mathf.Max(rand, Mathf.Min(.10f, Boden(T, s, q * halb).y - m.y - steig * q * halb + .02f)); a.y = m.y - steig * halb + rand - r; b.y = m.y + steig * halb + rand - r; Stamm(N, a, b, r, r * z.Z(.86f, 1), 8); s += r * 2 + z.Z(.004f, .022f);
        }
        foreach (int q in new[] { -1, 1 }) Kante(N, T, f.s + .4f, f.ende - .3f, q * (halb - .12f), z);
    }
    /// Holzwand außen in der Kurve: Bretter vom Rand der Spur bis auf den Kamm des Anliegers, dahinter Streben
    static void Wand(Netz N, Strecke T, Linie l, Hindernis f, Zufall z)
    {
        float aussen = -f.seite, innen = l.Breite * Rillenplan.WAND_AB, oben = l.Breite + Rillenplan.WAND_UEBER; Belag(N, T, f.s, f.ende, aussen > 0 ? innen : -oben, aussen > 0 ? oben : -innen, 4, z);
        for (float s = f.s; s < f.ende - .2f; s += 1) { Vector3 a = Boden(T, s, aussen * oben), b = Boden(T, Mathf.Min(s + 1.05f, f.ende), aussen * oben); a.y += .03f; b.y += .03f; N.Rohr(BALKEN, a, b, .08f, -1, Ecken(8), true); }
        for (float s = f.s + .5f; s < f.ende; s += 2.2f) { Vector3 a = Boden(T, s, aussen * oben), b = Boden(T, s, aussen * (oben + 1.6f)); N.Rohr(BALKEN, a + Vector3.down * .7f, a + Vector3.up * .22f, .07f, .06f, Ecken(8), true); N.Rohr(BALKEN, b + Vector3.down * .3f, a + Vector3.up * .05f, .055f, .05f, 7, true); }
    }
    /// Am tiefen Rand der Schrägfahrt liegt ein Stamm, der die Erde hält
    static void Randstamm(Netz N, Strecke T, Linie l, Hindernis f, Zufall z)
    {
        float q = -f.seite * (l.Breite + .28f), r = z.Z(.12f, .16f); for (float s = f.s + 1.2f; s + 1.5f < f.ende; s += 3.6f)
        {
            float bis = Mathf.Min(s + 3.5f, f.ende - .8f); Vector3 a = Boden(T, s, q), b = Boden(T, bis, q); a.y += r * .45f; b.y += r * .45f; Stamm(N, a, b, r, r * .9f, 12);
            foreach (float t in new[] { .2f, .8f }) { var p = Boden(T, Mathf.Lerp(s, bis, t), q + Mathf.Sign(q) * (r + .06f)); N.Rohr(BALKEN, p + Vector3.down * .4f, p + Vector3.up * (r + .16f), .045f, .04f, Ecken(7), true); }
        }
    }
    /// Umgestürzter Baum schräg über dem Trail, in der Mitte 3,9 m hoch: Man fährt darunter durch
    static void Torbaum(Transform e, Strecke T, string linie, int keim)
    {
        var l = Array.Find(T.linien, x => x.name == linie); if (l == null) return; var z = new Zufall(1300 + keim); float ab = l.ab * Strecke.DS, bis = l.bis * Strecke.DS;
        // Über der längsten Geraden im mittleren Teil, dort sieht man ihn kommen
        float s0 = (ab + bis) / 2, lang = 0, von = -1; for (int i = l.ab + 60; i < l.bis - 60; i++) { bool gerade = Mathf.Abs(T.pts[i].k) < 1e-4f; if (gerade && von < 0) von = i * Strecke.DS; if (!gerade && von >= 0) { if (i * Strecke.DS - von > lang) { lang = i * Strecke.DS - von; s0 = von + lang * .55f; } von = -1; } }
        var o = T.Ort(s0, 0, out float yaw); o.y = T.Sicht(o.x, o.z); var N = new Netz(); int q = z.Ja(.5f) ? 1 : -1; var quer = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)) * q; const float HOCH = 3.9f, STEIG = .42f; float H(float x) { var p = o + quer * x; return T.Sicht(p.x, p.z) - o.y; }
        float fuss = -4; while (fuss > -12 && HOCH + STEIG * fuss > H(fuss) + .1f) fuss -= .25f; Vector3 P(float x, float vor) => quer * x + Vector3.up * (HOCH + STEIG * x) + new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * vor;
        N.Rohr(RINDE, P(fuss - .6f, -.6f), P(0, 0), .24f, .20f, 12); N.Rohr(RINDE, P(0, 0), P(5.6f, .5f), .20f, .13f, 12); N.Rohr(SCHNITT, P(5.6f, .5f), P(5.62f, .5f), .128f, -1, 12, true);
        // Woran er lehnt: ein abgebrochener Stamm. Dazu Aststummel, nur nach oben und zur Seite
        var a = quer * 4.3f; a.y = H(4.3f); N.Rohr(RINDE, a + Vector3.down * .4f, a + Vector3.up * (HOCH + STEIG * 4.3f + .9f - a.y), .25f, .19f, 12, true);
        for (float x = fuss + 1.5f; x < 5.4f; x += z.Z(.5f, 1.1f)) { var p = P(x, 0); var d = (Vector3.up * z.Z(.4f, 1) + new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * z.Z(-1, 1) + quer * .4f).normalized; N.Rohr(RINDE, p, p + d * z.Z(.35f, 1.3f), .035f, .015f, 6, true); }
        Stell(N, e, "Torbaum " + linie, o, 0);
    }

    // ---------- Gipfel ----------
    /// Hölzerne Startrampe: hinten hinauf, oben eben, vorn hinunter auf die Große Runde. An den Seiten ein Geländer
    static void Startrampe(Netz N, Strecke T, Linie l, Hindernis f, Zufall z)
    {
        float halb = l.Breite + .55f; float rand = l.Breite - .25f; Belag(N, T, f.s + .6f, f.ende - .4f, -halb, halb, 2, z, rand);
        foreach (int q in new[] { -1, 1 })
        {
            float x = q * (halb + .10f); Kante(N, T, f.s + .6f, f.ende - .4f, x, z, rand);
            const float SCHRITT = 1.9f; float von = f.s + 4.2f, bis = f.s + Strecke.DECK_AB + .6f; Vector3? alt = null;
            for (float s = von; s <= bis + .01f; s += SCHRITT)
            {
                var fuss = Boden(T, s, x + q * .10f); float deck = Eben(T, s, x, rand).y; var kopf = new Vector3(fuss.x, deck + 1.02f, fuss.z); N.Rohr(BALKEN, fuss + Vector3.down * .6f, kopf + Vector3.up * .06f, .07f, .06f, Ecken(9), true);
                if (alt is { } v) { N.Rohr(BALKEN, v, kopf, .05f, -1, Ecken(8), true); N.Rohr(BALKEN, v + Vector3.down * .48f, kopf + Vector3.down * .48f, .042f, -1, Ecken(8), true); } alt = kopf;
            }
        }
    }
    /// Alles, was am Gipfel steht: Hütte und Holzstapel (Kulissenplan), Wegweiser, Bänke und eine Feuerstelle
    static void Gipfel(Transform e, Strecke T, Bewuchs plan)
    {
        foreach (var s in plan.stuecke)
        {
            var N = new Netz(); MotocrossWaldbau.Baue(N, s.was, s.nr, s.sockel); if (N.Ecken == 0) continue; var (ort, vorn, hoch) = Kulissenplan.Stand(T, s); var m = N.AlsMesh("Gipfel " + s.was, out var stoffe); m.RecalculateUVDistributionMetrics();
            MotocrossBau.Ding("Gipfel " + s.was, e, MotocrossBau.Lege(m), stoffe, ort).transform.localRotation = Quaternion.LookRotation(vorn, hoch);
        }
        Vector3 B(Vector2 p) => new(p.x, T.Sicht(p.x, p.y), p.y);
        // Wegweiser: je Abfahrt vom Gipfel ein Brett, das dorthin zeigt
        var w = B(Kulissenplan.WEGWEISER); var W = new Netz(); W.Rohr("waldbalken", new(0, -.7f, 0), new(0, 3.65f, 0), .10f, .085f, 12, true); float y = 3.35f; int k = 0;
        foreach (string name in new[] { "Große Runde", "Falllinie", "Schlange", "Kammflug", "Hexenwald", "Wurzelgasse" })
        {
            int nr = Array.FindIndex(T.linien, l => l.name == name); if (nr < 0) continue; var l = T.linien[nr]; var ziel = T.Ort(l.ab * Strecke.DS + (l.rund ? 70 : 45), 0, out _); float yaw = Mathf.Atan2(ziel.x - w.x, ziel.z - w.z) * Mathf.Rad2Deg;
            W.Push(new Vector3(0, y, 0), yaw - 90); MotocrossPark.Pfeil(W, nr); W.Pop(); y -= .39f; k++;
        }
        Stell(W, e, "Wegweiser Gipfel", w, 0);
        // Feuerstelle mit drei Bänken aus halben Stämmen
        var f = B(Kulissenplan.FEUER); var F = new Netz(); var z = new Zufall(77);
        for (int i = 0; i < 11; i++) { float a = i * 6.2832f / 11, r = z.Z(.13f, .19f); var p = new Vector3(Mathf.Cos(a) * .68f, 0, Mathf.Sin(a) * .68f); p.y = T.Sicht(f.x + p.x, f.z + p.z) - f.y; F.Push(p, z.Z(0, 90)); F.Kasten("sockelstein", new(0, r * .5f, 0), new(r * 2.1f, r * 1.7f, r * 1.8f), r * .45f); F.Pop(); }
        for (int i = 0; i < 4; i++) { float a = i * 1.57f + .5f; F.Rohr(RINDE, new(Mathf.Cos(a) * .48f, .05f, Mathf.Sin(a) * .48f), new(-Mathf.Cos(a) * .08f, .42f, -Mathf.Sin(a) * .08f), .05f, .035f, 7, true); }
        for (int i = 0; i < 3; i++)
        {
            float a = i * 2.05f + .4f; var m = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.1f; var q = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); float H(Vector3 p) => T.Sicht(f.x + p.x, f.z + p.z) - f.y; Vector3 l = m - q * 1.05f, r = m + q * 1.05f; float hoch = Mathf.Max(H(l), H(r)) + .42f; l.y = r.y = hoch - .15f; Stamm(F, l, r, .19f, .18f, 12);
            foreach (var p in new[] { m - q * .7f, m + q * .7f }) F.Rohr(RINDE, new(p.x, H(p) - .3f, p.z), new(p.x, hoch - .2f, p.z), .13f, -1, 9, true);
        }
        Stell(F, e, "Feuerstelle", f, 0);
    }
}
