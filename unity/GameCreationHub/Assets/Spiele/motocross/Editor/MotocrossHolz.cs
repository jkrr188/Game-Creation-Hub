using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basis.Hub.Editor;
using UnityEditor;
using UnityEngine;

/// Gezimmertes im Freeride-Park: Startrampe und Startplatz am Gipfel, Absprünge aus Brettern, Knüppeldämme, Holzwände außen in Kurven,
/// Randstämme an Schrägfahrten und Bäume, die über dem Trail hängen. Den Boden darunter rechnet Strecke.cs. Bretter liegen knapp darüber, das Rad rollt also sichtbar auf Holz
public static class MotocrossHolz
{
    const string BRETT = "rampenbretter", BALKEN = "rampenbalken", RINDE = "rampenstamm", SCHNITT = "hirnholz", DIELE = "rampendielen", STANGE = "gelaenderholz", SEIL = "rampenseil";
    /// Oberkante der Bretter über dem Boden · schmalstes und breitestes Brett · Dicke · Fuge (Meter)
    const float LIEGT = Relief.BRETTER, SCHMAL = .145f, BREIT = .195f, DICK = .045f, FUGE = .012f;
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
        Stoffe.Lit(DIELE, Dielen(), 1, Color.white, 0, 1, 1.1f, Ohne);
        Stoffe.Lit(STANGE, MotocrossOrt.Satz("rep:bretter_verwittert"), 1, new(1, .88f, .73f), 0, .4f, 1.4f, Ohne); // entrindet und vergraut
        Stoffe.Glatt(SEIL, "#a08c66", .15f);
        Stoffe.Lit(BALKEN, MotocrossOrt.Satz("rep:bretter_verwittert"), 2.2f, MotocrossOrt.BALKEN, 0, .35f, 1.4f, Ohne);
        Stoffe.Lit(RINDE, MotocrossNatur.Rinde(), 1, new(1.45f, 1.24f, 1.03f), 0, .5f, 1.3f, Ohne);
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
    /// Bild der Dielen, gemalt in MotocrossDielen.cs
    static Stoffe.Satz Dielen()
    {
        string z = MotocrossBau.Aus + "/Texturen/dielen_", id = RepertoireKatalog.Kennung("rep:bretter_verwittert"), q = $"{RepertoireKatalog.Ordner("rep:bretter_verwittert")}/{id}_";
        void Schreibe(string name, Color32[] p)
        {
            var t = new Texture2D(MotocrossDielen.B, MotocrossDielen.H, TextureFormat.RGBA32, false);
            t.SetPixels32(p);
            File.WriteAllBytes(z + name, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(z + name);
        }
        var holz = Stoffe.Pixel(q + "color.jpg", out int w, out int h);
        var (farbe, maske) = MotocrossDielen.Male(holz, w, h);
        Schreibe("farbe.png", farbe);
        Schreibe("maske.png", maske);
        var normal = Stoffe.Pixel(q + "normal.jpg", out w, out h);
        Schreibe("normal.png", MotocrossDielen.Normalen(normal, w, h));
        return new Stoffe.Satz { farbe = Stoffe.Tex(z + "farbe.png", max: 4096), normal = Stoffe.Tex(z + "normal.png", normal: true, max: 4096), maske = Stoffe.Tex(z + "maske.png", linear: true) };
    }
    /// Eine Diele entlang der Punkte (Oberkante), quer = deren Meter neben der Mitte, vorn = Fahrtrichtung. latte = Streifen im Bild, viele = so viele Dielen auf einmal
    static void Diele(Netz N, Vector3[] p, float[] quer, Vector3 vorn, float breit, int latte, int viele)
    {
        float u0 = latte / (float)MotocrossDielen.LATTEN, u1 = (latte + viele) / (float)MotocrossDielen.LATTEN, rand = (u1 - u0) * .015f / viele;
        u0 += rand;
        u1 -= rand;
        float V(int i) => .5f + quer[i] / MotocrossDielen.LANG;
        for (int i = 0; i + 1 < p.Length; i++)
        {
            Vector3 lang = (p[i + 1] - p[i]).normalized, hoch = Vector3.Cross(vorn, lang).normalized;
            if (hoch.y < 0) hoch = -hoch;
            Vector3 halb = vorn * (breit / 2), ab = hoch * DICK, a = p[i], b = p[i + 1];
            N.Flaeche(DIELE, a - halb, b - halb, b + halb, a + halb, hoch, new Rect(u0, V(i), u1 - u0, V(i + 1) - V(i)));
            float stirn = .05f / MotocrossDielen.LATTEN; // an den Seiten sieht man nur einen schmalen Streifen Holz
            N.Flaeche(DIELE, a + halb - ab, b + halb - ab, b + halb, a + halb, vorn, new Rect(u0 + stirn, V(i), stirn, V(i + 1) - V(i)));
            N.Flaeche(DIELE, a - halb - ab, b - halb - ab, b - halb, a - halb, -vorn, new Rect(u0 + stirn, V(i), stirn, V(i + 1) - V(i)));
            if (i == 0) N.Flaeche(SCHNITT, a - halb - ab, a - halb, a + halb, a + halb - ab, -lang);
            if (i + 2 == p.Length) N.Flaeche(SCHNITT, b - halb - ab, b - halb, b + halb, b + halb - ab, lang);
        }
    }
    /// Entrindete Stange: leicht krumm und ungleich dick, die Maserung läuft längs
    static void Stange(Netz N, Vector3 a, Vector3 b, float r, Zufall z)
    {
        int stuecke = grob ? 1 : 3, ecken = Ecken(9);
        var d = (b - a).normalized;
        var s = Vector3.Cross(d, Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up).normalized;
        var t = Vector3.Cross(d, s);
        var (von, bis) = MotocrossDielen.Brett((int)z.Z(0, 9));
        float lang = Vector3.Distance(a, b), v0 = z.Z(0, 1), dreh = z.Z(0, 6.28f);
        var alt = new int[ecken + 1];
        for (int k = 0; k <= stuecke; k++)
        {
            float teil = k / (float)stuecke, dick = r * z.Z(.93f, 1.07f);
            bool ende = k == 0 || k == stuecke;
            var m = Vector3.Lerp(a, b, teil) + (ende ? Vector3.zero : (s * z.Z(-1, 1) + t * z.Z(-1, 1)) * .012f);
            var neu = new int[ecken + 1];
            for (int i = 0; i <= ecken; i++)
            {
                float w = i * 6.2832f / ecken + dreh, rund = i / (float)ecken * 2;
                var nn = s * Mathf.Cos(w) + t * Mathf.Sin(w);
                neu[i] = N.Ecke(m + nn * dick, nn, new Vector2(Mathf.Lerp(von, bis, rund < 1 ? rund : 2 - rund), v0 + teil * lang));
            }
            if (k > 0) for (int i = 0; i < ecken; i++)
            {
                N.Dreieck(STANGE, alt[i], neu[i], alt[i + 1]);
                N.Dreieck(STANGE, alt[i + 1], neu[i], neu[i + 1]);
            }
            alt = neu;
        }
        N.Rohr(SCHNITT, a - d * .008f, a, r * .97f, -1, ecken, true);
        N.Rohr(SCHNITT, b, b + d * .008f, r * .97f, -1, ecken, true);
    }
    /// Seil um einen Pfosten, dort liegt die Stange an
    static void Bund(Netz N, Vector3 m, float r, Zufall z)
    {
        if (grob) return;
        for (int i = 0; i < 4; i++)
        {
            var o = m + Vector3.up * ((i - 1.5f) * .022f);
            N.Rohr(SEIL, o + new Vector3(z.Z(-.004f, .004f), -.010f, 0), o + new Vector3(0, .010f, 0), r + .014f, -1, 10, true);
        }
    }
    static void Stamm(Netz N, Vector3 a, Vector3 b, float r0, float r1, int ecken = 9)
    {
        if (grob) { N.Rohr(RINDE, a, b, r0, r1, KANTEN, true); return; }
        var d = (b - a).normalized; N.Rohr(RINDE, a, b, r0, r1, ecken); N.Rohr(SCHNITT, a - d * .012f, a, r0 * .99f, -1, ecken, true); N.Rohr(SCHNITT, b, b + d * .012f, r1 * .99f, -1, ecken, true);
    }
    /// Bretterbelag quer zur Fahrt von s0 bis s1. Gerade Bretter von bis zu 4,5 m, die Stöße liegen versetzt auf den Balken darunter.
    /// gebogen > 0: Die Bretter folgen dem Boden in so vielen Stücken (Holzwand)
    static void Belag(Netz N, Strecke T, float s0, float s1, float links, float rechts, Zufall z, float rand = 99, int gebogen = 0)
    {
        int letzte = -1, stossAlt = 9;
        for (float s = s0; s < s1 - .06f;)
        {
            int viele = grob ? GROB : 1, latte;
            float breit = grob ? GROB * (SCHMAL + BREIT) / 2 + (GROB - 1) * FUGE : z.Z(SCHMAL, BREIT);
            do latte = (int)z.Z(0, MotocrossDielen.LATTEN - viele + .99f); while (latte == letzte);
            letzte = latte;
            float mitte = s + breit / 2;
            s += breit + FUGE;
            float qa = links - z.Z(0, .07f), qb = rechts + z.Z(0, .07f);
            var vorn = (Boden(T, mitte + .15f, 0) - Boden(T, mitte - .15f, 0)).normalized;
            if (gebogen > 0)
            {
                var q = new float[gebogen + 1];
                var p = new Vector3[gebogen + 1];
                float hoch = LIEGT + z.Z(0, .005f);
                for (int i = 0; i <= gebogen; i++) { q[i] = Mathf.Lerp(qa, qb, i / (float)gebogen); p[i] = Boden(T, mitte, q[i]) + Vector3.up * hoch; }
                Diele(N, p, q, vorn, breit, latte, viele);
                continue;
            }
            // Schmale Rampen haben meist durchgehende Bretter, breite immer einen Stoß, nie zweimal hintereinander an derselben Stelle
            int stoss = 9, weit = rechts - links > 6 ? 2 : 1;
            if (!grob && (rechts - links > 5 || z.Ja(.35f))) do stoss = (int)z.Z(0, weit * 2 + .99f) - weit; while (stoss == stossAlt);
            stossAlt = stoss;
            void Lege(float von, float bis)
            {
                Vector3 a = Eben(T, mitte, von, rand), b = Eben(T, mitte, bis, rand);
                float mehr = 0;
                foreach (float t in new[] { .2f, .4f, .6f, .8f }) mehr = Mathf.Max(mehr, Eben(T, mitte, Mathf.Lerp(von, bis, t), rand).y - Mathf.Lerp(a.y, b.y, t));
                var hoch = Vector3.up * (mehr + LIEGT + z.Z(0, .006f));
                Diele(N, new[] { a + hoch, b + hoch }, new[] { von, bis }, vorn, breit, latte, viele);
            }
            if (stoss == 9) Lege(qa, qb);
            else
            {
                Lege(qa, stoss - .004f);
                latte = (latte + 3) % MotocrossDielen.LATTEN;
                Lege(stoss + .004f, qb);
            }
        }
    }
    /// Balken an einer Kante des Belags entlang, alle zwei Meter ein Pfosten in den Grund
    static void Kante(Netz N, Strecke T, float s0, float s1, float q, Zufall z, float rand = 99)
    {
        const float r = .075f; for (float s = s0; s < s1 - .1f; s += 1) { Vector3 a = Eben(T, s, q, rand), b = Eben(T, Mathf.Min(s + 1.05f, s1), q, rand); a.y += .01f; b.y += .01f; Stange(N, a, b, r, z); }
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
        float halb = l.Breite + UEBER, von = f.s + Mathf.Min(1, f.rampe * .15f), bis = f.s + f.rampe + .22f; Belag(N, T, von, bis - .12f, -halb, halb, z, l.Breite - .25f);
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
        float aussen = -f.seite, innen = l.Breite * Rillenplan.WAND_AB, oben = l.Breite + Rillenplan.WAND_UEBER; Belag(N, T, f.s, f.ende, aussen > 0 ? innen : -oben, aussen > 0 ? oben : -innen, z, 99, grob ? 2 : 5);
        for (float s = f.s; s < f.ende - .2f; s += 1) { Vector3 a = Boden(T, s, aussen * oben), b = Boden(T, Mathf.Min(s + 1.05f, f.ende), aussen * oben); a.y += .03f; b.y += .03f; Stange(N, a, b, .08f, z); }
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
        float halb = l.Breite + .55f; float rand = l.Breite - .25f; Belag(N, T, f.s + .6f, f.ende - .4f, -halb, halb, z, rand);
        foreach (int q in new[] { -1, 1 })
        {
            float x = q * (halb + .10f); Kante(N, T, f.s + .6f, f.ende - .4f, x, z, rand);
            const float SCHRITT = 1.9f; float von = f.s + 4.2f, bis = f.s + Strecke.DECK_AB + .6f; Vector3? alt = null;
            for (float s = von; s <= bis + .01f; s += SCHRITT)
            {
                var fuss = Boden(T, s, x + q * .10f); float deck = Eben(T, s, x, rand).y; var kopf = new Vector3(fuss.x, deck + 1.02f, fuss.z); Stamm(N, fuss + Vector3.down * .6f, kopf + Vector3.up * .10f, .082f, .074f, 11);
                foreach (float tief in new[] { 0, .48f })
                {   // Die Stangen liegen innen am Pfosten an, stehen etwas über und sind festgebunden
                    var innen = new Vector3(fuss.x - Boden(T, s, 0).x, 0, fuss.z - Boden(T, s, 0).z).normalized * -.085f;
                    if (alt is { } v)
                    {
                        var ueber = (kopf - v).normalized * z.Z(.10f, .22f);
                        float hoch = z.Z(-.015f, .015f);
                        Stange(N, v + innen + Vector3.down * tief - ueber, kopf + innen + Vector3.down * (tief + hoch) + ueber, tief > 0 ? .043f : .052f, z);
                    }
                    Bund(N, kopf + Vector3.down * tief + innen * .45f, .10f, z);
                }
                alt = kopf;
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
        var start = T.Ort(T.Start, 0, out _);
        float sicht = Mathf.Atan2(w.x - start.x, w.z - start.z) * Mathf.Rad2Deg; // so schaut man vom Start aus auf den Wegweiser
        foreach (string name in Kulissenplan.ABFAHRTEN)
        {
            int nr = Array.FindIndex(T.linien, l => l.name == name); if (nr < 0) continue; var l = T.linien[nr]; var ziel = T.Ort(l.ab * Strecke.DS + (l.rund ? 70 : 45), 0, out _); float yaw = Mathf.Atan2(ziel.x - w.x, ziel.z - w.z) * Mathf.Rad2Deg;
            // Ein Brett, das genau vom Start weg zeigt, sähe man nur von der Kante: mindestens 40° gedreht
            float schief = Mathf.DeltaAngle(sicht, yaw), mind = Mathf.Clamp(Mathf.Abs(schief), 40, 140) * (schief < 0 ? -1 : 1);
            yaw = sicht + mind;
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
