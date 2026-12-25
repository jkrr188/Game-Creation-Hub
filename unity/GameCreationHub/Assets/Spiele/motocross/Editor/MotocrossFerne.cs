using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// Ferne: drei gestaffelte Bergketten hinter dem Hügelland (2 bis 3,6 km), vorn bewaldete Vorberge, hinten Fels mit Schneeresten.
/// Farbe, Sonne, Schatten und Dunst sind aus demselben Höhenfeld wie das Netz ins Bild gerechnet und leuchten als fertige Leuchtdichte (nits):
/// Der Höhennebel der Stimmung liegt nur im Tal, die Luft bis zu den Bergen fehlt ihm. Ändert sich das Licht, die Werte unten mitziehen.
public static class MotocrossFerne
{
    public const int KETTEN = 3, BREIT = 8192, HOCH = 256, SPALTEN = 640; public const float NITS = 9000;
    // Licht aus MotocrossBau.Licht(): Sonne (17°, 62°), 42 000 lx × Farbe, Himmel 6500 lx
    public class Stil
    {
        public Vector3 sonne; public float abend; public Color sonnenlicht, himmelslicht; // Richtung zur Sonne, ihre Himmelsrichtung in Grad, Beleuchtung in Lux
        public Color[] dunst; public Color wiese, fels, wald, schnee; public float hoch = 1, waldgrenze = 1; public bool lagen;
    }
    static readonly Stil HEIDE = new() { sonne = new(-.844f, .292f, -.449f), abend = 242, sonnenlicht = new(42000, 33600, 24400), himmelslicht = new(6100, 6300, 7400), wiese = new(.115f, .125f, .055f), fels = new(.21f, .195f, .175f), wald = new(.030f, .044f, .022f), schnee = new(.62f, .64f, .68f) };
    /// Rote Tafelberge hinter der Grube, Licht aus MotocrossOrt.Licht(): Sonne (17°, 35°), 38 000 lx × Farbe, Himmel 6000 lx
    static readonly Stil GRUBE = new()
    {
        sonne = new(-.549f, .292f, -.783f), abend = 215, sonnenlicht = new(38000, 29600, 20500), himmelslicht = new(6300, 6000, 5400), wiese = new(.20f, .125f, .060f), fels = new(.30f, .125f, .062f), wald = new(.085f, .070f, .034f), schnee = new(.30f, .125f, .062f), hoch = .62f, waldgrenze = .22f, lagen = true,
        dunst = new Color[] { new(6890, 4815, 3027), new(4689, 3783, 2801), new(3128, 2769, 2291), new(2282, 2115, 1865), new(1763, 1727, 1623), new(1412, 1475, 1473), new(1348, 1397, 1387), new(1273, 1299, 1301), new(1276, 1309, 1320), new(1265, 1278, 1283) },
    };
    /// Freeride-Park, Licht aus MotocrossPark.Licht(): Sonne (47,9°, 40°), 50 000 lx × Farbe, Himmel 11 000 lx. Grüne Vorberge, klarer blauer Dunst
    static readonly Stil PARK = new()
    {
        sonne = new(-.431f, .742f, -.514f), abend = 220, sonnenlicht = new(50000, 47500, 43500), himmelslicht = new(9600, 10900, 13200), wiese = new(.095f, .140f, .048f), fels = new(.20f, .192f, .185f), wald = new(.030f, .052f, .022f), schnee = new(.62f, .65f, .70f), hoch = 1.1f,
        dunst = new Color[] { new(4700, 5300, 6300), new(4600, 5200, 6250), new(4300, 4950, 6100), new(4000, 4700, 5900), new(3750, 4450, 5700), new(3550, 4250, 5500), new(3400, 4100, 5400), new(3300, 4000, 5300), new(3250, 3950, 5250), new(3200, 3900, 5200) },
    };
    static Stil L => Strecken.Aktiv switch { "grube" => GRUBE, "freeride" => PARK, _ => HEIDE };
    /// Leuchtdichte des Himmelsbilds 1 bis 12° über dem Horizont, alle 20° von der Sonne weg gemessen (Mittel aus tief und hoch): So geht der Dunst nahtlos in den Himmel über
    static readonly Color[] DUNST = { new(12000, 8800, 6700), new(12000, 9600, 8200), new(9000, 6700, 5400), new(4780, 3650, 3400), new(2900, 2350, 2500), new(2200, 1930, 2250), new(1850, 1650, 2000), new(1700, 1540, 1920), new(1550, 1420, 1800), new(1500, 1400, 1780) };
    static readonly (float fuss, float kamm, float hoch, float welle, float wald, float luft)[] K = { (420, 2480, 330, 720, 900, .9f), (560, 3040, 600, 980, 560, 1.05f), (520, 3500, 860, 1180, 360, 1.25f) }; // Breite vom Fuß zum Kamm, Abstand, Höhe, Größe der Gipfel, Waldgrenze (alles Meter), Dunst

    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    static float Grat(float x, float z, int s, int oktaven) { float v = 0, a = .5f, w = 1; for (int i = 0; i < oktaven; i++) { float n = 1 - Mathf.Abs(Bewuchs.Rausch(x, z, s + i) * 2 - 1); n *= n * w; w = Mathf.Clamp01(n * 1.6f); v += n * a; a *= .5f; x = x * 2.03f + 17; z = z * 2.03f + 9; } return v; }
    /// Abstand des Kamms: überall hinter dem quadratischen Rand des Hügellands (1,8 km, in den Ecken 2,5 km)
    static float Kamm(int k, float w) { float s = Mathf.Abs(Mathf.Sin(w)), c = Mathf.Abs(Mathf.Cos(w)), rand = 1800 / Mathf.Max(s, c); return Mathf.Max(K[k].kamm + 110 * Mathf.Sin(w * 3 + k * 2.1f) * (k == 2 ? .4f : 1), rand + 180 + k * 260); }
    /// Zur untergehenden Sonne hin öffnet sich ein Tal, sonst stünden die Berge vor dem Abendrot
    static float Tal(float w) { float d = Mathf.Abs(Mathf.DeltaAngle(w * Mathf.Rad2Deg, L.abend - 4)); return Mathf.Lerp(.30f, 1, Weich(14, 62, d)); }
    /// Höhe über dem Talboden; t = 0 am Fuß, 1 am Kamm, darüber die Rückseite
    static float Hoehe(int k, float w, float t, int oktaven = 6)
    {
        var q = K[k]; float r = Kamm(k, w) + (t - 1) * q.fuss, x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r, vx = (Bewuchs.Rausch(x / 600, z / 600, 70 + k) - .5f) * 260, vz = (Bewuchs.Rausch(x / 600, z / 600, 80 + k) - .5f) * 260;
        float gross = Bewuchs.Rausch(x / 1900 + k * 5, z / 1900, 60 + k), grat = Grat((x + vx) / q.welle, (z + vz) / q.welle, 30 + k * 10, oktaven), huelle = t <= 1 ? Mathf.Pow(Mathf.Max(0, t), 1.25f) : 1 - (t - 1) * 1.6f;
        return L.hoch * q.hoch * huelle * (.34f + .5f * gross + (k == 0 ? .42f : .74f) * grat) * Tal(w);
    }
    static float Zeile(float v) => v < .86f ? v / .86f : 1 + (v - .86f) / .14f * .22f; // untere 86 % des Bilds: Vorderseite, Rest: über den Kamm
    static readonly float[] ZEILEN = { 0, .22f, .42f, .58f, .70f, .79f, .86f, .92f, 1 };
    const float TALBODEN = 70;

    public static Mesh Netz(Strecke T, int k)
    {
        var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>(); int n = ZEILEN.Length; float cx = T.x0 + T.weit / 2, cz = T.z0 + T.weit / 2;
        for (int i = 0; i <= SPALTEN; i++) for (int j = 0; j < n; j++) { float w = i * 2 * Mathf.PI / SPALTEN, s = Zeile(ZEILEN[j]), r = Kamm(k, w) + (s - 1) * K[k].fuss; v.Add(new(cx + Mathf.Sin(w) * r, TALBODEN - (j == 0 ? 110 : 0) + Hoehe(k, w, s), cz + Mathf.Cos(w) * r)); u.Add(new(i / (float)SPALTEN, ZEILEN[j])); }
        for (int i = 0; i < SPALTEN; i++) for (int j = 0; j < n - 1; j++) { int a = i * n + j, b = a + n; t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); } // Vorderseite zeigt zur Strecke
        var m = new Mesh { name = "Bergkette " + (k + 1) }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); return m;
    }

    /// Fertig beleuchtetes Rundum-Bild einer Kette (sRGB, 1 = NITS), unterste Zeile zuerst
    public static Color32[] Bild(int k, int B = BREIT, int H = HOCH)
    {
        var q = K[k]; var l = L; Vector3 SONNE = l.sonne; var h = new float[H, B + 1]; Parallel.For(0, B + 1, i => { float w = i * 2 * Mathf.PI / B; for (int j = 0; j < H; j++) h[j, i] = Hoehe(k, w, Zeile(j / (H - 1f))); });
        // Schlagschatten: vom Hang zur Sonne laufen, grob gerechnet, damit die Kanten weich werden
        const int SB = 1024, SH = 48; var sch = new float[SH, SB + 1]; Parallel.For(0, SB + 1, i => { float w = i * 2 * Mathf.PI / SB; for (int j = 0; j < SH; j++) { float s = Zeile(j / (SH - 1f)), r = Kamm(k, w) + (s - 1) * q.fuss, y = Hoehe(k, w, s, 3) + 6, x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r, frei = 1; for (int n = 1; n <= 14; n++) { float d = 14 * n * (1 + n * .22f), X = x + SONNE.x * d, Z = z + SONNE.z * d, R = new Vector2(X, Z).magnitude, W = Mathf.Atan2(X, Z), S = 1 + (R - Kamm(k, W)) / q.fuss; if (S < 0 || S > 1.4f) break; frei = Mathf.Min(frei, .5f + (y + SONNE.y * d - Hoehe(k, W, S, 3)) / (d * .10f + 8)); } sch[j, i] = Mathf.Clamp01(frei); } });
        var o = new Color32[B * H]; Parallel.For(0, H, j =>
        {
            for (int i = 0; i < B; i++)
            {
                float w = i * 2 * Mathf.PI / B, s = Zeile(j / (H - 1f)), r = Kamm(k, w) + (s - 1) * q.fuss, x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r, y = h[j, i]; int j0 = Mathf.Max(0, j - 1), j1 = Mathf.Min(H - 1, j + 1), i0 = (i + B - 1) % B, i1 = i + 1;
                float dr = (h[j1, i] - h[j0, i]) / ((Zeile(j1 / (H - 1f)) - Zeile(j0 / (H - 1f))) * q.fuss), da = (h[j, i1] - h[j, i0]) / (2 * 2 * Mathf.PI * r / B); float hinten = Weich(.05f, -.12f, dr); dr = Mathf.Max(dr, .10f); Vector3 aus = new(Mathf.Sin(w), 0, Mathf.Cos(w)), quer = new(Mathf.Cos(w), 0, -Mathf.Sin(w)); var nn = (Vector3.up - aus * dr - quer * da).normalized;
                float steil = 1 - nn.y, fleck = Bewuchs.Rausch(x / 170, z / 170, 91), fein = Bewuchs.Rausch(x / 23, z / 23, 92), krone = Bewuchs.Rausch(x / 8, z / 8 + y / 9, 93);
                float grenze = q.wald * l.waldgrenze + (fleck - .5f) * 420 + (fein - .5f) * 130 - steil * 260, wald = 1 - Weich(grenze - 30, grenze + 45, y + (krone - .5f) * 50); wald *= 1 - .85f * Weich(.60f, .68f, fleck * .7f + fein * .3f) * (1 - Weich(.25f, .5f, steil)); // Almen und Lichtungen
                float fels = Mathf.Max(Weich(.24f, .42f, steil + (fein - .5f) * .25f), Weich(grenze + 90, grenze + 260, y + (fein - .5f) * 120)); var c = Color.Lerp(l.wiese, l.fels * ((.72f + .56f * fein) * (l.lagen ? .62f + .76f * Bewuchs.Rausch(y / 26, fleck * 1.5f, 95) : 1)), fels); c = Color.Lerp(c, l.wald * (.45f + 1.1f * krone), wald);
                if (k == 2) c = Color.Lerp(c, l.schnee, Weich(560, 700, y + (fleck - .5f) * 330 + (fein - .5f) * 150) * (1 - Weich(.30f, .46f, steil)) * .85f);
                float fx = i / (float)B * SB, fy = j / (H - 1f) * (SH - 1), a = fx - (int)fx, b = fy - (int)fy; int sx = (int)fx, sy = Mathf.Min((int)fy, SH - 2); float schatten = Mathf.Lerp(Mathf.Lerp(sch[sy, sx], sch[sy, sx + 1], a), Mathf.Lerp(sch[sy + 1, sx], sch[sy + 1, sx + 1], a), b); if (Vector3.Dot(aus, SONNE) < 0) schatten = Mathf.Lerp(schatten, 1, hinten); // die Rückseite sieht man nie: Sie bekommt das Licht der Vorderseite, sonst zieht sich eine dunkle Linie über den Kamm
                float sonne = Mathf.Max(0, Vector3.Dot(nn, SONNE)) * schatten; if (wald > .5f) sonne = sonne * .75f + .12f * schatten * Mathf.Max(0, nn.y); // Kronen fangen auch streifendes Licht
                var licht = (l.sonnenlicht * sonne + l.himmelslicht * (.55f + .45f * nn.y)) * (1 / Mathf.PI); var hell = c * licht;
                float T = Mathf.Exp(-r * q.luft / 2700 * (.42f + 1.1f * Mathf.Exp(-(y + TALBODEN) / 300))), g = Mathf.Abs(Mathf.DeltaAngle(w * Mathf.Rad2Deg, l.abend)) / 20; int gi = Mathf.Min((int)g, 8); var D = l.dunst ?? DUNST; var dunst = Color.Lerp(D[gi], D[gi + 1], g - gi); hell = hell * T + dunst * (1 - T);
                float korn = (Bewuchs.Zahl(i, j, 5) - .5f) / 255; float P(float v) => Mathf.Pow(Mathf.Clamp01(v / NITS), 1 / 2.2f) + korn; o[j * B + i] = new Color(P(hell.r), P(hell.g), P(hell.b), 1); // Korn gegen Streifen im Dunst
            }
        }); return o;
    }

#if !OHNE_UNITY
    /// Legt die Ketten in die Szene. Die Bilder werden nur neu gerechnet, wenn sie fehlen (ein paar Sekunden je Kette); nach Änderungen hier STAND erhöhen
    static int STAND => Strecken.Aktiv == "grube" ? 3 : Strecken.Aktiv == "freeride" ? 5 : 2;
    public static void Bauen(Transform welt, Strecke T, string aus, Func<Mesh, Mesh> lege)
    {
        var e = new GameObject("Ferne").transform; e.SetParent(welt, false); for (int k = 0; k < KETTEN; k++)
        {
            string p = $"{aus}/Texturen/ferne{k}_{STAND}.png"; if (!System.IO.File.Exists(p)) { var t = new Texture2D(BREIT, HOCH, TextureFormat.RGB24, false); t.SetPixels32(Bild(k)); System.IO.File.WriteAllBytes(p, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); UnityEditor.AssetDatabase.ImportAsset(p); }
            var bild = Stoffe.Tex(p, max: BREIT, strom: false); if (UnityEditor.AssetImporter.GetAtPath(p) is UnityEditor.TextureImporter i && i.wrapModeV != TextureWrapMode.Clamp) { i.wrapModeU = TextureWrapMode.Repeat; i.wrapModeV = TextureWrapMode.Clamp; i.SaveAndReimport(); bild = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(p); }
            Stoffe.Glatt("ferne" + k, "#000000", 0, 1, x => { x.SetFloat("_ReceivesSSR", 0); Stoffe.Leuchtet(x, Color.white, NITS, bild); }); // schwarz und metallisch: nur das gerechnete Bild leuchtet, kein doppeltes Licht
            var o = new GameObject("Bergkette " + (k + 1)); o.transform.SetParent(e, false); o.AddComponent<MeshFilter>().sharedMesh = lege(Netz(T, k)); var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = Stoffe.Hol("ferne" + k); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }
    }
#endif
}
