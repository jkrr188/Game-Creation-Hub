using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Mx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Basis.Hub.Editor;

/// Sichtbares zu den harten Hindernissen aller Strecken (Stämme, Wurzeln, Steine) und die Tore der Events im Freeride-Park.
/// Den Buckel im Boden rechnet Strecke.cs. Alles hier steckt so tief darin, dass in der Fahrspur nur ein paar Zentimeter herausschauen: Das Rad rollt auf dem Boden und führe sonst sichtbar hindurch
public static class MotocrossEnduro
{
    /// Alles, was der Bau aus dem Repertoire braucht. Die Kennungen stehen ganz da, damit der Hub sie vor dem Bau lädt
    public static readonly string[] BRAUCHT = { "rep:fels_trocken", "rep:fels_moos_klein" };
    const string RINDE = "stammrinde", WURZEL = "wurzelrinde", SCHNITT = "stammschnitt", SEIL = "torseil", TUCH = "tortuch", SOCKEL = "torsockel", BLANK = "stammblank", TORHOLZ = "torholz", STAHL = "traverse";
    /// So viel schaut in der Fahrspur höchstens aus dem Boden (Meter)
    const float STAMM_HOCH = Relief.BRETTER, WURZEL_HOCH = .05f, STEIN_HOCH = .10f;

    public static void Bauen(Transform welt, Strecke T)
    {
        var liste = T.teile.Where(f => f.art is "stamm" or "wurzeln" or "steine" or "stufen").ToList(); bool tore = T.frei && T.linien != null; if (liste.Count == 0 && !tore) return;
        Rindenstoffe(); var e = MotocrossBau.Leer("Enduro", welt); int nr = 0; Brocken[] blank = null, moos = null;
        foreach (var f in liste)
        {
            nr++; var z = new Zufall(700 + nr); var r = new Rahmen(T, f);
            if (f.art is "steine" or "stufen") { blank ??= Lade("rep:fels_trocken", 170, new(1.16f, 1.13f, 1.08f)); moos ??= Lade("rep:fels_moos_klein", 110, new(.86f, .85f, .80f)).Where((_, i) => i != MotocrossNatur.KLOTZ).ToArray(); var g = MotocrossBau.Leer("Steine " + f.name, e); if (f.art == "steine") Steine(g, T, f, r, z, blank, moos); else Stufen(g, T, f, r, z, blank); Flanke(g, T, r, z, moos); continue; }
            var N = new Netz(); N.Push(Matrix4x4.Translate(-r.mitte)); if (f.art == "stamm") for (int k = 0; k < f.n; k++) Stamm(N, T, f, r, (k + .5f) * f.welle, z, nr * 10 + k); else Wurzeln(N, T, f, r, z, nr * 50); N.Pop();
            Stell(N, f.name, e, r.mitte);
        }
        if (tore) { Waldwurzeln(e, T); Tore(e, T); } Debug.Log($"ENDURO {T.id}: {liste.Count(f => f.art == "stamm")} × Stämme, {liste.Count(f => f.art == "wurzeln")} × Wurzeln, {liste.Count(f => f.art == "steine")} × Steine, {liste.Count(f => f.art == "stufen")} × Felsstufen");
    }
    static void Stell(Netz N, string name, Transform e, Vector3 ort) { if (N.Ecken == 0) return; var m = N.AlsMesh(name, out var stoffe); m.RecalculateUVDistributionMetrics(); MotocrossBau.Ding(name, e, MotocrossBau.Lege(m), stoffe, ort); }

    /// Gerades Maß eines Hindernisses: q = Meter nach rechts, u = Meter ab seinem Anfang
    class Rahmen
    {
        public readonly Vector3 mitte, quer, vorn; public readonly float lang, breit; readonly Strecke T;
        public Rahmen(Strecke t, Hindernis f)
        {
            T = t; lang = f.ende - f.s; breit = t.frei ? t.LinieBei(t.Index(f.s)).Breite : t.W; mitte = t.Ort(f.s + lang / 2, 0, out float yaw); mitte.y = t.Sicht(mitte.x, mitte.z); quer = new(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)); vorn = new(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
        }
        /// Punkt auf dem gezeichneten Boden
        public Vector3 Boden(float q, float u) { var p = mitte + quer * q + vorn * (u - lang / 2); p.y = T.Sicht(p.x, p.z); return p; }
        /// Wie Boden, aber mit den Spurrillen: Dünnes wie Wurzeln hinge sonst frei über den Rinnen
        public Vector3 Rille(float q, float u) { var p = Boden(q, u); p.y += (relief ??= new Relief(T)).Hoehe(p.x, p.z); return p; }
        Relief relief;
    }
    static float Weich(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

    // ---------- Stoffe ----------
    /// Der Aufkleber der Spurrinne liegt 5 cm über dem Boden und würde Holz und Stein mit Erde überziehen. Deshalb nehmen diese Stoffe keine Aufkleber an
    static void OhneAufkleber(Material m) => m.SetFloat("_SupportDecals", 0);
    static void Rindenstoffe()
    {
        Stoffe.Lit(RINDE, MotocrossNatur.Rinde(), 1, new(1.30f, 1.12f, .94f), 0, .55f, 1.3f, OhneAufkleber); Stoffe.Lit(TORHOLZ, MotocrossOrt.Satz("rep:bretter_verwittert"), 2.2f, MotocrossOrt.BALKEN, 0, .5f, 1.2f, OhneAufkleber); Stoffe.Lit(WURZEL, MotocrossNatur.Rinde(), 1, new(1.25f, 1.02f, .80f), 0, .72f, .8f, OhneAufkleber);
        // In der Spur haben die Reifen die Rinde abgefahren: helles Holz mit Rissen der Länge nach. Als Rinde sah das Stück aus wie ein Loch im Weg
        Stoffe.Lit(BLANK, MotocrossOrt.Satz("rep:bretter_verwittert"), 1, new(1.18f, .98f, .76f), 0, .55f, 1, OhneAufkleber);
        // Schnittfläche: Jahresringe, dunkler Kern, Trockenrisse
        const int G = 512; string z = MotocrossBau.Aus + "/Texturen/stammschnitt.png"; var o = new Color[G * G];
        Parallel.For(0, G, y => { for (int x = 0; x < G; x++)
        {
            float a = (x + .5f) / G * 2 - 1.06f, b = (y + .5f) / G * 2 - .96f, r = Mathf.Sqrt(a * a + b * b), w = Mathf.Atan2(b, a), wogen = Bewuchs.Rausch(a * 2.2f + 7, b * 2.2f, 641) - .5f, ringe = Mathf.Sin((r + .10f * wogen) * 96 + 5 * (Bewuchs.Rausch(r * 9, 3, 642) - .5f)), faser = Bewuchs.Rausch(a * 55, b * 55, 643);
            float riss = Mathf.Clamp01(1 - Mathf.Abs(Mathf.Sin(w * 2.5f + 3 * wogen)) * (14 + 40 * (1 - r))) * Weich(.12f, .4f, r) * (1 - Weich(.75f, 1, r)); var c = Color.Lerp(new Color(.47f, .31f, .18f), new Color(.72f, .55f, .36f), Weich(.15f, .62f, r + .2f * wogen));
            c *= .86f + .13f * ringe + .16f * (faser - .5f); c = Color.Lerp(c, new Color(.13f, .085f, .05f), Mathf.Max(.8f * riss, Weich(.93f, 1.02f, r))); c = Color.Lerp(c, new Color(.27f, .23f, .17f), .45f * Bewuchs.Rausch(a * 1.6f, b * 1.6f + 20, 644)); c.a = 1; o[y * G + x] = c;
        } });
        Bild(z, o, G, G); Stoffe.Lit(SCHNITT, new Stoffe.Satz { farbe = Stoffe.Tex(z, klemmen: true) }, 1, Color.white, 0, .22f, 1, OhneAufkleber);
    }
    static void Bild(string z, Color[] o, int b, int h) { var t = new Texture2D(b, h, TextureFormat.RGBA32, false); t.SetPixels(o); File.WriteAllBytes(z, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(z); }

    // ---------- Rundes Holz ----------
    /// Querrichtung zu d, auch für senkrechte Pfosten
    static Vector3 Seite(Vector3 d) => Vector3.Cross(Mathf.Abs(d.y) > .9f ? Vector3.right : Vector3.up, d).normalized;
    /// Krummes Rohr durch die Punkte p mit den Halbmessern r. rau = wie knorrig (Anteil des Halbmessers), an den Enden glatt, damit die Schnittflächen passen
    static void Rohr(Netz N, string stoff, List<Vector3> p, List<float> r, int ecken, float keim, float rau, float dehnung, System.Func<int, int, string> wo = null)
    {
        int n = p.Count; var e = new int[n, ecken + 1]; float mal = Mathf.Max(1, Mathf.Round(2 * Mathf.PI * r[n / 2] * dehnung)), weg = 0;
        for (int i = 0; i < n; i++)
        {
            var d = (p[Mathf.Min(i + 1, n - 1)] - p[Mathf.Max(i - 1, 0)]).normalized; var s = Seite(d); var t = Vector3.Cross(d, s); if (i > 0) weg += Vector3.Distance(p[i], p[i - 1]); float knorrig = i == 0 || i == n - 1 ? 0 : rau * 2;
            for (int k = 0; k <= ecken; k++)
            {
                float w = k * Mathf.PI * 2 / ecken; var nn = s * Mathf.Cos(w) + t * Mathf.Sin(w);
                e[i, k] = N.Ecke(p[i] + nn * (r[i] * (1 + knorrig * (Bewuchs.Rausch(k % ecken * .83f + keim, weg * 1.7f + keim * .31f, 601) - .5f))), nn, new Vector2(k / (float)ecken * mal, weg * dehnung));
            }
        }
        for (int i = 0; i + 1 < n; i++) for (int k = 0; k < ecken; k++) { string m = wo?.Invoke(i, k) ?? stoff; N.Dreieck(m, e[i, k], e[i, k + 1], e[i + 1, k]); N.Dreieck(m, e[i, k + 1], e[i + 1, k + 1], e[i + 1, k]); }
    }
    /// Schnittfläche, d zeigt vom Holz weg
    static void Scheibe(Netz N, Vector3 p, Vector3 d, float r, int ecken = 14)
    {
        var s = Seite(d); var t = Vector3.Cross(d, s); int m = N.Ecke(p, d, new Vector2(.5f, .5f)), erste = 0;
        for (int k = 0; k <= ecken; k++) { float w = k * Mathf.PI * 2 / ecken, c = Mathf.Cos(w), q = Mathf.Sin(w); int i = N.Ecke(p + (s * c + t * q) * r, d, new Vector2(.5f + .49f * c, .5f + .49f * q)); if (k == 0) erste = i; }
        for (int k = 0; k < ecken; k++) N.Dreieck(SCHNITT, m, erste + k, erste + k + 1);
    }
    /// Liegendes oder schräges Rundholz mit zwei Schnittflächen
    static void Rundholz(Netz N, Vector3 a, Vector3 b, float r0, float r1, float keim)
    {
        var p = new List<Vector3>(); var r = new List<float>(); int n = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / .5f)); for (int i = 0; i <= n; i++) { p.Add(Vector3.Lerp(a, b, i / (float)n)); r.Add(Mathf.Lerp(r0, r1, i / (float)n)); }
        Rohr(N, TORHOLZ, p, r, 14, keim, .05f, 1); var d = (b - a).normalized; Scheibe(N, a, -d, r0); Scheibe(N, b, d, r1);
    }

    // ---------- Stämme ----------
    /// Fichtenstamm quer über die Bahn, mehr als halb im Buckel vergraben. Neben der Spur flacht der Buckel ab, dort liegt der Stamm frei und zeigt seine Schnittfläche
    static void Stamm(Netz N, Strecke T, Hindernis f, Rahmen R, float u, Zufall z, int keim)
    {
        float dick = Mathf.Clamp(f.h * .85f, .17f, .34f), r0 = dick * z.Z(1, 1.1f), r1 = dick * z.Z(.80f, .92f); if (z.Ja(.5f)) (r0, r1) = (r1, r0);
        float links = -R.breit - z.Z(.7f, 1.35f), rechts = R.breit + z.Z(.7f, 1.35f), schraeg = Mathf.Min(.08f, .15f / R.breit) * z.Z(.5f, 1) * (z.Ja(.5f) ? 1 : -1), rand = R.breit * .92f; const float RAU = .05f;
        float Dicke(float q) => Mathf.Lerp(r0, r1, (q - links) / (rechts - links));
        // Oberkante in der Spur: genau so hoch über dem Boden, wie das Rad rollt (Rillenplan, „stamm“). Daneben läuft der Stamm gerade weiter
        float Oben(float q) => R.Boden(q, u + q * schraeg).y + STAMM_HOCH;
        float oL = Oben(-rand), oR = Oben(rand), steig = Mathf.Clamp((oR - oL) / (2 * rand), -.25f, .25f); float Hoch(float q) => q < -rand ? oL + (q + rand) * steig : q > rand ? oR + (q - rand) * steig : Oben(q);
        int n = Mathf.CeilToInt((rechts - links) / .4f); var p = new List<Vector3>(); var r = new List<float>(); for (int i = 0; i <= n; i++) { float q = Mathf.Lerp(links, rechts, i / (float)n), d = Dicke(q); var o = R.Boden(q, u + q * schraeg); o.y = Hoch(q) - d * (1 + RAU); p.Add(o); r.Add(d); }
        Rohr(N, RINDE, p, r, 16, keim * 1.37f, RAU, 1, (i, k) => Mathf.Abs(Mathf.Lerp(links, rechts, (i + .5f) / n)) + .5f * (Bewuchs.Rausch(k * .7f, keim * 1.9f, 602) - .5f) < R.breit * .85f ? BLANK : RINDE); Scheibe(N, p[0], (p[0] - p[1]).normalized, r[0], 16); Scheibe(N, p[n], (p[n] - p[n - 1]).normalized, r[n], 16);
        // Aststummel und je zwei Pflöcke neben der Spur, die den Stamm halten
        foreach (int s in new[] { -1, 1 })
        {
            int i = s < 0 ? 1 : n - 1; var a = p[i]; float w = z.Z(-.9f, .9f); var raus = (Vector3.up * Mathf.Cos(w) + R.vorn * Mathf.Sin(w) + R.quer * (s * .35f)).normalized; float lang = r[i] + z.Z(.05f, .14f), astdick = z.Z(.026f, .042f); N.Rohr(RINDE, a + raus * (r[i] * .8f), a + raus * lang, astdick * 1.2f, astdick, 8); Scheibe(N, a + raus * lang, raus, astdick, 8);
            float q0 = s * (R.breit + .5f); foreach (int v in new[] { -1, 1 })
            {
                var pf = R.Boden(q0 + z.Z(-.08f, .08f), u + q0 * schraeg + v * (Dicke(q0) + .065f)); float kopf = Mathf.Max(pf.y + .12f, Hoch(q0) - z.Z(.02f, .10f)); var oben = new Vector3(pf.x, kopf, pf.z) + R.vorn * (v * .03f);
                N.Rohr(RINDE, pf + Vector3.down * .4f, oben, .045f, .042f, 8); Scheibe(N, oben, (oben - pf).normalized, .042f, 8);
            }
        }
    }

    // ---------- Wurzeln ----------
    /// Einzelne dünne Wurzeln auf den Waldpfaden des Parks. Wo sie liegen, steht in Rillenplan.wurzeln: Dort hebt sich auch der Boden unter ihnen. Ein Netz je Feld von 48 m, ohne Schatten
    const float WURZELFELD = 48, WURZEL_FREI = .016f; // so viel schaut sie aus dem Buckel heraus
    static void Waldwurzeln(Transform e, Strecke T)
    {
        var relief = new Relief(T);
        var alle = relief.plan.wurzeln;
        var eltern = MotocrossBau.Leer("Waldwurzeln", e);
        foreach (var feld in Enumerable.Range(0, alle.Count).GroupBy(i => (Mathf.FloorToInt(alle[i].weg[0].x / WURZELFELD), Mathf.FloorToInt(alle[i].weg[0].y / WURZELFELD))))
        {
            var ort = new Vector3((feld.Key.Item1 + .5f) * WURZELFELD, 0, (feld.Key.Item2 + .5f) * WURZELFELD);
            var N = new Netz();
            foreach (int nr in feld)
            {
                var w = alle[nr];
                var p = new List<Vector3>();
                var r = new List<float>();
                for (int i = 0; i < w.weg.Length; i++)
                {
                    float x = w.weg[i].x, z = w.weg[i].y, st = Rillenplan.Staerke(w, i), d = Mathf.Max(.008f, w.dick * (.35f + .65f * st));
                    p.Add(new Vector3(x, T.Sicht(x, z) + relief.Hoehe(x, z) - d + Mathf.Lerp(-.03f, WURZEL_FREI, Mathf.Clamp01(st * 3)), z) - ort);
                    r.Add(d);
                }
                Rohr(N, WURZEL, p, r, 6, nr * .61f, .11f, 2);
            }
            if (N.Ecken == 0) continue;
            var m = N.AlsMesh($"Waldwurzeln {feld.Key.Item1} {feld.Key.Item2}", out var stoffe);
            m.RecalculateUVDistributionMetrics();
            MotocrossBau.Ding(m.name, eltern, MotocrossBau.Lege(m), stoffe, ort).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Debug.Log($"ENDURO {T.id}: {alle.Count} Waldwurzeln in {eltern.childCount} Netzen");
    }
    /// Flach liegende Wurzeln quer über die Bahn, je Meter eine starke mit Seitentrieben, dazwischen dünne. Sie tauchen auf und wieder ab
    static void Wurzeln(Netz N, Strecke T, Hindernis f, Rahmen R, Zufall z, int keim)
    {
        int stark = Mathf.Max(2, Mathf.RoundToInt(R.lang * .9f)); float dick = Mathf.Clamp(f.h * .55f, .06f, .10f), weit = R.breit + 1.1f;
        for (int k = 0; k < stark; k++)
        {
            float u = (k + .5f) * R.lang / stark + z.Z(-.25f, .25f), schraeg = z.Z(-.9f, .9f); int s = z.Ja(.5f) ? 1 : -1; var a = new Vector2(-s * weit * z.Z(.85f, 1.05f), Mathf.Clamp(u - schraeg, .1f, R.lang - .1f)); var b = new Vector2(s * weit * z.Z(.45f, 1), Mathf.Clamp(u + schraeg, .1f, R.lang - .1f)); float r = dick * z.Z(.8f, 1.1f);
            var mitte = Wurzel(N, R, a, b, r, keim++); for (int t = z.I(1, 3); t > 0; t--) { var ab = mitte[Mathf.Clamp((int)(mitte.Count * z.Z(.2f, .7f)), 0, mitte.Count - 1)]; float l = z.Z(.9f, 1.9f), w = z.Z(.35f, .9f) * (z.Ja(.5f) ? 1 : -1); Wurzel(N, R, ab, ab + new Vector2(s * Mathf.Cos(w), Mathf.Sin(w)) * l, r * z.Z(.45f, .65f), keim++); }
        }
        for (int k = Mathf.RoundToInt(R.lang * R.breit * .55f); k > 0; k--) { float w = z.Z(0, 6.28f), l = z.Z(.7f, 1.8f); var a = new Vector2(z.Z(-R.breit, R.breit), z.Z(.3f, R.lang - .3f)); Wurzel(N, R, a, a + new Vector2(Mathf.Cos(w), Mathf.Sin(w) * .8f) * l, z.Z(.022f, .042f), keim++); }
    }
    /// Eine Wurzel von a nach b (x = quer, y = längs), vorn dick, hinten dünn. Gibt ihren Verlauf zurück, damit Seitentriebe daran ansetzen
    static List<Vector2> Wurzel(Netz N, Rahmen R, Vector2 a, Vector2 b, float dick, int keim)
    {
        var weg = new List<Vector2>(); var p = new List<Vector3>(); var r = new List<float>(); float l = Mathf.Max(.2f, (b - a).magnitude); var senk = new Vector2(a.y - b.y, b.x - a.x) / l; int n = Mathf.Max(4, Mathf.CeilToInt(l / .13f));
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n, s = t * l, d = dick * (1 - .72f * Mathf.Pow(t, 1.4f)); var q = a + (b - a) * t + senk * (Weich(0, .6f, s) * ((Bewuchs.Rausch(s * .6f + keim * 3.7f, keim * 1.3f, 611) - .5f) * 1.1f + (Bewuchs.Rausch(s * 2.1f, keim * 2.1f, 612) - .5f) * .26f));
            float taucht = Weich(.25f, .55f, Bewuchs.Rausch(s * .9f + 11, keim * .77f, 613)), ende = Weich(0, .45f, s) * Weich(0, .45f, l - s), oben = Mathf.Lerp(-.5f * d, Mathf.Min(WURZEL_HOCH, d * .95f) * (.35f + .65f * taucht), ende);
            var o = R.Rille(q.x, q.y); o.y += oben - d * 1.06f; weg.Add(q); p.Add(o); r.Add(d);
        }
        Rohr(N, WURZEL, p, r, dick > .05f ? 9 : 6, keim * .61f, .11f, 2); return weg;
    }

    // ---------- Steine ----------
    /// Fertiger Stein aus dem Repertoire mit den Ecken seines feinsten Netzes, Mitte der Unterseite im Ursprung
    struct Brocken { public GameObject vorlage; public Vector3[] punkte; public float breit; public Standfuss fuss; }
    static Brocken[] Lade(string rep, float weite, Color ton)
    {
        var o = new List<Brocken>(); foreach (var v in HubSzenenBau.Sorten(rep, weite, -1, false, ton, .75f))
        {
            foreach (var m in v.GetComponentsInChildren<MeshRenderer>(true).SelectMany(x => x.sharedMaterials).Where(x => x && x.HasProperty("_SupportDecals")).Distinct()) if (m.GetFloat("_SupportDecals") > 0) { OhneAufkleber(m); HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m); }
            var fein = v.GetComponent<LODGroup>().GetLODs()[0].renderers[0].GetComponent<MeshFilter>(); var lage = v.transform.worldToLocalMatrix * fein.transform.localToWorldMatrix; var e = fein.sharedMesh.vertices; int schritt = Mathf.Max(1, e.Length / 2500);
            var p = e.Where((_, i) => i % schritt == 0).Select(q => lage.MultiplyPoint3x4(q)).ToArray(); if (p.Length == 0) continue; o.Add(new Brocken { vorlage = v, punkte = p, breit = Mathf.Max(.05f, Mathf.Max(p.Max(q => q.x) - p.Min(q => q.x), p.Max(q => q.z) - p.Min(q => q.z))), fuss = MotocrossNatur.Fussmass(v, true) });
        }
        if (o.Count == 0) throw new System.InvalidOperationException("Keine Steine aus " + rep); return o.ToArray();
    }
    /// In der Spur blanker, runder Stein: Reifen fahren das Moos ab, und breite bemooste Brocken, die nur 5 cm herausschauten, lagen da wie grüne Fladen. Moos wächst daneben
    static void Steine(Transform e, Strecke T, Hindernis f, Rahmen R, Zufall z, Brocken[] blank, Brocken[] moos)
    {
        var liegt = new List<Vector3>(); float weit = R.breit + 1.5f, flaeche = R.lang * 2 * weit;
        void Lege(int zahl, float von, float bis, float enge, bool schatten)
        {
            for (int versuch = 0, da = 0; versuch < zahl * 8 && da < zahl; versuch++)
            {
                float q = z.Z(-weit, weit), u = z.Z(.2f, R.lang - .2f), breit = Mathf.Lerp(von, bis, Mathf.Pow(z.Z(), 1.6f)); bool neben = Mathf.Abs(q) - breit * .55f > R.breit + .15f;
                // Große Steine sitzen auf den Buckeln, dasselbe Rauschen wie in Strecke.Hoehe
                if (schatten && !neben && Bewuchs.Rausch((f.s + u) * .5f, q * .5f, 73) < .45f) continue; if (liegt.Any(k => (k.x - q) * (k.x - q) + (k.y - u) * (k.y - u) < enge * (k.z + breit / 2) * (k.z + breit / 2))) continue;
                var b = z.Aus(neben ? moos : blank); float g = breit / b.breit, flach = neben ? z.Z(.8f, 1) : z.Z(.85f, 1.1f), yaw = z.Z(0, 360); var ort = R.Boden(q, u); if (neben) yaw = Schau(T, b, ort, yaw); var lage = Matrix4x4.TRS(new Vector3(ort.x, 0, ort.z), Quaternion.Euler(0, yaw, 0), new Vector3(g, g * flach, g)); float hoch = -1e9f; foreach (var p in b.punkte) { var w = lage.MultiplyPoint3x4(p); hoch = Mathf.Max(hoch, w.y - T.Sicht(w.x, w.z)); }
                float schaut = neben ? breit * z.Z(.22f, .42f) : Mathf.Min(STEIN_HOCH, breit * .32f) * z.Z(.75f, 1); ort.y = schaut - hoch; // der höchste Punkt schaut genau so weit heraus
                var o = HubSzenenBau.Setze("Stein", b.vorlage, ort, yaw, g, e); o.transform.localScale = new Vector3(g, g * flach, g); if (!schatten) foreach (var m in o.GetComponentsInChildren<MeshRenderer>(true)) m.shadowCastingMode = ShadowCastingMode.Off;
                liegt.Add(new(q, u, breit / 2)); da++;
            }
        }
        Lege(Mathf.Min(100, Mathf.RoundToInt(flaeche * .42f)), .30f, .85f, .72f, true); Lege(Mathf.Min(170, Mathf.RoundToInt(flaeche * 1.1f)), .16f, .42f, .8f, false);
    }

    /// Bemooste Steine zeigen ihre ebene, dunkle Seite dem Hang und nicht dem Fahrer
    static float Schau(Strecke T, Brocken b, Vector3 ort, float yaw) => b.fuss.rand is { Length: > 0 } ? Standfest.Drehung(T, ort.x, ort.z, b.fuss.schau, yaw, true) : yaw;
    /// Stein der Breite breit bei (q, u): Sein höchster Punkt schaut genau so weit aus dem Boden
    static void Stein(Transform e, Strecke T, Rahmen R, Brocken b, float q, float u, float breit, float flach, float yaw, float schaut)
    {
        float g = breit / b.breit; var ort = R.Boden(q, u); var lage = Matrix4x4.TRS(new Vector3(ort.x, 0, ort.z), Quaternion.Euler(0, yaw, 0), new Vector3(g, g * flach, g)); float hoch = -1e9f; foreach (var p in b.punkte) { var w = lage.MultiplyPoint3x4(p); hoch = Mathf.Max(hoch, w.y - T.Sicht(w.x, w.z)); }
        ort.y = schaut - hoch; HubSzenenBau.Setze("Stein", b.vorlage, ort, yaw, g, e).transform.localScale = new Vector3(g, g * flach, g);
    }
    /// Felsstufen: Platten in einer Reihe quer über den Trail, genau auf der Kante der Stufe. In der Spur nur knapp höher als der Boden, daneben kantiger
    static void Stufen(Transform e, Strecke T, Hindernis f, Rahmen R, Zufall z, Brocken[] blank)
    {
        for (int k = 0; k < f.n; k++) foreach (float hinten in new[] { 0f, .62f })
        {
            float kante = (k + (f.hinab ? 1 : 0)) * f.welle + (f.hinab ? -.55f - hinten : .55f + hinten); if (kante < .1f || kante > R.lang - .1f) continue;
            for (float q = -R.breit - .7f; q < R.breit + .7f;)
            {
                float breit = z.Z(.55f, 1.05f); bool neben = Mathf.Abs(q + breit * .4f) > R.breit + .2f; if (hinten == 0 || z.Ja(.6f)) Stein(e, T, R, z.Aus(blank), q + breit * .4f, kante + z.Z(-.10f, .10f), breit, z.Z(.55f, .85f), z.Z(0, 360), neben ? z.Z(.14f, .30f) : z.Z(.035f, .07f)); q += breit * .74f;
            }
        }
    }
    /// Bemooste Brocken dicht neben der Spur: Sie machen die Stelle schmal, ohne im Weg zu liegen
    static void Flanke(Transform e, Strecke T, Rahmen R, Zufall z, Brocken[] moos)
    {
        foreach (int s in new[] { -1, 1 }) for (float u = z.Z(.3f, 2); u < R.lang; u += z.Z(1.7f, 4.2f)) { float breit = z.Z(.6f, 1.25f), q = s * (R.breit + .45f + breit / 2 + z.Z(0, .5f)); var p = R.Boden(q, u); if (T.lat[T.Zelle(p.x, p.z)] < T.W + .45f + breit * .4f) continue; var b = z.Aus(moos); Stein(e, T, R, b, q, u, breit, z.Z(.8f, 1.1f), Schau(T, b, p, z.Z(0, 360)), breit * z.Z(.32f, .5f)); }
    }

    // ---------- Tore der Events ----------
    static Color Eventfarbe(ParkArt a) => a switch { ParkArt.Enduro => new(1, .52f, .08f), ParkArt.Punkte => new(.18f, .58f, .96f), ParkArt.Whip => new(.32f, .74f, .26f), _ => new(.93f, .20f, .13f) };
    static void Tore(Transform e, Strecke T)
    {
        var alle = ParkEvents.Alle.Where(x => ParkEvents.LinieVon(T, x) != null).ToArray(); if (alle.Length == 0) return; int reihen = Mathf.NextPowerOfTwo(alle.Length + 2); Tuchstoff(alle, reihen);
        Stoffe.Glatt(SEIL, "#b9a77f", .2f); Stoffe.Lit(SOCKEL, MotocrossNatur.Boden("fels_grau"), 1.4f, new(.78f, .78f, .76f), 0, .35f, 1.2f);
        // Wo schon ein Tor steht, kommt kein zweites hin: Die Zeitjagd fährt durch das Tor und das Ziel vom Steinbach
        var belegt = new HashSet<int>();
        for (int i = 0; i < alle.Length; i++)
        {
            var x = alle[i]; bool holz = x.art == ParkArt.Enduro;
            void Stelle(string name, float s, int bild, bool klein) { int p = T.Index(s); if (belegt.Add(p)) Tor(e, T, T.LinieBei(p), name + x.name, s, bild, reihen, holz, klein); }
            Stelle("Event-Tor ", ParkEvents.TorS(T, x), i, false); Stelle("Zieltor ", ParkEvents.ZielS(T, x), alle.Length, true);
            var weg = ParkEvents.Weg(T, x, out var kontrollen);
            foreach (int k in kontrollen) Stelle("Kontrollpunkt ", T.pts[weg[k]].s, alle.Length + 1, true);
        }
    }
    /// Zwei Pfosten, Querträger und Tuch, Durchfahrt 4 m hoch und frei. Enduro aus Rundholz, sonst Traversen. Das Zieltor ist dasselbe in schlank
    static void Tor(Transform e, Strecke T, Linie l, string name, float s, int bild, int reihen, bool holz, bool ziel)
    {
        var o = T.Ort(s, 0, out float yaw); o.y = T.Sicht(o.x, o.z); var quer = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw)); float Boden(float x) { var p = o + quer * x; return T.Sicht(p.x, p.z) - o.y; }
        // 1,5 m neben der Spur. Läuft dort schon eine andere Linie, rückt der Pfosten nach innen bis zur größten Lücke
        float Platz(int seite) { float gut = -99, da = 1.5f; for (float d = 1.5f; d > .45f; d -= .15f) { var p = o + quer * (seite * (l.Breite + d)); float frei = T.lat[T.Zelle(p.x, p.z)] - T.W; if (frei > gut + .2f) { gut = frei; da = d; } } return seite * (l.Breite + da); }
        float a = Platz(-1), b = Platz(1), m = (a + b) / 2, k = Mathf.Clamp((b - a - .5f) / 6.4f, .6f, 1.5f) * (ziel ? .72f : 1), tb = 6.4f * k, th = .8f * k, unten = Mathf.Max(0, Mathf.Max(Boden(a), Boden(b)) * .5f) + 4.3f, oben = unten + th + .22f; var N = new Netz();
        if (holz)
        {
            float r = ziel ? .10f : .145f; Rundholz(N, new(a - .45f, oben, 0), new(b + .45f, oben, 0), r * .95f, r * .8f, bild + 3); if (!ziel) Rundholz(N, new(a - .35f, unten - .12f, 0), new(b + .35f, unten - .12f, 0), r * .72f, r * .62f, bild + 9);
            foreach (float x in new[] { a, b })
            {
                float fuss = Boden(x); var kopf = new Vector3(x, oben + r + .22f, r * 1.7f); Rundholz(N, new(x, fuss - .7f, r * 1.7f), kopf, r * 1.1f, r * .9f, x);
                foreach (int v in new[] { -1, 1 }) if (!ziel) Rundholz(N, new(x, fuss - .3f, r * 1.7f + v * 1.05f), new(x, fuss + 2.3f, r * 1.7f + v * .12f), r * .62f, r * .55f, x + v);
                for (int i = 0; i < 4; i++) { float y = oben - .075f + i * .05f; N.Rohr(SEIL, new(x - .012f * i, y, r * 1.7f), new(x - .012f * i, y + .034f, r * 1.7f), r * 1.02f + .022f, -1, 14, true); }
                for (int i = 0; i < 3; i++) { float y = fuss + .5f + i * .22f; N.Rohr(TuchRand(ziel), new(x, y, r * 1.7f), new(x, y + .11f, r * 1.7f), r * 1.1f + .012f, -1, 14); }
            }
        }
        else
        {
            float r = ziel ? .11f : .17f; foreach (float x in new[] { a, b })
            {
                float fuss = Boden(x); Traverse(N, new(x, fuss - .3f, 0), new(x, oben + r, 0), Vector3.right, r); N.Kasten(SOCKEL, new(x, fuss + .06f, 0), new(ziel ? .7f : 1, .5f, ziel ? .8f : 1.3f), .04f);
                N.Kasten(TuchRand(ziel), new(x, fuss + 1.15f, 0), new(2 * r + .10f, 1.3f, 2 * r + .10f), .04f); // Prallschutz
            }
            Traverse(N, new(a - r, oben + r, 0), new(b + r, oben + r, 0), Vector3.up, r);
        }
        float x0 = m - tb / 2, x1 = m + tb / 2; Tuch(N, x0, x1, unten, unten + th, bild, reihen); int seile = ziel ? 4 : 6; for (int i = 0; i < seile; i++) { float x = Mathf.Lerp(x0 + .06f, x1 - .06f, i / (seile - 1f)); N.Rohr(SEIL, new(x, unten + th - .03f, 0), new(x, oben, 0), .008f, -1, 5); }
        var netz = N.AlsMesh(name, out var stoffe); netz.RecalculateUVDistributionMetrics(); MotocrossBau.Ding(name, e, MotocrossBau.Lege(netz), stoffe, o).transform.localRotation = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0);
    }
    static string TuchRand(bool ziel) => ziel ? "torband_weiss" : "torband_orange";
    /// Gitterträger von a nach b: vier Gurte und Streben auf allen Seiten. seite = eine Querrichtung, die andere ist immer z
    static void Traverse(Netz N, Vector3 a, Vector3 b, Vector3 seite, float r)
    {
        var tief = Vector3.forward; Vector3 E(int i) => (i == 0 || i == 3 ? -1 : 1) * r * seite + (i < 2 ? -1 : 1) * r * tief; for (int i = 0; i < 4; i++) N.Rohr(STAHL, a + E(i), b + E(i), .025f, -1, 8, true);
        int n = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(a, b) / (r * 2.6f))); for (int k = 0; k < n; k++) { var p = Vector3.Lerp(a, b, k / (float)n); var q = Vector3.Lerp(a, b, (k + 1f) / n); for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; N.Rohr(STAHL, p + E(k % 2 == 0 ? i : j), q + E(k % 2 == 0 ? j : i), .012f, -1, 5); } }
    }
    /// Leicht gewelltes Tuch, von beiden Seiten lesbar
    static void Tuch(Netz N, float x0, float x1, float y0, float y1, int bild, int reihen)
    {
        const int n = 20; float Z(float x) => .035f * Mathf.Sin(x * 1.9f + bild) + .018f * Mathf.Sin(x * 4.7f);
        foreach (int q in new[] { -1, 1 }) for (int i = 0; i < n; i++)
        {
            float t0 = i / (float)n, t1 = (i + 1f) / n, xa = q < 0 ? Mathf.Lerp(x0, x1, t0) : Mathf.Lerp(x1, x0, t0), xb = q < 0 ? Mathf.Lerp(x0, x1, t1) : Mathf.Lerp(x1, x0, t1), za = Z(xa) + q * .004f, zb = Z(xb) + q * .004f;
            var nn = new Vector3(-(zb - za) / (xb - xa), 0, 1).normalized * q; N.Flaeche(TUCH, new(xa, y0, za), new(xa, y1, za), new(xb, y1, zb), new(xb, y0, zb), nn, new Rect(t0, bild / (float)reihen, 1f / n, 1f / reihen));
        }
    }
    /// Alle Tücher in einem Bild, 2048 × 256 Punkte je Reihe: dunkler Stoff, außen Streifen in der Farbe des Events, in der Mitte der Name. Danach die Reihen „ZIEL“ mit Karos und „KONTROLLPUNKT“
    static void Tuchstoff(ParkEvent[] alle, int reihen)
    {
        const int B = 2048, Z = 256; int H = reihen * Z, zeilen = alle.Length + 2; string z = MotocrossBau.Aus + "/Texturen/event_tuecher.png"; var schrift = MotocrossPark.Schrift(alle.Select(x => x.name.ToUpperInvariant()).Append("ZIEL").Append("KONTROLLPUNKT").ToArray(), 1, reihen, B, 400, 1248, .99f); var o = new Color[B * H]; var hell = new Color(.95f, .94f, .90f);
        Parallel.For(0, H, y => { int nr = y / Z, v = y % Z; if (nr >= zeilen) return; bool ziel = nr == alle.Length; var farbe = ziel ? hell : Eventfarbe(nr < alle.Length ? alle[nr].art : ParkArt.Enduro); for (int x = 0; x < B; x++)
        {
            int rand = Mathf.Min(x, B - 1 - x); var c = new Color(.045f, .05f, .06f); if (ziel) { if (rand < 384) c = (rand / 64 + v / 64) % 2 == 0 ? hell : c; } else { float quer = rand - v * .5f + 40; int k = Mathf.FloorToInt(quer / 96); if (quer < 0 || k < 3 && quer - k * 96 < 68) c = farbe; }
            c = Color.Lerp(c, hell, schrift == null ? 0 : schrift[y * B + x] / 255f); if (v < 9 || v >= Z - 9 || rand < 9) c = farbe; // Saum
            float falten = .90f + .12f * Bewuchs.Rausch(x * .011f, v * .008f + nr * 9, 651), schmutz = Bewuchs.Rausch(x * .02f, v * .03f + nr * 5, 652) * (1 - v / (float)Z); c = Color.Lerp(c * falten, new Color(.36f, .28f, .20f), .32f * schmutz * schmutz); c *= (x / 2 + y / 2) % 2 == 0 ? 1 : .965f; c.a = 1; o[y * B + x] = c;
        } });
        Bild(z, o, B, H); Stoffe.Lit(TUCH, new Stoffe.Satz { farbe = Stoffe.Tex(z) }, 1, Color.white, 0, .28f); Stoffe.Glatt("torband_orange", "#e8781a", .42f); Stoffe.Glatt("torband_weiss", "#dedcd4", .42f);
    }
}
