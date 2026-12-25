using System;
using System.Collections.Generic;
using System.Linq;
using Mx;
using UnityEngine;
using UnityEngine.Rendering;

/// Netz des Fahrers: Rumpf, Arme und Beine sind je ein durchgehendes Netz mit Knochen, deshalb gibt es an Schulter, Ellbogen, Hüfte und Knie keine Lücken.
/// Gebaut wird gestreckt (y entlang des Glieds), Fahrer.cs beugt es. Gelenke stehen in Fahrer.cs
public static class MotocrossFahrer
{
    const float ARM_A = .295f, ARM_B = .285f, BEIN_A = .435f, BEIN_B = .40f; const int SEG = 28;
    static Vector4 R(float y, float x, float z, float v = 0) => new(y, x, z, v);
    static float Glocke(float v, float mitte, float breite) { v = (v - mitte) / breite; return Mathf.Exp(-v * v); }
    static float Weich(float a, float b, float v) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));
    /// Falten im Stoff: schräge, verschieden starke Wülste
    static float Falte(float w, float y, float dichte, float n) => (Mathf.Sin(y * dichte + 1.3f * Mathf.Sin(w + n) + .8f * Mathf.Sin(2 * w + n * 2.1f)) + .5f * Mathf.Sin(y * dichte * 1.7f + 1.9f * Mathf.Sin(w * 2 + n * 3) + n)) * .6f;

    static Transform Leer(string n, Transform e, Vector3 ort = default) { var o = new GameObject(n).transform; o.SetParent(e, false); o.localPosition = ort; return o; }
    static Renderer Haengen(string n, Transform wurzel, Haut h, Transform[] knochen, Matrix4x4[] ruhe)
    {
        var o = Leer(n, wurzel).gameObject; var r = o.AddComponent<SkinnedMeshRenderer>(); var m = h.AlsMesh(n, out var mats); m.bindposes = ruhe.Select(x => x.inverse).ToArray(); r.sharedMesh = MotocrossBau.Lege(m); r.bones = knochen; r.rootBone = wurzel; r.sharedMaterials = mats.Select(Stoffe.Hol).ToArray(); r.localBounds = new Bounds(new Vector3(0, .1f, .1f), new Vector3(2.4f, 2.6f, 2.4f)); return r;
    }

    // Halbmesser: Höhe, x, z, Versatz z. Rumpf ab Hüftmitte, Ärmel ab Schulter, Hosenbein ab Hüftgelenk
    static readonly Vector4[] BECKEN = { R(-.13f, .100f, .105f, -.030f), R(-.08f, .150f, .140f, -.030f), R(-.02f, .170f, .150f, -.026f), R(.045f, .152f, .126f, -.014f), R(.10f, .125f, .100f, -.004f) },
        TRIKOT = { R(.035f, .160f, .134f, -.012f), R(.065f, .170f, .142f, -.010f), R(.12f, .160f, .126f), R(.20f, .166f, .126f, .004f), R(.29f, .180f, .134f, .006f), R(.37f, .184f, .132f, .002f), R(.425f, .160f, .112f, -.006f), R(.47f, .110f, .088f, -.006f), R(.505f, .080f, .076f, .002f), R(.53f, .072f, .072f, .008f) },
        AERMEL = { R(-.13f, .056f, .060f), R(-.07f, .071f, .076f), R(0, .071f, .074f), R(.06f, .064f, .066f), R(.15f, .055f, .057f), R(.23f, .050f, .052f), R(.295f, .049f, .052f), R(.35f, .050f, .051f), R(.43f, .045f, .046f), R(.51f, .040f, .042f), R(.585f, .034f, .036f) },
        HOSE = { R(-.13f, .070f, .080f, -.01f), R(-.06f, .090f, .104f, -.006f), R(.03f, .097f, .110f), R(.10f, .096f, .106f), R(.20f, .088f, .097f), R(.31f, .077f, .086f), R(.39f, .071f, .081f, .004f), R(.435f, .069f, .082f, .008f), R(.49f, .066f, .076f, .002f), R(.55f, .062f, .072f, -.006f), R(.61f, .058f, .066f, -.010f) },
        SCHAFT = { R(.535f, .072f, .083f, -.008f), R(.58f, .073f, .085f, -.012f), R(.65f, .069f, .081f, -.014f), R(.72f, .058f, .069f, -.010f), R(.78f, .051f, .062f, -.004f), R(.835f, .049f, .060f, .002f), R(.87f, .046f, .056f, .004f) };

    public static Fahrer Baue(Motorrad r)
    {
        // Stoffe, die es sonst nirgends gibt; der Rest steht in MotocrossBau.Material
        Stoffe.Glatt("panzer", "#1b1d21", .5f); Stoffe.Glatt("panzer_hell", "#dfe1e3", .6f); Stoffe.Glatt("schnalle", "#3a3d42", .6f, .6f); Stoffe.Glatt("naht", "#23262b", .22f);
        var o = Leer("Fahrer", r.koerper); var f = o.gameObject.AddComponent<Fahrer>(); f.lenkung = r.lenkung; f.becken = Leer("Becken", o); f.torso = Leer("Torso", o, Fahrer.LENDE); f.brust = Leer("Brust", f.torso, Fahrer.BRUST); f.kopf = Leer("Kopf", f.brust, Fahrer.HALS);
        f.rumpf = new[] { Rumpf(o, f) }.Concat(Kopf(f.kopf)).ToArray(); f.arme = new[] { Arm(o, -1), Arm(o, 1) }; f.beine = new[] { Bein(o, -1), Bein(o, 1) }; Gegnerstoffe(r); return f;
    }

    /// Umgefärbte Stoffe für das Fahrerfeld (Laufzeit/Feld.cs): Kopien der Stoffe des Spielers mit eigenem Bild. Bilder: unity/werkzeuge/motocross-gegner.py
    static void Gegnerstoffe(Motorrad r)
    {
        var s = r.gameObject.AddComponent<Rivalenstoffe>(); string[] bilder = { "trikot", "aermel", "oberarm", "hose", "helm", "plastik" }; string ordner = MotocrossBau.Spiel + "/Texturen/gegner/";
        s.alt = bilder.Append("ocker").Select(Stoffe.Hol).ToArray();
        Material Kopie(string n, string von) { var x = Stoffe.Neu(n, "HDRP/Lit"); x.CopyPropertiesFromMaterial(Stoffe.Hol(von)); x.enableInstancing = true; return x; }
        s.saetze = Feld.FAHRER.Select(c =>
        {
            Texture2D Bild(string n) => Stoffe.Tex($"{ordner}{c.nummer}_{n}.jpg", klemmen: n != "plastik");
            var neu = bilder.Select(n => { var x = Kopie($"gegner_{c.nummer}_{n}", n); x.SetTexture("_BaseColorMap", Bild(n)); Stoffe.Fertig(x); return x; }).ToList();
            var akzent = Kopie($"gegner_{c.nummer}_akzent", "ocker"); akzent.SetColor("_BaseColor", Stoffe.Hex(c.akzent)); Stoffe.Fertig(akzent); neu.Add(akzent);
            return new Rivalenstoffe.Satz { nummer = c.nummer, neu = neu.ToArray(), schild = Stoffe.Lit($"gegner_{c.nummer}_schild", new Stoffe.Satz { farbe = Bild("nummer") }, 1, Color.white, 0, .55f) };
        }).ToArray();
        (s.schildVorn, s.ortVorn) = Schild(r, "lenkung", true); (s.schildSeite, s.ortSeite) = Schild(r, "rahmen", false);
    }

    /// Schneidet die weißen Schildflächen aus dem Motorrad aus und hebt sie 3 mm an. So folgt die Startnummer genau der Form
    static (Mesh, Transform) Schild(Motorrad r, string teil, bool vorn)
    {
        var f = r.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.name == teil); int unter = f ? Array.FindIndex(f.GetComponent<MeshRenderer>().sharedMaterials, m => m && m.name == "weiss") : -1; if (unter < 0) { Debug.LogWarning("FELD kein Schild gefunden an " + teil); return (null, null); }
        var p = f.sharedMesh.vertices; var n = f.sharedMesh.normals; var d = f.sharedMesh.GetTriangles(unter); List<Vector3> v = new(), no = new(); List<Vector2> u = new(); var t = new List<int>();
        for (int i = 0; i < d.Length; i += 3)
        {
            var N = (n[d[i]] + n[d[i + 1]] + n[d[i + 2]]).normalized; var m = (p[d[i]] + p[d[i + 1]] + p[d[i + 2]]) / 3; if (vorn ? N.z < .3f : Mathf.Abs(N.x) < .6f || N.x * m.x < 0) continue;
            for (int k = 0; k < 3; k++) { var q = p[d[i + k]]; t.Add(v.Count); v.Add(q + N * .003f); no.Add(n[d[i + k]]); u.Add(vorn ? new(.5f - (q.x - .012f) / .24f, (q.y - 1.05f) / .24f + .5f) : new((q.z + .56f) * Mathf.Sign(m.x) / .27f + .5f, (q.y - .81f) / .27f + .5f)); }
        }
        var g = new Mesh { name = "Startnummer " + teil }; g.SetVertices(v); g.SetNormals(no); g.SetUVs(0, u); g.SetTriangles(t, 0); g.RecalculateTangents(); g.RecalculateBounds(); g.UploadMeshData(false); return (MotocrossBau.Lege(g), f.transform);
    }

    static Renderer Rumpf(Transform o, Fahrer f)
    {
        float y1 = Fahrer.LENDE.y, y2 = y1 + Fahrer.BRUST.y, y3 = y2 + Fahrer.HALS.y; var h = new Haut { knochen = p => p.y < y1 + .09f ? (0, 1, Weich(y1 - .07f, y1 + .07f, p.y)) : p.y < y2 + .12f ? (1, 2, Weich(y2 - .09f, y2 + .09f, p.y)) : (2, 3, Weich(.515f, y3, p.y)) };
        var TB = new Rect(0, .22f, 1, .78f); h.Rohr("hose", BECKEN, SEG + 8, .012f, null, 2.3f, true, (w, y) => .003f * Falte(w, y, 95, 1));
        h.Rohr("trikot", TRIKOT, SEG + 12, .009f, null, 2.3f, false, (w, y) => (.0075f * Glocke(y, .085f, .06f) + .0030f * Glocke(y, .22f, .10f) + .0012f) * Falte(w, y, 120, 2) + .010f * Glocke(y, .37f, .05f) * Mathf.Pow(Mathf.Max(0, -Mathf.Sin(w)), 2) * Mathf.Abs(Mathf.Cos(w)) * 2, TB);
        h.Rohr("naht", new[] { R(.512f, .082f, .081f, .003f), R(.530f, .080f, .080f, .007f), R(.545f, .074f, .074f, .010f) }, SEG, .008f); h.Rohr("haut", new[] { R(.50f, .066f, .066f, .006f), R(.58f, .062f, .064f, .012f), R(.66f, .064f, .068f, .016f) }, SEG, .012f); // Kragen und Hals
        // Brustpanzer über dem Trikot: vorn zwei Schalen, hinten eine Schale mit der Startnummer, Gurte an der Seite, Kappen auf den Schultern
        const float V = Mathf.PI / 2, H = -Mathf.PI / 2; h.Platte("panzer", TRIKOT, 2.3f, V, .98f, .325f, .115f, .016f); foreach (int s in new[] { -1, 1 }) h.Platte("panzer_hell", TRIKOT, 2.3f, V + s * .43f, .33f, .345f, .075f, .024f); h.Platte("ocker", TRIKOT, 2.3f, V, .42f, .245f, .020f, .022f);
        h.Platte("panzer", TRIKOT, 2.3f, H, .98f, .315f, .135f, .014f); h.Platte("trikot", TRIKOT, 2.3f, H, .84f, .325f, .110f, .021f, null, TB); foreach (int s in new[] { -1, 1 }) h.Platte("naht", TRIKOT, 2.3f, s > 0 ? 0 : Mathf.PI, .72f, .235f, .016f, .009f);
        h.Rohr("naht", new[] { R(.028f, .168f, .143f, -.014f), R(.040f, .171f, .145f, -.013f), R(.052f, .168f, .143f, -.012f) }, SEG + 8, .008f, null, 2.3f); // Bund
        return Haengen("Rumpf", o, h, new[] { f.becken, f.torso, f.brust, f.kopf }, new[] { Matrix4x4.identity, Matrix4x4.Translate(Fahrer.LENDE), Matrix4x4.Translate(Fahrer.LENDE + Fahrer.BRUST), Matrix4x4.Translate(Fahrer.LENDE + Fahrer.BRUST + Fahrer.HALS) });
    }

    static Renderer[] Kopf(Transform kopf)
    {
        var h = Glb.Lies(MotocrossBau.Spiel + "/CCBY/helm.glb", true, null, n => n == "Object_4")[0]; var bb = h.mesh.bounds; float hs = .275f / bb.size.x; var hv = h.mesh.vertices; for (int i = 0; i < hv.Length; i++) hv[i] = (hv[i] - bb.center) * hs; h.mesh.vertices = hv; h.mesh.RecalculateBounds();
        var a = Leer("Helm", kopf, new(0, .085f, .035f)).gameObject; a.AddComponent<MeshFilter>().sharedMesh = MotocrossBau.Lege(h.mesh); var ra = a.AddComponent<MeshRenderer>(); ra.sharedMaterials = new[] { Stoffe.Hol("helm") };
        // Gesicht, Brille mit Rahmen, gewölbtem Glas, Nasenschutz und Band
        var g = new Haut { knochen = _ => (0, 0, 0) }; g.Rohr("haut", new[] { R(-.10f, .058f, .062f), R(0, .066f, .078f, .008f), R(.09f, .086f, .096f, .010f), R(.19f, .072f, .080f) }, 20, .02f);
        var brille = new[] { R(.030f, .092f, .118f, .014f), R(.10f, .100f, .126f, .014f), R(.17f, .092f, .118f, .010f) }; g.Platte("panzer", brille, 2.5f, Mathf.PI / 2, 1.00f, .100f, .048f, .016f); g.Platte("ocker", brille, 2.5f, Mathf.PI / 2, .93f, .100f, .042f, .021f); g.Platte("brille", brille, 2.5f, Mathf.PI / 2, .84f, .101f, .034f, .026f); g.Platte("panzer", brille, 2.5f, Mathf.PI / 2, .22f, .052f, .020f, .022f);
        var m = g.AlsMesh("Gesicht", out var mats); var b = Leer("Gesicht", kopf).gameObject; b.AddComponent<MeshFilter>().sharedMesh = MotocrossBau.Lege(m); var rb = b.AddComponent<MeshRenderer>(); rb.sharedMaterials = mats.Select(Stoffe.Hol).ToArray(); return new Renderer[] { ra, rb };
    }

    static Fahrer.Glied Arm(Transform o, int s)
    {
        string l = s < 0 ? " links" : " rechts"; var g = new Fahrer.Glied { s = s, a = ARM_A, b = ARM_B, wurzel = Leer("Schulter" + l, o), oben = Leer("Oberarm" + l, o), unten = Leer("Unterarm" + l, o), huelse = Leer("Stulpe" + l, o), ende = Leer("Hand" + l, o) };
        // Ruhelage: Hand gerade in Verlängerung des Unterarms, Handrücken zeigt wie der Ellbogen (+z)
        var stulpe = Matrix4x4.TRS(new(0, ARM_A + ARM_B, 0), Quaternion.LookRotation(Vector3.up, Vector3.forward), Vector3.one); var hand = stulpe * Matrix4x4.Translate(-Fahrer.HANDGELENK); var h = new Haut();
        h.knochen = p => p.y < .10f ? (0, 1, Weich(-.07f, .06f, p.y)) : (1, 2, Weich(ARM_A - .065f, ARM_A + .065f, p.y));
        h.Rohr("aermel", AERMEL, SEG, .008f, null, 2, true, (w, y) => (.0065f * Glocke(y, ARM_A - .01f, .075f) + .0045f * Glocke(y, .50f, .06f) + .0040f * Glocke(y, .06f, .05f) + .0012f) * Falte(w, y, 125, s + 3), new Rect(0, 1, 1, -.80f));
        const float AUSSEN = Mathf.PI / 2; h.Platte("panzer", AERMEL, 2, AUSSEN, .95f, ARM_A + .035f, .095f, .012f); h.Platte("panzer_hell", AERMEL, 2, AUSSEN, .62f, ARM_A + .060f, .045f, .020f); h.Platte("ocker", AERMEL, 2, AUSSEN, .5f, ARM_A - .015f, .018f, .019f); // Ellbogenschutz
        h.Platte("panzer", AERMEL, 2, AUSSEN, 1.05f, .035f, .070f, .013f); h.Platte("panzer_hell", AERMEL, 2, AUSSEN, .66f, .045f, .042f, .020f); // Schulterkappe

        // Handschuh: Stulpe mit Klettband, Mittelhand, Polster auf den Knöcheln, vier Finger um den Griff, Daumen von unten
        float z0 = ARM_A + ARM_B; h.knochen = p => (3, 4, Weich(z0 - .035f, z0 + .02f, p.y)); var MH = stulpe * Matrix4x4.TRS(default, Quaternion.Euler(90, 0, 0), new(1, 1, -1)); // y des Rohrs = Richtung Finger, z = Handrücken
        var mittel = new[] { R(-.070f, .043f, .044f), R(-.040f, .041f, .042f), R(-.018f, .035f, .034f), R(.004f, .034f, .029f, -.001f), R(.030f, .042f, .025f, -.001f), R(.060f, .0465f, .0225f, .001f), R(.084f, .046f, .019f, .003f), R(.098f, .043f, .013f, .003f) };
        h.Rohr("handschuh", mittel, SEG, .006f, MH, 2.5f, true, (w, y) => (.0022f * Glocke(y, 0, .025f) + .0006f) * Falte(w, y, 260, 5)); h.Rohr("naht", new[] { R(-.076f, .0425f, .0435f), R(-.071f, .0465f, .0475f), R(-.064f, .0465f, .0475f), R(-.059f, .043f, .044f) }, SEG, .004f, MH, 2.4f); h.Rohr("panzer", new[] { R(-.030f, .037f, .037f), R(-.026f, .0405f, .0405f), R(-.010f, .038f, .037f), R(-.006f, .034f, .033f) }, SEG, .004f, MH, 2.5f);
        h.Platte("oberarm", mittel, 2.5f, AUSSEN, 1.15f, .022f, .036f, .0052f, MH); h.Platte("ocker", mittel, 2.5f, AUSSEN, 1.0f, -.018f, .0075f, .0055f, MH); h.Platte("panzer", mittel, 2.5f, AUSSEN, 1.05f, .052f, .020f, .0060f, MH); h.Platte("panzer_hell", mittel, 2.5f, AUSSEN, .72f, .052f, .012f, .0085f, MH);
        h.knochen = _ => (4, 4, 0); for (int i = 0; i < 4; i++)
        {
            float x = (i - 1.5f) * .0218f, k = i is 0 or 3 ? .93f : 1; bool zeige = i == (s > 0 ? 0 : 3); Vector3 P(float grad, float rr, float dz = 0) => hand.MultiplyPoint3x4(new(x, Mathf.Sin(grad * Mathf.Deg2Rad) * rr, Mathf.Cos(grad * Mathf.Deg2Rad) * rr + dz)); float d = .0122f * k;
            var bahn = zeige ? new[] { P(118, .036f), P(84, .037f), P(52, .046f), P(30, .064f), P(14, .079f), P(3, .084f) } : new[] { P(118, .036f), P(82, .0375f), P(48, .036f), P(12, .032f), P(-28, .0305f), P(-68, .0295f), P(-104, .029f) };
            h.Schlauch("handschuh", bahn, zeige ? new[] { .9f * d, 1.12f * d, d, 1.02f * d, .9f * d, .74f * d } : new[] { .9f * d, 1.14f * d, d, 1.08f * d, .95f * d, .92f * d, .72f * d }); h.Kugel("panzer", P(78, .0445f), hand, new(.0088f, .0052f, .0105f), 25); h.Kugel("naht", zeige ? P(38, .066f) : P(28, .0425f), hand, new(.0078f, .0058f, .0095f), zeige ? 40 : 70);
        }
        { Vector3 P(float x, float y, float z) => hand.MultiplyPoint3x4(new(-s * x, y, z)); h.Schlauch("handschuh", new[] { P(.022f, .020f, -.062f), P(.044f, .006f, -.046f), P(.056f, -.014f, -.026f), P(.058f, -.028f, -.004f), P(.052f, -.029f, .016f), P(.046f, -.024f, .029f) }, new[] { .017f, .0165f, .0140f, .0130f, .0118f, .0090f }); }
        Haengen("Arm" + l, o, h, new[] { g.wurzel, g.oben, g.unten, g.huelse, g.ende }, new[] { Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.Translate(new(0, ARM_A, 0)), stulpe, hand }); return g;
    }

    static Fahrer.Glied Bein(Transform o, int s)
    {
        string l = s < 0 ? " links" : " rechts"; var g = new Fahrer.Glied { s = s, a = BEIN_A, b = BEIN_B, wurzel = Leer("Hüftgelenk" + l, o), oben = Leer("Oberschenkel" + l, o), unten = Leer("Unterschenkel" + l, o), ende = Leer("Fuß" + l, o) };
        const float K = BEIN_A, FUSS = BEIN_A + BEIN_B, VORN = Mathf.PI / 2; float aussen = s > 0 ? Mathf.PI : 0; var fuss = Matrix4x4.TRS(new(0, FUSS, 0), Quaternion.Euler(0, 0, 180), Vector3.one); // im Bein zeigt y nach unten, x ist deshalb gespiegelt
        var h = new Haut(); h.knochen = p => p.y < .14f ? (0, 1, Weich(-.09f, .09f, p.y)) : (1, 2, Weich(K - .075f, K + .075f, p.y));
        h.Rohr("hose", HOSE, SEG + 4, .009f, null, 2.15f, true, (w, y) => (.0070f * Glocke(y, K - .02f, .085f) * (1.2f - .7f * Mathf.Max(0, Mathf.Sin(w))) + .0055f * Glocke(y, .06f, .06f) + .0040f * Glocke(y, .53f, .04f) + .0014f) * Falte(w, y, 105, s + 7));
        h.Platte("panzer", HOSE, 2.15f, VORN, .92f, K + .010f, .105f, .011f); h.Platte("ocker", HOSE, 2.15f, VORN, .66f, K - .045f, .030f, .018f); h.Platte("panzer_hell", HOSE, 2.15f, VORN, .62f, K + .035f, .036f, .019f); // Knieschutz
        h.Platte("naht", HOSE, 2.15f, aussen + Mathf.PI, .8f, K - .02f, .12f, .004f); // Lederbesatz innen am Knie

        // Stiefel: Schaft mit Schienbeinschale, Wadenschutz und drei Schnallen, weich in den Fuß übergehend
        h.knochen = p => (2, 3, Weich(FUSS - .055f, FUSS + .045f, p.y)); h.Rohr("stiefel", SCHAFT, SEG + 4, .010f, null, 2.4f, true, (w, y) => .0035f * Glocke(y, FUSS - .015f, .035f) * Falte(w, y, 190, 4)); h.Rohr("naht", new[] { R(.522f, .071f, .082f, -.007f), R(.530f, .077f, .088f, -.008f), R(.548f, .077f, .089f, -.009f), R(.556f, .072f, .083f, -.009f) }, SEG, .006f, null, 2.4f);
        h.Platte("panzer_hell", SCHAFT, 2.4f, VORN, .82f, .660f, .092f, .013f); h.Platte("ocker", SCHAFT, 2.4f, VORN, .40f, .615f, .030f, .019f); h.Platte("panzer", SCHAFT, 2.4f, VORN, .40f, .705f, .032f, .018f); h.Platte("panzer", SCHAFT, 2.4f, -VORN, .80f, .650f, .080f, .009f); h.Platte("naht", SCHAFT, 2.4f, aussen + Mathf.PI, .60f, .655f, .095f, .007f);
        foreach (float y in new[] { .592f, .660f, .728f }) { h.Platte("panzer", SCHAFT, 2.4f, aussen + (s > 0 ? -.10f : .10f), 1.02f, y, .0105f, .0150f); h.Platte("schnalle", SCHAFT, 2.4f, aussen, .34f, y, .0145f, .0225f); h.Platte("ocker", SCHAFT, 2.4f, aussen + (s > 0 ? -.52f : .52f), .16f, y, .0080f, .0205f); }
        h.knochen = _ => (3, 3, 0); var FM = fuss * Matrix4x4.TRS(new(0, -.022f, 0), Quaternion.Euler(90, 0, 0), new(1, 1, -1)); // y des Rohrs = Richtung Zehen, z = Spann
        var fussR = new[] { R(-.082f, .034f, .040f), R(-.060f, .043f, .052f), R(-.020f, .047f, .060f), R(.030f, .046f, .056f, -.002f), R(.075f, .047f, .046f, -.011f), R(.115f, .050f, .039f, -.018f), R(.155f, .048f, .033f, -.022f), R(.190f, .038f, .026f, -.026f) }; h.Rohr("stiefel", fussR, SEG, .010f, FM, 2.6f);
        h.Platte("panzer", fussR, 2.6f, VORN, 1.15f, .158f, .040f, .006f, FM); h.Platte("panzer_hell", fussR, 2.6f, VORN, .8f, .062f, .040f, .008f, FM); h.Platte("panzer", fussR, 2.6f, VORN - (s > 0 ? -.35f : .35f), 1.15f, .072f, .0095f, .0130f, FM); h.Platte("schnalle", fussR, 2.6f, aussen, .42f, .072f, .013f, .012f, FM); h.Platte("panzer", fussR, 2.6f, aussen + Mathf.PI, .7f, -.030f, .034f, .006f, FM);
        var SM = fuss * Matrix4x4.TRS(new(0, -.082f, 0), Quaternion.Euler(90, 0, 0), new(1, 1, -1)); h.Rohr("sohle", new[] { R(-.090f, .036f, .010f), R(-.060f, .046f, .012f), R(0, .047f, .012f), R(.060f, .049f, .011f), R(.120f, .053f, .011f), R(.165f, .050f, .010f, .002f), R(.202f, .036f, .009f, .005f) }, SEG, .014f, SM, 3.2f); foreach (float z in new[] { -.070f, -.045f, .085f, .115f, .145f }) h.Rohr("sohle", new[] { R(z - .008f, .044f, .008f, -.011f), R(z + .008f, .044f, .008f, -.011f) }, 16, .02f, SM, 5);
        Haengen("Bein" + l, o, h, new[] { g.wurzel, g.oben, g.unten, g.ende }, new[] { Matrix4x4.identity, Matrix4x4.identity, Matrix4x4.Translate(new(0, K, 0)), fuss }); return g;
    }

    /// Baukasten für Netze mit Knochen: Rohre aus Querschnitten, aufgesetzte Platten, Schläuche. knochen sagt für jeden Punkt: Knochen a, Knochen b, Anteil b
    class Haut
    {
        public Func<Vector3, (int a, int b, float t)> knochen; readonly List<Vector3> v = new(); readonly List<Vector2> uv = new(); readonly List<BoneWeight> g = new(); readonly Dictionary<string, List<int>> t = new();
        static Vector4 Kurve(Vector4 a, Vector4 b, Vector4 c, Vector4 d, float q) => .5f * (2 * b + (c - a) * q + (2 * a - 5 * b + 4 * c - d) * q * q + (3 * b - a - 3 * c + d) * q * q * q);
        static Vector4 Ring(Vector4[] r, float y) { int i = 0; while (i < r.Length - 2 && y > r[i + 1].x) i++; Vector4 A(int k) => r[Mathf.Clamp(k, 0, r.Length - 1)]; var q = Kurve(A(i - 1), A(i), A(i + 1), A(i + 2), Mathf.Clamp01((y - r[i].x) / (r[i + 1].x - r[i].x))); q.x = y; return q; }
        static Vector3 Punkt(Vector4 q, float eckig, float w) { float c = Mathf.Cos(w), s = Mathf.Sin(w), e = 2 / eckig; return new(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e) * q.y, q.x, Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e) * q.z + q.w); }
        int Ecke(Vector3 p, Vector2 u) { v.Add(p); uv.Add(u); var (a, b, k) = knochen(p); k = Mathf.Clamp01(k); g.Add(new BoneWeight { boneIndex0 = k > .5f ? b : a, weight0 = Mathf.Max(k, 1 - k), boneIndex1 = k > .5f ? a : b, weight1 = Mathf.Min(k, 1 - k) }); return v.Count - 1; }
        void Gitter(string mat, int nu, int nv, bool um, Func<int, int, (Vector3, Vector2)> f)
        {
            int o = v.Count; for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) { var (p, u) = f(i, j); Ecke(p, u); } if (!t.TryGetValue(mat, out var l)) t[mat] = l = new();
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { int a = o + j * (nu + 1) + i, b = a + 1, c = a + nu + 1, d = c + 1; if (um) l.AddRange(new[] { a, b, c, b, d, c }); else l.AddRange(new[] { a, c, b, b, c, d }); }
        }
        /// ringe: Höhe y, Halbmesser x, Halbmesser z, Versatz z. schritt = Abstand der Zwischenringe, falte = Beule nach außen in Metern (Winkel, Höhe)
        public Haut Rohr(string mat, Vector4[] ringe, int seg, float schritt, Matrix4x4? M = null, float eckig = 2, bool zu = true, Func<float, float, float> falte = null, Rect? bild = null)
        {
            var m = M ?? Matrix4x4.identity; var b = bild ?? new Rect(0, 0, 1, 1); float y0 = ringe[0].x, y1 = ringe[^1].x; int n = Mathf.Max(2, Mathf.CeilToInt((y1 - y0) / schritt)); var r = new List<Vector4>(); for (int i = 0; i <= n; i++) r.Add(Ring(ringe, Mathf.Lerp(y0, y1, i / (float)n)));
            if (zu) { var a = r[0]; var e = r[^1]; float da = Mathf.Min(a.y, a.z) * .45f, de = Mathf.Min(e.y, e.z) * .45f; r.InsertRange(0, new[] { new Vector4(a.x - da, .0005f, .0005f, a.w), new(a.x - da * .8f, a.y * .55f, a.z * .55f, a.w), new(a.x - da * .35f, a.y * .87f, a.z * .87f, a.w) }); r.AddRange(new[] { new Vector4(e.x + de * .35f, e.y * .87f, e.z * .87f, e.w), new(e.x + de * .8f, e.y * .55f, e.z * .55f, e.w), new(e.x + de, .0005f, .0005f, e.w) }); }
            Gitter(mat, seg, r.Count - 1, m.determinant < 0, (i, j) => { float w = i % seg * Mathf.PI * 2 / seg; var q = r[j]; if (falte != null && q.x >= y0 && q.x <= y1) { float d = falte(w, q.x); q.y += d; q.z += d; } return (m.MultiplyPoint3x4(Punkt(q, eckig, w)), new(b.x + b.width * i / seg, b.y + b.height * Mathf.Clamp01((q.x - y0) / (y1 - y0)))); }); return this;
        }
        /// Gewölbte Platte auf einem Rohr: Mitte (Winkel, Höhe), halbe Breite im Winkel, halbe Höhe, Abstand vom Rohr. Der Rand läuft rund in den Stoff
        public Haut Platte(string mat, Vector4[] ringe, float eckig, float winkel, float breite, float mitte, float hoch, float dick, Matrix4x4? M = null, Rect? bild = null)
        {
            const int NU = 16, NV = 10; var m = M ?? Matrix4x4.identity; var B = bild ?? new Rect(0, 0, 1, 1); float y0 = ringe[0].x, y1 = ringe[^1].x; static float Rand(float k) { k = k * 2 - 1; return Mathf.Sign(k) * (1 - Mathf.Pow(1 - Mathf.Abs(k), 1.7f)); }
            Gitter(mat, NU, NV, m.determinant < 0, (i, j) =>
            {
                float a = Rand(i / (float)NU), b = Rand(j / (float)NV), e = Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)), h = dick * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow(e, 9))) - .003f, w = winkel + breite * a * Mathf.Sqrt(1 - .30f * b * b), y = mitte + hoch * b * Mathf.Sqrt(1 - .30f * a * a);
                var q = Ring(ringe, y); q.y += h; q.z += h; return (m.MultiplyPoint3x4(Punkt(q, eckig, w)), new(Mathf.Repeat(w / (Mathf.PI * 2), 1), B.y + B.height * (y - y0) / (y1 - y0)));
            }); return this;
        }
        /// Runder Schlauch durch Punkte mit eigenem Halbmesser je Punkt (Finger)
        public Haut Schlauch(string mat, Vector3[] p, float[] r, int seg = 12)
        {
            const int F = 4; var o = new List<Vector4>(); Vector4 A(int k) { k = Mathf.Clamp(k, 0, p.Length - 1); return new(p[k].x, p[k].y, p[k].z, r[k]); } for (int i = 0; i < p.Length - 1; i++) for (int k = 0; k < F; k++) o.Add(Kurve(A(i - 1), A(i), A(i + 1), A(i + 2), k / (float)F)); o.Add(A(p.Length - 1)); Vector3 P(int i) { var q = o[Mathf.Clamp(i, 0, o.Count - 1)]; return new(q.x, q.y, q.z); }
            var dreh = new List<Quaternion>(); var alt = Quaternion.FromToRotation(Vector3.up, P(1) - P(0)); for (int i = 0; i < o.Count; i++) { alt = Quaternion.FromToRotation(alt * Vector3.up, P(i + 1) - P(i - 1)) * alt; dreh.Add(alt); } int n = o.Count; // zwei runde Kappenringe an der Spitze
            Gitter(mat, seg, n + 1, false, (i, j) => { int k = Mathf.Min(j, n - 1); float w = i % seg * Mathf.PI * 2 / seg, rr = o[k].w * (j < n ? 1 : j == n ? .72f : .01f), vor = j < n ? 0 : j == n ? .62f : .92f; return (P(k) + dreh[k] * new Vector3(Mathf.Cos(w) * rr, vor * o[k].w, Mathf.Sin(w) * rr), new(i / (float)seg, j / (n + 1f))); }); return this;
        }
        public Haut Kugel(string mat, Vector3 ort, Matrix4x4 lage, Vector3 r, float nick) { var M = Matrix4x4.Translate(ort) * Matrix4x4.Rotate(Quaternion.LookRotation(lage.MultiplyVector(Vector3.forward), lage.MultiplyVector(Vector3.up)) * Quaternion.Euler(nick, 0, 0)); const int N = 8; Gitter(mat, 12, N, false, (i, j) => { float a = Mathf.PI * j / N, w = i % 12 * Mathf.PI / 6, s = Mathf.Max(.01f, Mathf.Sin(a)); return (M.MultiplyPoint3x4(new(Mathf.Cos(w) * s * r.x, -Mathf.Cos(a) * r.y, Mathf.Sin(w) * s * r.z)), new(i / 12f, j / (float)N)); }); return this; }

        public Mesh AlsMesh(string name, out string[] mats)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(v); m.SetUVs(0, uv); m.subMeshCount = t.Count; mats = t.Keys.ToArray(); int i = 0; foreach (var l in t.Values) m.SetTriangles(l, i++, false); m.boneWeights = g.ToArray(); m.RecalculateNormals();
            var n = m.normals; var gleich = new Dictionary<Vector3Int, Vector3>(); Vector3Int S(Vector3 p) => Vector3Int.RoundToInt(p * 20000); for (int k = 0; k < n.Length; k++) { gleich.TryGetValue(S(v[k]), out var q); gleich[S(v[k])] = q + n[k]; } for (int k = 0; k < n.Length; k++) n[k] = gleich[S(v[k])].normalized; m.normals = n; m.RecalculateTangents(); m.RecalculateBounds(); return m; // Naht glätten
        }
    }
}
