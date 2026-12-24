using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// Begehbares Haus aus den Daten (haeuser[].innen): Mauern mit Dicke und Öffnungen, Böden, Decken, Tapeten, Treppe mit Podest und Geländer,
/// Fenster, Türen, Dach. Lokal: +Z = Straße, Ursprung = Oberkante Erdgeschoss-Boden in der Mitte. Kollider kommen als Liste dazu.
public class Innen
{
    public struct Klotz { public string name; public Vector3 mitte, groesse; public Quaternion dreh; }
    struct Loch { public string art; public float a, b, u, o; public float Mitte => (a + b) / 2; }
    class Mauer { public int etage; public bool quer, aussen; public float lage, von, bis, dicke; public string seite; public List<Loch> loecher; }

    /// Hülle (Fassade, Dach, Fenster) und Räume getrennt, damit die Straße nicht die Tapeten mitzeichnet
    public readonly Netz huelle = new(), raeume = new();
    public readonly List<Klotz> kloetze = new();
    public float Hoehe { get; private set; }

    /// Türen sind für Kollider seitlich 10 cm breiter als im Bild, sonst schließt das Wegenetz (Halbmesser 34 cm, Raster 10 cm) sie
    const float TUERLUFT = .1f, SOCKEL = .17f;
    readonly float H, HD, B, T;
    readonly int etagen;
    readonly List<Mauer> mauern;
    readonly JObject d;
    readonly Zufall z;
    readonly string fassade, rahmen;
    readonly bool kaputt;

    public Innen(JObject innen, int saat, bool krieg)
    {
        d = innen; z = new Zufall(saat); kaputt = krieg;
        H = (float)d["geschoss"]; HD = H - (float)d["decke"]; B = (float)d["breite"]; T = (float)d["tiefe"]; etagen = (int)d["etagen"];
        Hoehe = etagen * H; fassade = Fassadenstoff((string)d["fassade"]); rahmen = z.Aus("rahmen0", "rahmen1", "rahmen2");
        mauern = d["waende"].Select(w => new Mauer
        {
            etage = (int)w["etage"], quer = (string)w["achse"] == "x", aussen = (bool)w["aussen"], seite = (string)w["seite"],
            lage = (float)w["lage"], von = (float)w["von"], bis = (float)w["bis"], dicke = (float)w["dicke"],
            loecher = w["oeffnungen"].Select(o => new Loch
            {
                art = (string)o["art"], a = (float)o["bei"] - (float)o["breite"] / 2, b = (float)o["bei"] + (float)o["breite"] / 2, u = (float)o["unten"], o = (float)o["oben"],
            }).OrderBy(o => o.a).ToList(),
        }).ToList();
        Mauern(); Raeume(); Treppe(); Dach();
    }

    static string Fassadenstoff(string n) => n switch { "ziegel_rot" => "klinker", "ziegel_hell" => "klinker_hell", "holz_fassade" => "bretter", "betonstein" => "beton", _ => "fassade_" + n[(n.IndexOf('_') + 1)..] };

    /// Mauer-Raum: X läuft die Mauer entlang, +Z ist „vorn“ (Nord bei Quermauern, West bei Längsmauern)
    static Matrix4x4 In(Mauer m) => Matrix4x4.TRS(m.quer ? new Vector3(0, 0, m.lage) : new Vector3(m.lage, 0, 0), Quaternion.Euler(0, m.quer ? 0 : -90, 0), Vector3.one);

    /// Rechteckige Fläche mit Löchern in der Ebene z des Mauer-Raums; vorn = Blickrichtung +Z
    static void Tafel(Netz N, string mat, float x0, float x1, float y0, float y1, float zz, bool vorn, IEnumerable<Loch> loecher, float fuss)
    {
        void Stueck(float a, float b, float u, float o)
        {
            if (b - a < .002f || o - u < .002f) return;
            N.Flaeche(mat, new(a, u, zz), new(a, o, zz), new(b, o, zz), new(b, u, zz), vorn ? Vector3.forward : Vector3.back);
        }
        float x = x0;
        foreach (var l in loecher)
        {
            float a = Mathf.Max(x, l.a), b = Mathf.Min(x1, l.b); if (b <= a) continue;
            Stueck(x, a, y0, y1); Stueck(a, b, y0, fuss + l.u); Stueck(a, b, fuss + l.o, y1); x = b;
        }
        Stueck(x, x1, y0, y1);
    }

    // ---------- Mauern: Fassade, Laibungen, Kollider ----------
    void Mauern()
    {
        foreach (var m in mauern)
        {
            float y = m.etage * H, h = m.dicke / 2, unten = m.aussen && m.etage == 0 ? -SOCKEL : 0, oben = m.aussen ? H : HD;
            bool draussenVorn = m.seite is "vorn" or "links"; // links liegt bei −X, dort zeigt +Z der Mauer nach draußen
            var M = In(m);
            if (m.aussen)
            {
                float ueber = m.quer ? 0 : .3f; huelle.Push(M);
                Tafel(huelle, fassade, m.von - ueber, m.bis + ueber, y + unten, y + oben, draussenVorn ? h : -h, draussenVorn, m.loecher, y);
                if (m.etage == 0)
                {   // Betonsockel, an Türen unterbrochen
                    float p = m.von - ueber; void Sockel(float q) { if (q - p > .05f) huelle.Kasten("beton", new((p + q) / 2, .1f, (draussenVorn ? 1 : -1) * (h + .02f)), new(q - p, .54f, .04f), .01f); }
                    foreach (var l in m.loecher.Where(l => l.u < .3f)) { Sockel(l.a - .08f); p = l.b + .08f; } Sockel(m.bis + ueber);
                }
                else huelle.Kasten("fassade_weiss", new((m.von + m.bis) / 2, y - .11f, (draussenVorn ? 1 : -1) * (h + .03f)), new(m.bis - m.von + ueber * 2 + .06f, .16f, .08f), .012f);
                huelle.Pop();
            }
            foreach (var l in m.loecher)
            {
                var N = m.aussen ? huelle : raeume; N.Push(M);
                string laib = l.art is "tuer" or "haustuer" ? "in_lack_weiss" : "in_wand_weiss";
                float u = y + l.u, o = y + l.o;
                N.Flaeche(laib, new(l.a, u, -h), new(l.a, o, -h), new(l.a, o, h), new(l.a, u, h), Vector3.right); N.Flaeche(laib, new(l.b, u, -h), new(l.b, o, -h), new(l.b, o, h), new(l.b, u, h), Vector3.left);
                N.Flaeche(laib, new(l.a, o, -h), new(l.b, o, -h), new(l.b, o, h), new(l.a, o, h), Vector3.down); N.Flaeche(l.u < .2f ? "in_schwelle" : laib, new(l.a, u + .002f, -h), new(l.b, u + .002f, -h), new(l.b, u + .002f, h), new(l.a, u + .002f, h), Vector3.up);
                if (l.art == "fenster") Fenster(N, l, y, draussenVorn); else if (l.art != "durchgang") Tuer(N, l, y, h, l.art == "haustuer", draussenVorn);
                N.Pop();
            }
            // Kollider: volle Stücke zwischen den Öffnungen, Brüstung und Sturz
            void Block(float a, float b, float yu, float yo)
            {
                if (b - a < .02f || yo - yu < .02f) return;
                var q = Quaternion.Euler(0, m.quer ? 0 : -90, 0); kloetze.Add(new Klotz { name = m.aussen ? "Wand Ziegel" : "Wand Putz", mitte = M.MultiplyPoint3x4(new((a + b) / 2, (yu + yo) / 2, 0)), groesse = new(b - a, yo - yu, m.dicke), dreh = q });
            }
            float x = m.von;
            foreach (var l in m.loecher)
            {
                float luft = l.u < .2f ? TUERLUFT : 0, a = Mathf.Max(m.von, l.a - luft), b = Mathf.Min(m.bis, l.b + luft);
                Block(x, a, y + unten, y + oben); Block(a, b, y + l.o, y + oben); if (l.u >= .2f) Block(a, b, y + unten, y + l.u); else if (m.aussen && m.etage == 0) kloetze.Add(new Klotz { name = "Boden Schwelle", mitte = M.MultiplyPoint3x4(new((a + b) / 2, -SOCKEL / 2, 0)), groesse = new(b - a, SOCKEL, m.dicke), dreh = Quaternion.Euler(0, m.quer ? 0 : -90, 0) });
                x = b;
            }
            Block(x, m.bis, y + unten, y + oben);
        }
    }

    void Fenster(Netz N, Loch l, float y, bool vorn)
    {
        float s = vorn ? 1 : -1, w = l.b - l.a, u = y + l.u, h = l.o - l.u, zz = s * .02f; bool offen = l.u < .2f; // bodentief = offene Terrassentür
        void K(float x, float yy, float bw, float bh, float t = .07f) => N.Kasten(rahmen, new(x, yy, zz), new(bw, bh, t), .008f);
        K(l.Mitte, u + h - .035f, w, .07f); K(l.a + .035f, u + h / 2, .07f, h); K(l.b - .035f, u + h / 2, .07f, h);
        if (offen) return;
        K(l.Mitte, u + .035f, w, .07f); int fluegel = w > 1.1f ? 2 : 1; if (fluegel == 2) K(l.Mitte, u + h / 2, .09f, h);
        if (h > 1) K(l.Mitte, u + h * .68f, w, .045f, .05f);
        N.Kasten("fassade_weiss", new(l.Mitte, u - .03f, s * .19f), new(w + .16f, .05f, .16f), .01f); N.Kasten("in_lack_weiss", new(l.Mitte, u + .012f, -s * .13f), new(w + .1f, .03f, .2f), .008f);
        for (int i = 0; i < fluegel; i++)
        {
            float bw = w / fluegel, xm = l.a + bw * (i + .5f), a = xm - bw / 2 + .05f, b = xm + bw / 2 - .05f;
            if (kaputt && z.Ja(.55f))
            {   // Scherben im Rahmen
                for (int k = 0; k < 7; k++)
                {
                    bool boden = k < 4; float p = z.Z(a, b), g = z.Z(.05f, .14f), hoch = z.Z(.1f, .3f) * h * (boden ? 1 : .6f), y0 = boden ? u + .06f : u + h - .06f; var A = new Vector3(Mathf.Max(a, p - g), y0, zz); var C = new Vector3(Mathf.Min(b, p + g), y0, zz); var D = new Vector3(p, y0 + (boden ? hoch : -hoch), zz);
                    foreach (var nn in new[] { Vector3.forward, Vector3.back }) { int i0 = N.Ecke(A, nn), i1 = N.Ecke(C, nn), i2 = N.Ecke(D, nn); if (Vector3.Dot(Vector3.Cross(C - A, D - A), nn) >= 0) N.Dreieck("in_glas", i0, i1, i2); else N.Dreieck("in_glas", i0, i2, i1); }
                }
            }
            else N.Flaeche("in_glas", new(a, u + .05f, zz), new(a, u + h - .05f, zz), new(b, u + h - .05f, zz), new(b, u + .05f, zz), Vector3.forward * s);
        }
        // Vorhänge innen neben dem Fenster
        if (l.o - l.u < 1.1f) return; string stoff = z.Aus("in_stoff_beige", "in_stoff_grau", "in_stoff_rot", "in_stoff_gruen"); float zi = -s * .26f;
        N.Rohr("in_metall", new(l.a - .3f, y + l.o + .12f, zi), new(l.b + .3f, y + l.o + .12f, zi), .012f, -1, 8, true);
        foreach (var q in new[] { -1, 1 }) for (int k = 0; k < 7; k++)
        {
            float x0 = (q < 0 ? l.a - .28f : l.b - .06f) + k * .05f; Vector3 A = new(x0, y + .06f, zi + (k % 2) * .05f - .02f), C = new(x0 + .05f, y + .06f, zi + ((k + 1) % 2) * .05f - .02f); var hoch = Vector3.up * (l.o + .05f); var nn = Vector3.Cross(Vector3.up, C - A).normalized;
            N.Flaeche(stoff, A, A + hoch, C + hoch, C, nn); N.Flaeche(stoff, A, A + hoch, C + hoch, C, -nn);
        }
    }

    void Tuer(Netz N, Loch l, float y, float h, bool haus, bool vorn)
    {
        string holz = haus ? z.Aus("tuer_gruen", "tuer_rot", "holz") : "in_lack_weiss"; float w = l.b - l.a, o = y + l.o;
        foreach (var s in new[] { -1, 1 })
        {   // Zarge auf beiden Seiten der Mauer
            float zz = s * (h + .012f); N.Kasten(holz, new(l.a - .035f, (y + o) / 2, zz), new(.08f, l.o, .025f), .006f); N.Kasten(holz, new(l.b + .035f, (y + o) / 2, zz), new(.08f, l.o, .025f), .006f); N.Kasten(holz, new(l.Mitte, o + .035f, zz), new(w + .15f, .08f, .025f), .006f);
        }
        // Offener Flügel: steht im Raum, an der Wand; ohne Kollider, damit er niemandem den Weg versperrt
        float seite = haus ? (vorn ? -1 : 1) : z.Ja(.5f) ? 1 : -1, winkel = haus ? 98 : z.Z(84, 104);
        N.Push(Matrix4x4.TRS(new(l.a + .02f, y, seite * h), Quaternion.Euler(0, -seite * winkel, 0), Vector3.one));
        float b = w - .04f, hh = l.o - .03f; N.Kasten(holz, new(b / 2, hh / 2 + .01f, 0), new(b, hh, .04f), .005f);
        foreach (var s in new[] { -1, 1 })
        {
            foreach (var (yy, fh) in new[] { (hh * .27f, hh * .36f), (hh * .72f, hh * .40f) }) N.Kasten(holz, new(b / 2, yy, s * .022f), new(b - .22f, fh, .014f), .006f);
            N.Rohr("chrom", new(b - .07f, 1.02f, 0), new(b - .07f, 1.02f, s * .07f), .009f); N.Rohr("chrom", new(b - .07f, 1.02f, s * .07f), new(b - .19f, 1.02f, s * .07f), .009f, -1, 8, true);
        }
        N.Pop();
    }

    // ---------- Räume: Tapete, Boden, Decke, Fußleisten ----------
    void Raeume()
    {
        var N = raeume; var tr = d["treppe"]; float vorn = (float)tr["vorn"];
        foreach (var r in d["raeume"])
        {
            int e = (int)r["etage"]; float y = e * H, x0 = (float)r["x0"], x1 = (float)r["x1"], z0 = (float)r["z0"], z1 = (float)r["z1"]; string name = (string)r["name"]; bool treppe = name == "Treppenhaus", offen = (bool?)r["offen"] ?? false;
            string wand = "in_" + (string)r["wand"], boden = "in_" + (string)r["boden"]; float oben = treppe && e < etagen - 1 ? y + H : y + HD;
            N.versatz = new Vector2(z.Z(0, 9), 0);
            foreach (var (quer, lage, a, b, nn) in new[] { (true, z0, x0, x1, 1), (true, z1, x0, x1, -1), (false, x0, z0, z1, 1), (false, x1, z0, z1, -1) })
            {   // nn = Seite der Mauer, auf der das Zimmer liegt (in Weltachsen des Hauses)
                var m = mauern.FirstOrDefault(w => w.etage == e && w.quer == quer && Mathf.Abs(w.lage + nn * w.dicke / 2 - lage) < .02f && w.von < b - .05f && w.bis > a + .05f); if (m == null) continue;
                bool vorne = quer ? nn > 0 : nn < 0; float ebene = (vorne ? 1 : -1) * m.dicke / 2; N.Push(In(m));
                Tafel(N, wand, a, b, y, oben, ebene, vorne, m.loecher, y);
                if (!wand.Contains("fliesen"))
                {   // Fußleiste zwischen den Türen
                    float x = a; void Leiste(float p, float q) { if (q - p > .05f) N.Kasten("in_lack_weiss", new((p + q) / 2, y + .045f, ebene + (vorne ? .008f : -.008f)), new(q - p, .09f, .016f), .004f); }
                    foreach (var l in m.loecher.Where(l => l.u < .2f)) { if (l.b < a || l.a > b) continue; Leiste(x, l.a - .08f); x = l.b + .08f; } Leiste(x, b);
                }
                N.Pop();
            }
            N.versatz = default;
            if (!offen) N.Flaeche(boden, new(x0, y, z0), new(x0, y, z1), new(x1, y, z1), new(x1, y, z0), Vector3.up);
            if (!treppe || e == etagen - 1) N.Flaeche("in_decke", new(x0, y + HD, z0), new(x0, y + HD, z1), new(x1, y + HD, z1), new(x1, y + HD, z0), Vector3.down);
            else N.Flaeche("in_decke", new(x0, y + HD, vorn), new(x0, y + H, vorn), new(x1, y + H, vorn), new(x1, y + HD, vorn), Vector3.back); // Kante der Geschossdecke am Treppenloch
        }
        // Tragende Platten
        float bx = B / 2, tz = T / 2;
        kloetze.Add(new Klotz { name = "Boden", mitte = new(0, -.1f, 0), groesse = new(B, .2f, T), dreh = Quaternion.identity });
        float lx = (float)Treppenhaus["x0"], rx = (float)Treppenhaus["x1"];
        void Platte(float a, float b, float c, float e, float y) { if (b - a > .01f && e - c > .01f) kloetze.Add(new Klotz { name = "Decke Holz", mitte = new((a + b) / 2, y, (c + e) / 2), groesse = new(b - a, H - HD, e - c), dreh = Quaternion.identity }); }
        for (int e = 1; e < etagen; e++) { float y = e * H - (H - HD) / 2; Platte(-bx, lx, -tz, tz, y); Platte(rx, bx, -tz, tz, y); Platte(lx, rx, vorn, tz, y); }
        // Hoch genug, damit das Wegenetz das Dach als Hindernis nimmt und niemand darauf läuft
        kloetze.Add(new Klotz { name = "Dach Beton", mitte = new(0, Hoehe + .1f, 0), groesse = new(B, .2f + 2 * (H - HD), T), dreh = Quaternion.identity });
    }
    JToken Treppenhaus => d["raeume"].First(r => (string)r["name"] == "Treppenhaus");

    void Treppe()
    {
        var N = raeume; var t = d["treppe"]; float hs = (float)t["hoehe"], ts = (float)t["tiefe"], vorn = (float)t["vorn"], hinten = (float)t["hinten"], podest = (float)t["podest"]; int n = (int)t["stufen"];
        float a0 = (float)t["lauf1"]["x0"], a1 = (float)t["lauf1"]["x1"], b0 = (float)t["lauf2"]["x0"], b1 = (float)t["lauf2"]["x1"], x0 = Mathf.Min(a0, b0), x1 = Mathf.Max(a1, b1), halb = H / 2;
        for (int k = 0; k < n; k++)
        {
            float z1 = vorn - k * ts, z0 = k == n - 1 ? podest : z1 - ts, y = (k + 1) * halb / n; Stufe(a0, a1, z0, z1, y, k * halb / n, 1);
            float c0 = podest + k * ts, c1 = k == n - 1 ? vorn : c0 + ts, yy = halb + y; Stufe(b0, b1, c0, c1, yy, halb + k * halb / n, -1);
        }
        void Stufe(float l, float r, float za, float zb, float oben, float alt, int vor)
        {   // Trittstufe aus Holz mit Überstand, Setzstufe weiß, Wange darunter
            float m = (l + r) / 2, b = r - l; N.Kasten("in_dielen", new(m, oben - .018f, (za + zb) / 2 + vor * .012f), new(b, .036f, zb - za + .024f), .008f);
            float zf = vor > 0 ? zb : za; N.Flaeche("in_lack_weiss", new(l, alt, zf), new(l, oben - .03f, zf), new(r, oben - .03f, zf), new(r, alt, zf), Vector3.forward * vor);
            float tief = Mathf.Max(0, alt - .2f), hoch = Mathf.Max(0, oben - .2f), ua = vor > 0 ? hoch : tief, ub = vor > 0 ? tief : hoch; // Unterseite läuft schräg mit
            foreach (var (x, nn) in new[] { (l, Vector3.left), (r, Vector3.right) }) N.Flaeche("in_lack_weiss", new(x, ua, za), new(x, oben - .03f, za), new(x, oben - .03f, zb), new(x, ub, zb), nn);
            N.Flaeche("in_decke", new(l, ua, za), new(l, ub, zb), new(r, ub, zb), new(r, ua, za), new Vector3(0, -ts, -vor * (hoch - tief)).normalized);
        }
        N.Kasten("in_dielen", new((x0 + x1) / 2, halb - .1f, (podest + hinten) / 2), new(x1 - x0, .2f, podest - hinten), .006f);
        kloetze.Add(new Klotz { name = "Podest Holz", mitte = new((x0 + x1) / 2, halb - .1f, (podest + hinten) / 2), groesse = new(x1 - x0, .2f, podest - hinten), dreh = Quaternion.identity });
        // Rampen unter den Stufen: glatt laufen statt hoppeln
        void Rampe(float l, float r, Vector3 von, Vector3 bis) { var v = bis - von; var q = Quaternion.LookRotation(v); kloetze.Add(new Klotz { name = "Treppe Holz", mitte = (von + bis) / 2 - q * Vector3.up * .08f, groesse = new(r - l, .16f, v.magnitude + .04f), dreh = q }); }
        Rampe(a0, a1, new((a0 + a1) / 2, .02f, vorn), new((a0 + a1) / 2, halb, podest)); Rampe(b0, b1, new((b0 + b1) / 2, halb, podest), new((b0 + b1) / 2, H, vorn));
        // Geländer: innen an beiden Läufen, oben quer vor dem Loch über Lauf 1
        void Gelaender(Vector3 von, Vector3 bis)
        {
            int s = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(von, bis) / .14f)); N.Rohr("in_holz_dunkel", von + Vector3.up * .92f, bis + Vector3.up * .92f, .026f, -1, 10, true);
            for (int i = 0; i <= s; i++) { var p = Vector3.Lerp(von, bis, i / (float)s); bool pf = i == 0 || i == s; N.Rohr(pf ? "in_holz_dunkel" : "in_lack_weiss", p, p + Vector3.up * (pf ? 1.0f : .91f), pf ? .035f : .012f, -1, pf ? 8 : 6, pf); }
        }
        float ga = a0 < b0 ? a1 - .04f : a0 + .04f, gb = a0 < b0 ? b0 + .04f : b1 - .04f;
        Gelaender(new(ga, hs, vorn - .14f), new(ga, halb, podest)); Gelaender(new(gb, halb + hs, podest + .14f), new(gb, H, vorn));
        Gelaender(new(a0, H, vorn + .06f), new(a1, H, vorn + .06f)); kloetze.Add(new Klotz { name = "Gelaender Holz", mitte = new((a0 + a1) / 2, H + .5f, vorn + .05f), groesse = new(a1 - a0, 1, .08f), dreh = Quaternion.identity });
    }

    void Dach()
    {
        var N = huelle; float y = Hoehe, bx = B / 2, tz = T / 2; bool sattel = (string)d["dach"] == "sattel";
        if (!sattel)
        {   // Flachdach mit Attika und Blechkappe
            N.Flaeche("beton", new(-bx, y + .02f, -tz), new(-bx, y + .02f, tz), new(bx, y + .02f, tz), new(bx, y + .02f, -tz), Vector3.up);
            foreach (var s in new[] { -1, 1 }) { N.Kasten(fassade, new(0, y + .22f, s * (tz - .1f)), new(bx * 2, .45f, .2f)); N.Kasten(fassade, new(s * (bx - .1f), y + .22f, 0), new(.2f, .45f, tz * 2 - .4f)); N.Kasten("blech", new(0, y + .47f, s * (tz - .1f)), new(bx * 2 + .06f, .05f, .27f), .01f); N.Kasten("blech", new(s * (bx - .1f), y + .47f, 0), new(.27f, .05f, tz * 2 - .4f), .01f); }
            N.Kasten("blech", new(bx * .4f, y + .35f, -tz * .3f), new(1.1f, .7f, .9f), .03f); Hoehe += .5f; return;
        }
        float first = tz * .75f, vor = .4f; foreach (var s in new[] { -1, 1 })
        {   // First läuft quer zur Tiefe, Traufe vorn und hinten
            Vector3 A = new(-bx - vor, y - vor * .75f + .08f, s * (tz + vor)), C = new(bx + vor, A.y, A.z), D = new(bx + vor, y + first + .08f, 0), E = new(-bx - vor, y + first + .08f, 0); var nn = new Vector3(0, tz, s * first).normalized; float l = Vector3.Distance(A, E);
            int a = N.Ecke(A, nn, new(0, 0)), b = N.Ecke(C, nn, new(C.x - A.x, 0)), c = N.Ecke(D, nn, new(C.x - A.x, l)), e = N.Ecke(E, nn, new(0, l)); if (Vector3.Dot(Vector3.Cross(C - A, D - A), nn) >= 0) { N.Dreieck("dach", a, b, c); N.Dreieck("dach", a, c, e); } else { N.Dreieck("dach", a, c, b); N.Dreieck("dach", a, e, c); }
            var tief = Vector3.down * .1f; N.Flaeche("holz", A + tief, C + tief, D + tief, E + tief, -nn); N.Flaeche("holz", A, C, C + tief, A + tief, new(0, 0, s));
            foreach (var (p, q, x) in new[] { (A, E, -1), (C, D, 1) }) N.Flaeche("fassade_weiss", p, q, q + tief * 1.6f, p + tief * 1.6f, new(x, 0, 0));
            N.Rohr("blech", new(-bx - vor, A.y - .04f, s * (tz + vor + .07f)), new(bx + vor, A.y - .04f, s * (tz + vor + .07f)), .065f, -1, 8, true);
            N.Rohr("blech", new(s * (bx - .15f), -SOCKEL, tz + .07f), new(s * (bx - .15f), y - .3f, tz + .07f), .045f, -1, 8);
            // Giebeldreieck
            var g = new Vector3(s, 0, 0); int i0 = N.Ecke(new(s * bx, y, -tz), g), i1 = N.Ecke(new(s * bx, y, tz), g), i2 = N.Ecke(new(s * bx, y + first, 0), g); if (s < 0) N.Dreieck(fassade, i0, i1, i2); else N.Dreieck(fassade, i0, i2, i1);
        }
        N.Rohr("dach", new(-bx - vor, y + first + .08f, 0), new(bx + vor, y + first + .08f, 0), .11f, -1, 10, true);
        N.Kasten("klinker", new(bx * .45f, y + first + .1f, -tz * .25f), new(.65f, 1.7f, .55f), .01f); N.Kasten("beton", new(bx * .45f, y + first + .98f, -tz * .25f), new(.78f, .08f, .68f), .01f); Hoehe += first;
    }
}
