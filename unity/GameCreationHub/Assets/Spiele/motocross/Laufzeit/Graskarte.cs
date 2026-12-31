using System;
using System.Threading.Tasks;
using UnityEngine;

/// Wo welches Gras steht: reine Rechnung ohne Unity-Objekte, bei gleicher Strecke immer gleich. Editor/MotocrossGras.cs macht daraus zwei Bilder, die der Shader liest.
/// Alles richtet sich nach T.lat (Meter neben der Bahn), T.erde und dem Wald aus Bewuchs.cs, nichts hängt an einer bestimmten Strecke
public class Graskarte
{
    public enum Art { Kurz, Hoch, Trocken, Kraut, Farn, Bluete, Streu, Moos }
    public const int ARTEN = 8; public const float RASTER = .5f;

    // ---------- Stellschrauben ----------
    const float SAUM_AB = .10f, SAUM_VOLL = .8f, SAUM_BIS = 4.5f, SAUM_ENDE = 9; // Meter neben der Bahn: Hier steht das Gras hoch und dicht, weil niemand mäht
    const float STAUB_WEIT = 2.6f;   // Meter, nach denen der Staub auf den Halmen auf ein Drittel gefallen ist
    const float HINEIN = .9f;        // so weit greifen einzelne Büschel höchstens auf die Bahn
    const float PLATT_BIS = 1.5f;    // direkt daneben liegt das Gras: ausgefahren, überrollt, mit Lehm beworfen
    const float STEIL_AB = .75f, STEIL_BIS = 1.25f; // ab dieser Steigung hält sich kein Gras mehr

    public readonly int n; public readonly Color32[] a, b; public readonly byte[] c; // a = kurz, hoch, trocken, Kraut · b = Farn, Blüten, Staub, niedergedrückt · c = je zwei Bytes: Nadelstreu, Moos
    static float Weich(float von, float bis, float x) { float t = Mathf.Clamp01((x - von) / (bis - von)); return t * t * (3 - 2 * t); }

    /// offen(x, z) = Anteil Wiese am Boden 0…1, wie ihn das Gelände gemalt hat; null = aus T.erde geschätzt (Grube)
    public Graskarte(Strecke T, Bewuchs plan, Func<float, float, float> offen)
    {
        n = Mathf.RoundToInt(T.weit / RASTER); a = new Color32[n * n]; b = new Color32[n * n]; c = new byte[n * n * 2]; bool grube = T.vorlage.kern is Grubenkern, wald = T.vorlage.kern is Waldkern; var park = T.vorlage.kern as Parkkern;
        Parallel.For(0, n, j => { for (int i = 0; i < n; i++)
        {
            float x = T.x0 + (i + .5f) * RASTER, z = T.z0 + (j + .5f) * RASTER; int zelle = T.Zelle(x, z); float frei = T.lat[zelle] - T.W, erde = T.erde[zelle]; float mitte = Mittelgras(T, plan, x, z, zelle); if (frei < -HINEIN && mitte <= 0) continue;
            float N(float w, int s) => Bewuchs.Rausch(x * w, z * w, s);
            float fein = N(.42f, 61), mittel = N(.13f, 62), gross = N(.037f, 63), weitweg = N(.0125f, 64);
            float steil = Mathf.Max(Mathf.Abs(T.Sicht(x + 1, z) - T.Sicht(x - 1, z)), Mathf.Abs(T.Sicht(x, z + 1) - T.Sicht(x, z - 1))) / 2;
            float deckt = (1 - Weich(.30f, .85f, erde + (fein - .5f) * .7f)) * (1 - Weich(STEIL_AB, STEIL_BIS, steil + (fein - .5f) * .3f));
            // Zungen: Das Gras greift ungleich weit in die lose Erde und stellenweise bis auf die Bahn. Sonst läge zwischen Erde und Wiese eine Kante wie mit dem Lineal gezogen
            float schmal = T.frei && T.nah[zelle] >= 0 ? .85f / Bodenkachel.Enge(T, T.nah[zelle]) : 1, zunge = frei * schmal + (mittel - .5f) * 2.0f + (fein - .5f) * 1.5f, rand = Weich(-.30f, .85f, zunge) * (1 - Weich(3, 5, frei)) * (1 - Weich(STEIL_BIS, STEIL_BIS + .4f, steil));
            if (!grube) deckt = Mathf.Max(deckt, (.62f + .6f * (fein - .5f)) * rand);
            float baeume = plan.Wald(x, z), saum = Mathf.Max(rand, Weich(SAUM_AB, SAUM_VOLL, frei + (fein - .5f) * 1.2f)) * (1 - Weich(SAUM_BIS, SAUM_ENDE, frei + (mittel - .5f) * 5)), waldrand = Weich(.03f, .22f, baeume) * (1 - Weich(.45f, .85f, baeume));
            float blank = park != null ? park.Blank(x, z) : 0, wiese = offen == null ? 0 : Mathf.Clamp01(offen(x, z) * 1.15f), lager = plan.Betreten(x, z) ? 1 : 0; deckt *= 1 - Weich(.15f, .6f, blank); bool holz = plan.Verbaut(zelle); if (holz) deckt = 0; else if (park != null) deckt *= 1 - .9f * plan.Fahrspur(x, z);
            float hang = Weich(.22f, .5f, steil) * (1 - Weich(8, 14, frei)); // Absprungflanken und Rücken der Anlieger

            float kurz = grube ? 0 : (.30f + .70f * wiese) * (.55f + .75f * mittel) * (1 - (wald ? .35f : .55f) * Weich(.35f, .8f, baeume));
            // Parkwiese: überall dicht, dafür wenige echte Lücken von zwei bis vier Metern
            if (park != null) kurz = (.30f + .70f * wiese) * (.80f + .35f * mittel) * (1 - .72f * Weich(.74f, .84f, N(.23f, 71))) * (1 - .55f * Weich(.35f, .8f, baeume));
            float hoch = grube ? .10f * saum : Mathf.Max(Mathf.Max(saum * (.60f + .75f * fein), hang * (.45f + .8f * fein)), Weich(.50f, .64f, gross * .75f + mittel * .25f)) * (1 - .72f * Weich(.4f, .85f, baeume));
            float trocken = grube ? Mathf.Max(.9f * Weich(.52f, .68f, gross * .7f + mittel * .3f) * Weich(1, 4, frei), .45f * saum * Weich(.45f, .7f, mittel))
                : Mathf.Max(.95f * Weich(.53f, .66f, weitweg * .6f + gross * .25f + mittel * .15f), .60f * saum * Weich(.46f, .64f, mittel)) * (1 - .85f * Weich(.25f, .7f, baeume)) * (wald ? .35f : 1) * (.35f + 1.0f * fein); // immer gemischt, nie eine Fläche aus einem Guss
            if (grube) kurz = Mathf.Max(.62f * trocken, .30f * Weich(.44f, .66f, mittel * .6f + fein * .4f) * Weich(.42f, .58f, gross)) * Weich(.5f, 2, frei); // um die Büschel herum staubt kurzes Gras, sonst stehen sie wie einzeln gepflanzt
            float hoheWiese = plan.HoheWiese(x, z); hoch = Mathf.Max(hoch, .85f * hoheWiese * (.55f + .7f * fein)); trocken = Mathf.Max(trocken, .45f * hoheWiese * Weich(.40f, .62f, mittel));
            hoch *= 1 - .30f * Mathf.Clamp01(trocken);
            float kraut = grube ? 0 : Mathf.Max(Mathf.Max(waldrand * Weich(.44f, .60f, gross * .5f + mittel * .5f), .55f * saum * Weich(.55f, .68f, mittel)), .5f * Weich(.63f, .72f, gross)) * Weich(.8f, 2, frei) * (wald ? .7f : 1);
            float farn = grube ? 0 : Weich(.12f, .5f, baeume) * (.12f + .95f * Weich(.42f, .60f, gross * .55f + mittel * .45f)) * Weich(.7f, 1.8f, frei);
            float bluete = grube || wald ? 0 : wiese * .75f * Weich(.54f, .70f, N(.06f, 65)) * (1 - trocken) * Weich(1.5f, 4, frei);
            if (park != null && plan.Alm(x, z) is > 0 and var alm) { hoch = Mathf.Lerp(hoch, .22f + .5f * Weich(.46f, .62f, gross * .4f + fein * .6f), .75f * alm); trocken = Mathf.Max(trocken, alm * (.10f + .75f * Weich(.48f, .64f, mittel * .6f + fein * .4f))); bluete = Mathf.Max(bluete, .35f * alm * Weich(.52f, .62f, gross)); } // Alpengras: Horste statt Wiese
            if (lager > 0) { hoch *= .15f; trocken *= .2f; kraut = farn = 0; bluete *= .3f; }

            float staub = Mathf.Exp(-Mathf.Max(0, frei) / STAUB_WEIT) * (.65f + .7f * mittel), platt = Mathf.Max(.62f * (1 - Weich(.2f, PLATT_BIS, frei + (mittel - .5f) * 1.8f)), .75f * Weich(.60f, .72f, N(.22f, 66)) * (1 - Weich(3, 8, frei))); platt = Mathf.Max(platt, .8f * lager); if (grube) staub = Mathf.Max(staub, .55f);
            // Waldboden: Nadeln, Laub, Zapfen und Moospolster, wo Bäume stehen. Bis an den losen Rand der Bahn, nicht darauf
            if (!grube && baeume > .15f) { float moosig = holz ? 0 : Weich(1.2f, 3, frei + (fein - .5f) * 2), boden = Weich(.15f, .55f, baeume) * (1 - Weich(STEIL_AB, STEIL_BIS, steil)) * (1 - Weich(.15f, .6f, blank)) * (1 - .8f * lager); c[(j * n + i) * 2] = B(boden * (plan.AmTrail(x, z) && !holz ? Weich(.2f, 1.3f, frei + (fein - .5f) * 1.6f) : moosig) * (.60f + .8f * mittel)); c[(j * n + i) * 2 + 1] = B(boden * moosig * Weich(.40f, .60f, gross * .4f + fein * .35f + mittel * .25f)); }
            // Mitten auf selten befahrenen Wegen: kurze, staubige, platt gefahrene Büschel
            if (mitte > 0) { deckt = Mathf.Max(deckt, mitte * (.35f + .75f * fein)); kurz = Mathf.Max(kurz, .75f * mitte); platt = Mathf.Max(platt, .55f * mitte); if (frei < -.5f) { hoch *= .25f; kraut = farn = bluete = 0; } }
            if (deckt < .02f) continue;
            static byte B(float v) => (byte)(Mathf.Clamp01(v) * 255 + .5f);
            a[j * n + i] = new Color32(B(kurz * deckt), B(hoch * deckt), B(trocken * deckt), B(kraut * deckt)); b[j * n + i] = new Color32(B(farn * deckt), B(bluete * deckt), B(staub), B(platt));
        } });
    }
    /// Gras auf dem Weg selbst, 0…1: ein Streifen in der Mitte und ein breiterer Rand, streckenweise und nur auf Lines, die seltener gefahren werden. Nie auf Sprüngen, Holz und in engen Kurven
    static float Mittelgras(Strecke T, Bewuchs plan, float x, float z, int zelle)
    {
        int n = T.nah[zelle]; if (!T.frei || n < 0 || T.lat[zelle] > T.W) return 0;
        var linie = T.LinieBei(n); if (linie.stil is not ('N' or 'F') || plan.Verbaut(zelle)) return 0;
        float s = n * Strecke.DS, selten = Weich(.44f, .60f, Bewuchs.Rausch(s * .022f, 11, 473) + (linie.stil == 'N' ? .08f : 0)) * (1 - Weich(.02f, .05f, Mathf.Abs(T.pts[n].k)));
        if (selten <= 0) return 0;
        foreach (var f in T.teile) if (s > f.s - 12 && s < f.ende + 14) return 0;
        float quer = T.lat[zelle] - T.W + linie.Breite + (Bewuchs.Rausch(x * .5f, z * .5f, 474) - .5f) * .7f, buesche = Weich(.30f, .55f, Bewuchs.Rausch(x * .75f, z * .75f, 475));
        return selten * buesche * Mathf.Max(1 - Weich(.25f, .60f, quer), .8f * Weich(linie.Breite - 1.1f, linie.Breite - .4f, quer));
    }
    /// Dichte einer Art an einem Punkt der Karte, 0…1
    public float Dichte(Art art, int k) => (art switch { Art.Streu => c[k * 2], Art.Moos => c[k * 2 + 1], Art.Kurz => a[k].r, Art.Hoch => a[k].g, Art.Trocken => a[k].b, Art.Kraut => a[k].a, Art.Farn => b[k].r, _ => b[k].g }) / 255f;

    /// Je Feld von kante Metern: welche Arten dort überhaupt wachsen (ein Bit je Art) und wie hoch das Gelände reicht. Danach sucht Laufzeit/Gras.cs die Felder aus
    public (int zahl, byte[] waechst, float[] unten, float[] oben) Felder(Strecke T, float kante)
    {
        int f = Mathf.RoundToInt(T.weit / kante), je = Mathf.RoundToInt(kante / RASTER); var w = new byte[f * f]; var lo = new float[f * f]; var hi = new float[f * f];
        Parallel.For(0, f, j => { for (int i = 0; i < f; i++)
        {
            int k = j * f + i; lo[k] = 1e9f; hi[k] = -1e9f;
            for (int y = 0; y < je; y++) for (int x = 0; x < je; x++) { int c = (j * je + y) * n + i * je + x; for (int s = 0; s < ARTEN; s++) if (Dichte((Art)s, c) > .09f) w[k] |= (byte)(1 << s); }
            for (int y = 0; y <= je; y += 2) for (int x = 0; x <= je; x += 2) { float h = T.H[Mathf.Min(T.feld - 1, j * je + y), Mathf.Min(T.feld - 1, i * je + x)]; lo[k] = Mathf.Min(lo[k], h); hi[k] = Mathf.Max(hi[k], h); }
        } });
        return (f, w, lo, hi);
    }
}
