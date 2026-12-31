using System;
using System.Collections.Generic;
using UnityEngine;

/// Form eines Baums nur für seinen Schatten: jeder Zweigbüschel ein unregelmäßiges Dreieck, dazu ein dreikantiger Stamm. Dazwischen fällt Licht durch, der Schatten wird gefiedert.
/// Früher waren es übereinander hängende geschlossene Röcke. Bei 15 Grad Sonne ist ein Schatten viermal so lang wie hoch, da sah man jede Rockkante als meterlangen schwarzen Keil.
/// Kein ausgeschnittenes Bild: Die Schattenkarte muss dafür keinen einzigen Zweig nachschlagen. Reine Rechnung, Editor/MotocrossNatur.cs macht daraus Netze
public static class Schattennetz
{
    const float ENG = .86f;   // die Ecken der Zweigbilder sind durchsichtig, der sichtbare Baum ist schmaler
    const float HOEHE = 1.7f; // Büschel trennen sich eher in der Höhe als in der Breite: Die tiefe Sonne zieht jeden Höhenunterschied in die Länge

    /// punkte = Ecken der Zweige (Fuß auf 0, Y oben) · zahl = Dreiecke für die Zweige · fuelle = wie weit ein Dreieck über seinen Büschel reicht · kern = Dicke des dunklen Inneren (0 = lichte Kiefer, .6 = dichte Fichte) · stamm = Halbmesser am Fuß
    public static (Vector3[] ecken, int[] drei) Rechne(IReadOnlyList<Vector3> punkte, int zahl, float fuelle, float kern, float stamm)
    {
        var v = new List<Vector3>(); var d = new List<int>(); float hoch = 0; foreach (var p in punkte) hoch = Mathf.Max(hoch, p.y); if (hoch <= 0) return (v.ToArray(), d.ToArray());
        uint z = 2463534242; float Z() { z ^= z << 13; z ^= z >> 17; z ^= z << 5; return (z & 0xffffff) / 16777216f; }
        // Büschel: Punkte der Zweige um gut verteilte Mitten sammeln (erst die jeweils fernste Stelle, dann achtmal nachrücken)
        int n = punkte.Count; zahl = Mathf.Min(zahl, Mathf.Max(1, n / 3)); var mitte = new Vector3[zahl]; var wem = new int[n]; var weg = new float[n]; for (int i = 0; i < n; i++) weg[i] = 1e9f; int naechster = 0;
        static float Weit(Vector3 a, Vector3 b) { float x = a.x - b.x, y = (a.y - b.y) * HOEHE, w = a.z - b.z; return x * x + y * y + w * w; }
        for (int k = 0; k < zahl; k++) { mitte[k] = punkte[naechster]; float fern = -1; for (int i = 0; i < n; i++) { weg[i] = Mathf.Min(weg[i], Weit(punkte[i], mitte[k])); float w = weg[i] * (.4f + .6f * Z()); if (w > fern) { fern = w; naechster = i; } } }
        for (int lauf = 0; lauf < 8; lauf++)
        {
            for (int i = 0; i < n; i++) { float nah = 1e9f; for (int k = 0; k < zahl; k++) { float w = Weit(punkte[i], mitte[k]); if (w < nah) { nah = w; wem[i] = k; } } }
            var summe = new Vector3[zahl]; var je = new int[zahl]; for (int i = 0; i < n; i++) { summe[wem[i]] += punkte[i]; je[wem[i]]++; } for (int k = 0; k < zahl; k++) if (je[k] > 0) mitte[k] = summe[k] * (1f / je[k]);
        }
        float krone = hoch * .9f; for (int k = 0; k < zahl; k++)
        {
            // Hauptrichtungen des Büschels: die längste und die zweitlängste spannen das Dreieck auf, die Spitze zeigt vom Stamm weg
            float xx = 0, yy = 0, zz = 0, xy = 0, xz = 0, yz = 0; int m = 0; for (int i = 0; i < n; i++) if (wem[i] == k) { var q = punkte[i] - mitte[k]; xx += q.x * q.x; yy += q.y * q.y; zz += q.z * q.z; xy += q.x * q.y; xz += q.x * q.z; yz += q.y * q.z; m++; } if (m < 2) continue;
            Vector3 Mal(Vector3 a) => new(xx * a.x + xy * a.y + xz * a.z, xy * a.x + yy * a.y + yz * a.z, xz * a.x + yz * a.y + zz * a.z); static float Punkt(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z; static float Lang(Vector3 a) => Mathf.Sqrt(Punkt(a, a));
            Vector3 Achse(Vector3 a, Vector3 ohne) { for (int r = 0; r < 14; r++) { a -= ohne * Punkt(a, ohne); float l = Lang(a); if (l < 1e-9f) return new Vector3(0, 0, 0); a = Mal(a * (1 / l)); } a -= ohne * Punkt(a, ohne); float e = Lang(a); return e < 1e-9f ? new Vector3(0, 0, 0) : a * (1 / e); }
            var laengs = Achse(new Vector3(.61f, .37f, .53f), new Vector3(0, 0, 0)); var quer = Achse(new Vector3(-.43f, .77f, .21f), laengs); float s1 = Mathf.Sqrt(Punkt(laengs, Mal(laengs)) / m), s2 = Mathf.Max(.35f * s1, Mathf.Sqrt(Mathf.Max(0, Punkt(quer, Mal(quer)) / m)));
            if (laengs.x * mitte[k].x + laengs.z * mitte[k].z < 0) laengs = laengs * -1; float a1 = fuelle * s1, a2 = fuelle * s2; int ab = v.Count; var hier = new Vector3(mitte[k].x * ENG, mitte[k].y, mitte[k].z * ENG);
            v.Add(hier + laengs * (a1 * (1.4f + .6f * Z())) + quer * (a2 * (Z() - .5f))); v.Add(hier - laengs * (a1 * (.6f + .7f * Z())) + quer * (a2 * (1.0f + .6f * Z()))); v.Add(hier - laengs * (a1 * (.6f + .7f * Z())) - quer * (a2 * (1.0f + .6f * Z()))); d.Add(ab); d.Add(ab + 1); d.Add(ab + 2);
        }
        // Inneres der Krone: eine schmale unregelmäßige Säule, deren Rand die Zweige verdecken
        if (kern > 0)
        {
            int ringe = zahl > 300 ? 16 : zahl > 90 ? 6 : 4, seiten = zahl > 300 ? 7 : zahl > 90 ? 4 : 3; /* mit 6 × 4 war der Kern großer Fichten im Schatten ein Sägeblatt */ float unten = hoch; foreach (var p in punkte) unten = Mathf.Min(unten, p.y); unten = Mathf.Max(unten, hoch * .03f); int ab = v.Count;
            for (int j = 0; j <= ringe; j++)
            {
                float y = Mathf.Lerp(unten, hoch, j / (float)ringe), band = (hoch - unten) / ringe * .6f, sx = 0, sz = 0, sr = 0; int m = 0; foreach (var p in punkte) if (Mathf.Abs(p.y - y) < band) { sx += p.x; sz += p.z; sr += Mathf.Sqrt(p.x * p.x + p.z * p.z); m++; }
                if (m > 0) { sx /= m; sz /= m; sr /= m; } float r = j == ringe ? .02f : kern * sr * (j == 0 ? .6f : 1); for (int k = 0; k < seiten; k++) { float w = (k + .5f * (j % 2) + .4f * Z()) * 2 * Mathf.PI / seiten, g = r * (.7f + .6f * Z()); v.Add(new(sx * .5f + Mathf.Cos(w) * g, y + band * .5f * (Z() - .5f), sz * .5f + Mathf.Sin(w) * g)); }
            }
            for (int j = 0; j < ringe; j++) for (int k = 0; k < seiten; k++) { int a = ab + j * seiten + k, b = ab + j * seiten + (k + 1) % seiten; d.AddRange(new[] { a, a + seiten, b, b, a + seiten, b + seiten }); }
        }
        int s = v.Count; for (int k = 0; k < 3; k++) { float w = k * 2 * Mathf.PI / 3; var a = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)); v.Add(a * (stamm * .75f) - Vector3.up * .3f); v.Add(a * (stamm * .3f) + Vector3.up * krone); }
        for (int k = 0; k < 3; k++) { int a = s + k * 2, b = s + (k + 1) % 3 * 2; d.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
        return (v.ToArray(), d.ToArray());
    }

    // ---------- Stammfuß ----------
    /// Wurzeln am Stamm, gerechnet aus dem Stamm selbst (Holz der feinsten Stufe, Fuß bei 0): Oben steckt der Rand einen Zentimeter in der Rinde und hat dort dieselbe Stelle im Bild und dieselbe Normale wie sie,
    /// deshalb sieht man keine Naht. Er braucht das Material des Stamms. Früher nahm er ein eigenes, dunkleres Bild und die Dicke der gröbsten Stufe, die unten schon ausläuft: Um den Stamm stand ein Blumentopf.
    /// Leer, wenn der Stamm nicht rundherum zu finden ist
    public static (Vector3[] ecken, Vector3[] normalen, Vector2[] uv, int[] drei) Wurzeln(Vector3[] p, Vector3[] n, Vector2[] u, int[] d, bool fein)
    {
        const float TAU = 2 * Mathf.PI, STECKT = .012f, TIEF = -.40f; var nah = new List<int>(); for (int i = 0; i < d.Length; i += 3) if (Mathf.Min(p[d[i]].y, Mathf.Min(p[d[i + 1]].y, p[d[i + 2]].y)) < 1.8f) nah.Add(i);
        // Äußerster Treffer eines waagerechten Strahls von der Achse. Äste zählen nicht: Ihre Rinde schaut zur Seite
        bool Stamm(float w, float y, float weit, out float r, out Vector3 nn, out Vector2 uu)
        {
            float cx = Mathf.Cos(w), cz = Mathf.Sin(w); r = 0; nn = default; uu = default; foreach (int i in nah)
            {
                // In der Ebene quer zum Strahl: s = seitlich, h = Höhe. Der Strahl ist dort der Nullpunkt
                Vector3 a = p[d[i]], b = p[d[i + 1]], c = p[d[i + 2]]; float sa = a.z * cx - a.x * cz, sb = b.z * cx - b.x * cz, sc = c.z * cx - c.x * cz, ha = a.y - y, hb = b.y - y, hc = c.y - y;
                float ga = sb * hc - sc * hb, gb = sc * ha - sa * hc, gc = sa * hb - sb * ha, g = ga + gb + gc; if (Mathf.Abs(g) < 1e-12f) continue; ga /= g; gb /= g; gc /= g; if (ga < -1e-4f || gb < -1e-4f || gc < -1e-4f) continue;
                float l = (a.x * ga + b.x * gb + c.x * gc) * cx + (a.z * ga + b.z * gb + c.z * gc) * cz; if (l <= r || l > weit) continue; var q = (n[d[i]] * ga + n[d[i + 1]] * gb + n[d[i + 2]] * gc).normalized; if (q.x * cx + q.z * cz < .6f) continue;
                r = l; nn = q; uu = u[d[i]] * ga + u[d[i + 1]] * gb + u[d[i + 2]] * gc;
            }
            return r > 0;
        }
        var leer = (new Vector3[0], new Vector3[0], new Vector2[0], new int[0]); var dicken = new List<float>(); for (int i = 0; i < 24; i++) if (Stamm(i * TAU / 24, 1, .8f, out float x, out _, out _)) dicken.Add(x); if (dicken.Count < 20) return leer;
        dicken.Sort(); float dick = dicken[12], weg = dick * 4, hoch = .22f + 3.2f * dick; static float Wurf(int i, int s) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + s * 78.233f) * 43758.547f, 1);
        // Jede Wurzel liegt, wo der Stamm unten ohnehin am weitesten vorsteht
        int wurzeln = dick > .14f ? 6 : 5, je = fein ? 4 : 2, spalten = wurzeln * je; float feld = TAU / wurzeln; var mitte = new float[wurzeln];
        for (int i = 0; i < wurzeln; i++) { float best = 0; mitte[i] = i * feld; for (int q = -3; q <= 3; q++) { float w = (i + .07f * q) * feld; if (Stamm(w, .08f, weg, out float x, out _, out _) && x + dick * .12f * Wurf(i * 9 + q, 1) is var wert && wert > best) { best = wert; mitte[i] = w; } } }
        // Bogen je Reihe: 0 = senkrecht am Stamm, 1 = flach am Boden, danach taucht die Wurzel ab. Am Hang schaut talwärts etwas davon heraus
        var bogen = fein ? new[] { 0, .16f, .34f, .54f, .75f, 1, 1.15f } : new[] { 0, .28f, .62f, 1, 1.15f }; int breite = spalten + 1; var v = new Vector3[bogen.Length * breite]; var vn = new Vector3[v.Length]; var vu = new Vector2[v.Length];
        for (int k = 0; k <= spalten; k++)
        {
            int i = k / je % wurzeln, art = k % je; bool tal = art == je - 1; float seite = fein && !tal ? art - 1 : 0, runde = k / je / wurzeln * TAU, grat = mitte[i] + runde, w0 = grat + seite * feld * .24f; if (tal) w0 = (grat + (i + 1 < wurzeln ? mitte[i + 1] + runde : mitte[0] + runde + TAU)) / 2;
            float oben = hoch * (tal ? .72f + .16f * Wurf(i, 2) : seite != 0 ? .86f + .14f * Wurf(k % spalten, 3) : 1 + .30f * Wurf(i, 4)), lang = dick * (tal ? .55f + .55f * Wurf(i, 5) : 2.4f + 2.7f * Wurf(i, 6)), dreh = feld * .22f * (Wurf(i, 7) - .5f);
            if (!Stamm(w0, oben, weg, out float r0, out var n0, out var u0) || !Stamm(w0, oben * .7f, weg, out _, out _, out var u1)) return leer; float jeMeter = (u0.y - u1.y) / (oben * .3f); if (k > 0) u0.x += Mathf.Round(vu[k - 1].x - u0.x); // über die Naht im Bild des Stamms hinweg
            float vor = r0; for (int j = 0; j < bogen.Length; j++)
            {
                float t = Mathf.Min(bogen[j], 1), aus = lang * Mathf.Pow(1 - Mathf.Cos(t * Mathf.PI / 2), 1.2f), y = Mathf.Lerp(.03f, oben, 1 - Mathf.Sin(t * Mathf.PI / 2)), w = w0; if (bogen[j] > 1) { aus = lang * 1.08f; y = TIEF; }
                if (!tal) { float halb = dick * Mathf.Lerp(.46f, .15f, t); if (seite != 0) { w = grat + seite * Mathf.Min(feld * .24f, halb / (dick + aus)); y -= halb * 1.1f * t; aus *= .95f; } w += dreh * t * t; } else y -= .10f * t;
                float r = r0 - STECKT; if (j > 0) { if (!Stamm(w, Mathf.Max(y, .02f), weg, out r, out _, out _)) r = r0; r += .004f + aus * (1 + .10f * (Wurf(k % spalten * 7 + j, 8) - .5f)); }
                int e = j * breite + k; v[e] = new(Mathf.Cos(w) * r, y, Mathf.Sin(w) * r); vn[e] = n0; vu[e] = j == 0 ? u0 : new(u0.x, vu[e - breite].y - jeMeter * (Mathf.Abs(y - v[e - breite].y) + Mathf.Max(0, r - vor))); vor = r;
            }
        }
        // Weiter unten verteilt sich das Bild nach der wirklichen Länge um den Fuß herum, sonst zöge es an den Flanken der Wurzeln Streifen
        for (int j = 1; j < bogen.Length; j++)
        {
            int ab = j * breite; var um = new float[breite]; float schub = 0; for (int k = 1; k < breite; k++) um[k] = um[k - 1] + (v[ab + k] - v[ab + k - 1]).magnitude; float ganz = vu[spalten].x - vu[0].x;
            for (int k = 0; k < breite; k++) { um[k] = vu[0].x + ganz * um[k] / um[spalten]; if (k < spalten) schub += (vu[k].x - um[k]) / spalten; } for (int k = 0; k < breite; k++) vu[ab + k].x = Mathf.Lerp(vu[k].x, um[k] + schub, bogen[j] * 1.4f);
        }
        var drei = new List<int>(); for (int j = 0; j + 1 < bogen.Length; j++) for (int k = 0; k < spalten; k++) { int a = j * breite + k, b = a + breite; drei.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
        // Weiche Normalen, die letzte Spalte liegt auf der ersten. Oben gehen sie in die des Stamms über
        var summe = new Vector3[v.Length]; int Eins(int e) => e % breite == spalten ? e - spalten : e; for (int i = 0; i < drei.Count; i += 3) { var f = Vector3.Cross(v[drei[i + 1]] - v[drei[i]], v[drei[i + 2]] - v[drei[i]]); for (int q = 0; q < 3; q++) summe[Eins(drei[i + q])] += f; }
        for (int e = 0; e < v.Length; e++) { float t = Mathf.Clamp01(bogen[e / breite] / .4f); vn[e] = (vn[e] * (1 - t) + summe[Eins(e)].normalized * t).normalized; }
        return (v, vn, vu, drei.ToArray());
    }
}

/// Wie ein Modell im Boden steht: rand = je Himmelsrichtung die Stelle, an der unten seine Schnittkante liegt (Meter, Größe 1), schau = Richtung in Grad, die talwärts gehört (unter 0 = gleich, wie herum).
/// Gemessen beim Bau an den Ecken der feinsten Stufe (Editor/MotocrossNatur.cs), gebraucht beim Aufstellen (Natur.cs)
[Serializable] public struct Standfuss { public Vector3[] rand; public float schau; }

public static class Standfest
{
    const int RUNDUM = 12, FEIN = 36; const float TAU = 2 * Mathf.PI;
    static Vector3 Hin(float w) => new(Mathf.Sin(w), 0, Mathf.Cos(w));
    static Vector3 Kreuz(Vector3 a, Vector3 b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
    /// Schnittkante eines Stamms: in jeder Richtung die äußerste Stelle seines Fußes. Die gescannten Fichten stehen auf einem Stück Waldboden, das selbst schräg liegt: schau = wohin es abfällt
    public static Standfuss Baum(IReadOnlyList<Vector3> holz)
    {
        float tiefste = 0; foreach (var q in holz) tiefste = Mathf.Min(tiefste, q.y); float bis = tiefste < -.3f ? -.3f : .35f; // Wurzeln enden rundum tief im Boden, da zählt nur ihr unterster Ring
        var fuss = new List<Vector3>(); foreach (var q in holz) if (q.y < bis && q.x * q.x + q.z * q.z < 6) fuss.Add(q); var rand = Rand(fuss, (q, weit) => q.x * q.x + q.z * q.z > .8f * weit * weit);
        float x = 0, z = 0, unten = 9, oben = -9, weiteste = 0; foreach (var q in rand) { float r = Mathf.Max(.01f, Mathf.Sqrt(q.x * q.x + q.z * q.z)); weiteste = Mathf.Max(weiteste, r); x -= q.x / r * q.y; z -= q.z / r * q.y; unten = Mathf.Min(unten, q.y); oben = Mathf.Max(oben, q.y); }
        return new Standfuss { rand = rand, schau = weiteste > .3f && oben - unten > .15f ? Mathf.Repeat(Mathf.Atan2(x, z) * Mathf.Rad2Deg, 360) : -1 };
    }
    /// Fels: Wo seine Unterseite anfängt, und welche Seite ins Tal schauen soll. hell = Helligkeit des Bildes je Ecke, 0…1 (darf fehlen).
    /// Jede der gescannten Formen hat eine oder zwei ebene, senkrechte Seiten, oft fast schwarz: Dort lag der Stein beim Scannen an, von vorn sieht er abgesägt aus
    public static Standfuss Fels(Vector3[] p, int[] d, float[] hell)
    {
        // Wie viel ebene, steile und dunkle Fläche in jede Richtung zeigt
        var schlecht = new float[FEIN]; double raum = 0, summe = 0, ganz = 0; for (int i = 0; i < d.Length; i += 3) { Vector3 a = p[d[i]], k = Kreuz(p[d[i + 1]] - a, p[d[i + 2]] - a); raum += a.x * k.x + a.y * k.y + a.z * k.z; if (hell != null) { float g = k.magnitude; ganz += g; summe += g * (hell[d[i]] + hell[d[i + 1]] + hell[d[i + 2]]) / 3; } }
        float mittel = ganz > 0 ? Mathf.Max(.02f, (float)(summe / ganz)) : 1, aussen = raum < 0 ? -1 : 1;
        for (int i = 0; i < d.Length; i += 3)
        {
            Vector3 a = p[d[i]], k = Kreuz(p[d[i + 1]] - a, p[d[i + 2]] - a) * aussen; float g = k.magnitude; if (g < 1e-9f) continue; float steil = Mathf.Clamp01((.75f - Mathf.Abs(k.y / g)) / .4f); if (steil <= 0) continue;
            float dunkel = hell == null ? .5f : Mathf.Clamp01(1.2f - (hell[d[i]] + hell[d[i + 1]] + hell[d[i + 2]]) / 3 / mittel);
            for (int w = 0; w < FEIN; w++) { var r = Hin(w * TAU / FEIN); float c = (k.x * r.x + k.z * r.z) / g; if (c > .6f) { c *= c; c *= c; schlecht[w] += g * steil * c * c * (.2f + 1.5f * dunkel); } } // hoch 8: Nur was fast genau dorthin zeigt, ergibt zusammen eine ebene Fläche
        }
        // Eine ebene Fläche stört mehr als dieselbe Fläche verteilt, deshalb zum Quadrat. Die schöne Seite liegt allem gegenüber
        float x = 0, z = 0; for (int w = 0; w < FEIN; w++) { var r = Hin(w * TAU / FEIN); x -= r.x * schlecht[w] * schlecht[w]; z -= r.z * schlecht[w] * schlecht[w]; }
        return new Standfuss { rand = Rand(p, (q, weit) => q.x * q.x + q.z * q.z > .55f * weit * weit), schau = Mathf.Repeat(Mathf.Atan2(x, z) * Mathf.Rad2Deg, 360) };
    }
    /// Je Richtung eine Ecke: die unterste von denen, die weit genug außen liegen
    static Vector3[] Rand(IReadOnlyList<Vector3> p, Func<Vector3, float, bool> gilt)
    {
        int Feld(Vector3 q) => (int)Mathf.Repeat(Mathf.Round(Mathf.Atan2(q.x, q.z) / TAU * RUNDUM), RUNDUM); var weit = new float[RUNDUM]; foreach (var q in p) { int f = Feld(q); weit[f] = Mathf.Max(weit[f], Mathf.Sqrt(q.x * q.x + q.z * q.z)); }
        var o = new List<Vector3>(); for (int f = 0; f < RUNDUM; f++) { float best = 1e9f; Vector3 e = default; foreach (var q in p) { if (q.y < best && Feld(q) == f && gilt(q, weit[f])) { best = q.y; e = q; } } if (best < 1e9f) o.Add(e); }
        return o.ToArray();
    }

    /// Wie herum ein Modell steht (Grad): schau zeigt talwärts, bei Felsen im Flachen zur Strecke. eigen = sein zufälliger Winkel, davon bleibt ein Teil, sonst lägen alle gleich da
    public static float Drehung(Strecke T, float x, float z, float schau, float eigen, bool fels)
    {
        const float WEIT = 1.5f, FLACH = .06f; if (schau < 0) return eigen; float L(float a, float b) => T.lat[T.Zelle(a, b)]; var hin = new Vector3(T.Sicht(x - WEIT, z) - T.Sicht(x + WEIT, z), 0, T.Sicht(x, z - WEIT) - T.Sicht(x, z + WEIT)) * (1 / (2 * WEIT));
        if (fels) { var bahn = new Vector3(L(x - 2, z) - L(x + 2, z), 0, L(x, z - 2) - L(x, z + 2)); if (bahn.magnitude > .5f) hin += bahn * (.18f / bahn.magnitude); } if (hin.magnitude < FLACH) return eigen;
        return Mathf.Atan2(hin.x, hin.z) * Mathf.Rad2Deg - schau + (Mathf.Repeat(eigen, 360) / 180 - 1) * (fels ? 32 : 20);
    }
    /// Luft unter der Schnittkante in Metern, größte Stelle rundum (negativ = steckt überall im Boden). rechts, hoch, vor = Achsen des Modells in der Welt samt Größe
    public static float Luft(Strecke T, Vector3[] rand, Vector3 ort, Vector3 rechts, Vector3 hoch, Vector3 vor) { float luft = -9; foreach (var e in rand) { var q = ort + rechts * e.x + hoch * e.y + vor * e.z; luft = Mathf.Max(luft, q.y - T.Sicht(q.x, q.z)); } return luft; }
}
