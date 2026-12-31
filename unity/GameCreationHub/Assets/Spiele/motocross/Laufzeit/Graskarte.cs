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

    public readonly int n; public readonly Color32[] a, b; public readonly byte[] c; // a = kurz, hoch, trocken, Kraut · b = Farn, Blüten, Staub, niedergedrückt · c = je vier Bytes: Nadelstreu, Moos, Heidelbeere, Kleines (Steine, Pilze, Äste, Sämlinge)
    static float Weich(float von, float bis, float x) { float t = Mathf.Clamp01((x - von) / (bis - von)); return t * t * (3 - 2 * t); }

    /// offen(x, z) = Anteil Wiese am Boden 0…1, wie ihn das Gelände gemalt hat; null = aus T.erde geschätzt (Grube)
    public Graskarte(Strecke T, Bewuchs plan, Func<float, float, float> offen)
    {
        n = Mathf.RoundToInt(T.weit / RASTER); a = new Color32[n * n]; b = new Color32[n * n]; c = new byte[n * n * 4]; var umgebung = Umgebung(T, plan); bool grube = T.vorlage.kern is Grubenkern, wald = T.vorlage.kern is Waldkern; var park = T.vorlage.kern as Parkkern;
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
            float baeume = plan.Wald(x, z), saum = Mathf.Max(rand, Weich(SAUM_AB, SAUM_VOLL, frei + (fein - .5f) * 1.2f)) * (1 - Weich(SAUM_BIS, SAUM_ENDE, frei + (mittel - .5f) * 5)), nahWald = Nah(umgebung, (x - T.x0) / GROB - .5f, (z - T.z0) / GROB - .5f), waldrand = Mathf.Max(Weich(.03f, .22f, baeume) * (1 - Weich(.45f, .85f, baeume)), Weich(.06f, .30f, nahWald) * (1 - Weich(.62f, .95f, nahWald)));
            // Böschungen und Hügel aus aufgeschütteter Erde blieben nackt: Dort halten sich Fetzen aus Gras, Farn und Heidelbeere, auch wo der Boden selbst zu steil für eine Wiese ist
            float halt = grube ? 0 : Weich(2.2f, 5, frei) * (1 - Weich(1.15f, 1.6f, steil)), fetzen = halt * Weich(.44f, .58f, mittel * .55f + fein * .25f + gross * .20f); deckt = Mathf.Max(deckt, .80f * fetzen);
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
            // Vom Wald zur Wiese ein Saum von zehn bis fünfzehn Metern: hohes Gras, Stauden und Farn in Gruppen, dazwischen Lücken
            if (!grube) hoch = Mathf.Max(hoch, .80f * waldrand * Weich(.42f, .60f, mittel * .6f + gross * .4f) * (.55f + .7f * fein));
            float kraut = grube ? 0 : Mathf.Max(Mathf.Max(waldrand * Weich(.44f, .60f, gross * .5f + mittel * .5f), .55f * saum * Weich(.55f, .68f, mittel)), .5f * Weich(.63f, .72f, gross)) * Weich(.8f, 2, frei) * (wald ? .7f : 1);
            // Farn in Trupps von fünf bis fünfzehn Metern statt überall ein bisschen; am Waldrand und an Böschungen im Wald greift er hinaus
            float trupp = gross * .50f + mittel * .38f + fein * .12f, schatten = Mathf.Max(Weich(.12f, .5f, baeume), .75f * Weich(.10f, .40f, nahWald)), farn = grube ? 0 : schatten * (.04f + 1.05f * Weich(.45f, .57f, trupp + .05f * Weich(.2f, .6f, steil))) * Weich(.7f, 1.8f, frei);
            float bluete = grube || wald ? 0 : wiese * .75f * Weich(.54f, .70f, N(.06f, 65)) * (1 - trocken) * Weich(1.5f, 4, frei);
            if (park != null && plan.Alm(x, z) is > 0 and var alm) { hoch = Mathf.Lerp(hoch, .22f + .5f * Weich(.46f, .62f, gross * .4f + fein * .6f), .75f * alm); trocken = Mathf.Max(trocken, alm * (.10f + .75f * Weich(.48f, .64f, mittel * .6f + fein * .4f))); bluete = Mathf.Max(bluete, .35f * alm * Weich(.52f, .62f, gross)); } // Alpengras: Horste statt Wiese
            // Fahrerlager und Startgerade: getrampelte Pfade, dazwischen steht das Gras noch. Vorher gab es dort nur kurzes, überall gleich platt gedrücktes Gras: dunkle Fladen mit hartem Rand
            float tritt = lager * Weich(.40f, .60f, mittel * .35f + fein * .35f + N(.21f, 76) * .30f), steht = lager - tritt;
            if (lager > 0)
            {
                hoch = Mathf.Max(hoch * (.12f + .40f * steht), grube ? 0 : steht * (.10f + .34f * fein)); trocken = Mathf.Max(trocken * (.30f + .45f * steht), steht * (grube ? .26f : .20f) * Weich(.42f, .62f, mittel)); kurz *= (1 - .50f * tritt) * (.62f + .55f * fein) * (grube ? .55f : 1);
                kraut *= .30f * steht; farn = 0; bluete *= .3f + .4f * steht;
            }
            // Heidelbeeren in Teppichen dort, wo auch das Moos liegt, am liebsten unter lichten Bäumen und am Rand. Wo Farn oder hohes Gras steht, weichen sie
            bool wild = !grube && !holz && lager <= 0; float trail = wild && plan.AmTrail(x, z) ? 1 : 0, abstand = Weich(trail > 0 ? .9f : 1.4f, trail > 0 ? 1.8f : 3, frei + (fein - .5f) * 1.4f), teppich = N(.06f, 68) * .45f + N(.21f, 69) * .30f + mittel * .15f + fein * .10f;
            float beere = !wild ? 0 : abstand * schatten * Weich(.47f, .58f, teppich + .06f * waldrand + .05f * Weich(.2f, .6f, steil)) * (1 - Weich(.15f, .5f, blank)) * (1 - Weich(1.2f, 1.6f, steil)) * (1 - .75f * Mathf.Clamp01(farn)); hoch *= 1 - .75f * beere; kurz *= 1 - .5f * beere;
            // Kleines liegt in Nestern: überall im Wald ein wenig, viel an Böschungen und in Mulden zwischen den Teppichen
            float nest = Weich(.50f, .64f, N(.10f, 74) * .6f + N(.31f, 75) * .4f), kleines = !wild ? 0 : abstand * (1 - Weich(.2f, .6f, blank)) * Mathf.Max(schatten * (.16f + .84f * nest), .70f * nest * Weich(.22f, .5f, steil));

            // Rote Grube: Sträucher in Gruppen, wo sich Regen und Feines sammeln, also am Fuß der Wände und Böschungen, um die Mulden und auf der Ebene oben. Horste und dürre Äste stehen darum herum und laufen weiter hinaus
            if (grube && !holz && lager <= 0 && frei > 2 && T.vorlage.kern is Grubenkern g && g.Offen(x, z))
            {
                float d = g.HinterFuss(x, z), hier = T.Sicht(x, z), kehle = Weich(.10f, .55f, (T.Sicht(x + 3.5f, z) + T.Sicht(x - 3.5f, z) + T.Sicht(x, z + 3.5f) + T.Sicht(x, z - 3.5f)) / 4 - hier + .25f * Mathf.Max(0, steil - .1f)), wand = Weich(-11, -4, d) * (1 - Weich(2, 5, d)), absatz = Weich(4, 7, d) * (1 - Weich(17, 21, d)), oben = Weich(19, 25, d);
                float gunst = Mathf.Max(Mathf.Max(.95f * kehle, .80f * wand), Mathf.Max(Mathf.Max(.75f * absatz, .46f * oben), Mathf.Max(.85f * g.Mulde(x, z), .12f))), gruppe = N(.10f, 76) * .52f + N(.27f, 77) * .30f + gross * .18f, haelt = 1 - Weich(.75f, 1.15f, steil), stehe = 1 - Weich(.5f, .8f, steil);
                beere = stehe * Weich(4.5f, 7, frei + (fein - .5f) * 2) * .95f * Weich(.615f - .16f * gunst, .745f - .16f * gunst, gruppe); kleines = haelt * Weich(2, 4.5f, frei + (mittel - .5f) * 2) * Mathf.Max(.60f * Weich(.55f - .15f * gunst, .70f - .15f * gunst, gruppe), .22f * gunst * Weich(.45f, .65f, mittel)); c[(j * n + i) * 4] = B(beere); // in der Grube heißt der erste Kanal: Hier steht ein Strauch (Auswahl der Felder)
            }

            float staub = Mathf.Exp(-Mathf.Max(0, frei) / STAUB_WEIT) * (.65f + .7f * mittel), platt = Mathf.Max(.62f * (1 - Weich(.2f, PLATT_BIS, frei + (mittel - .5f) * 1.8f)), .75f * Weich(.60f, .72f, N(.22f, 66)) * (1 - Weich(3, 8, frei))); platt = Mathf.Max(platt, .12f * lager + .58f * tritt); if (grube) staub = Mathf.Max(staub, .55f);
            // Waldboden: Nadeln, Laub, Zapfen und Moospolster, wo Bäume stehen. Bis an den losen Rand der Bahn, nicht darauf
            if (!grube && baeume > .15f) { float moosig = holz ? 0 : Weich(1.2f, 3, frei + (fein - .5f) * 2), boden = Weich(.15f, .55f, baeume) * (1 - Weich(STEIL_AB, STEIL_BIS, steil)) * (1 - Weich(.15f, .6f, blank)) * (1 - .8f * lager); c[(j * n + i) * 4] = B(boden * (plan.AmTrail(x, z) && !holz ? Weich(.2f, 1.3f, frei + (fein - .5f) * 1.6f) : moosig) * (.60f + .8f * mittel)); c[(j * n + i) * 4 + 1] = B(boden * moosig * Weich(.40f, .60f, gross * .4f + fein * .35f + mittel * .25f)); }
            c[(j * n + i) * 4 + 2] = B(beere); c[(j * n + i) * 4 + 3] = B(kleines);
            // Mitten auf selten befahrenen Wegen: kurze, staubige, platt gefahrene Büschel
            if (mitte > 0) { deckt = Mathf.Max(deckt, mitte * (.35f + .75f * fein)); kurz = Mathf.Max(kurz, .75f * mitte); platt = Mathf.Max(platt, .55f * mitte); if (frei < -.5f) { hoch *= .25f; kraut = farn = bluete = 0; } }
            if (deckt < .02f) continue;
            static byte B(float v) => (byte)(Mathf.Clamp01(v) * 255 + .5f);
            a[j * n + i] = new Color32(B(kurz * deckt), B(hoch * deckt), B(trocken * deckt), B(kraut * deckt)); b[j * n + i] = new Color32(B(farn * deckt), B(bluete * deckt), B(staub), B(platt));
        } });
    }
    /// Wald im Umkreis von rund 10 m, 0…1, im 4-m-Raster: Daraus wird der breite Saum zwischen Wald und Wiese. Wald() selbst springt in wenigen Metern von 0 auf dicht
    const float GROB = 4;
    static float[,] Umgebung(Strecke T, Bewuchs plan)
    {
        int m = Mathf.CeilToInt(T.weit / GROB); var roh = new float[m, m]; var o = new float[m, m]; if (T.vorlage.kern is Grubenkern) return o;
        Parallel.For(0, m, j => { for (int i = 0; i < m; i++) roh[j, i] = plan.Wald(T.x0 + (i + .5f) * GROB, T.z0 + (j + .5f) * GROB); });
        Parallel.For(0, m, j => { for (int i = 0; i < m; i++) { float s = 0, g = 0; for (int b = -3; b <= 3; b++) for (int a = -3; a <= 3; a++) { float w = 1 / (1f + a * a + b * b); s += w * roh[Mathf.Clamp(j + b, 0, m - 1), Mathf.Clamp(i + a, 0, m - 1)]; g += w; } o[j, i] = s / g; } }); return o;
    }
    static float Nah(float[,] u, float x, float z)
    {
        int m = u.GetLength(0); x = Mathf.Clamp(x, 0, m - 1.001f); z = Mathf.Clamp(z, 0, m - 1.001f); int i = (int)x, j = (int)z; x -= i; z -= j; return Mathf.Lerp(Mathf.Lerp(u[j, i], u[j, i + 1], x), Mathf.Lerp(u[j + 1, i], u[j + 1, i + 1], x), z);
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
    public float Dichte(Art art, int k) => (art switch { Art.Streu => c[k * 4], Art.Moos => Mathf.Max(c[k * 4 + 1], Mathf.Max(c[k * 4 + 2], c[k * 4 + 3])) /* der Unterwuchs wird mit dem Moos zusammen gezeichnet */, Art.Kurz => a[k].r, Art.Hoch => a[k].g, Art.Trocken => a[k].b, Art.Kraut => a[k].a, Art.Farn => b[k].r, _ => b[k].g }) / 255f;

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
