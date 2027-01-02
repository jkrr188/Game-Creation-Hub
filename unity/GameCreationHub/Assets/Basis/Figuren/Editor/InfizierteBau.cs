using System.Collections.Generic;
using System.IO;
using System.Linq;
using Figur;
using Kampf;
using UnityEditor;
using UnityEngine;

/// Baut die drei Infizierten als Vorlagen „Resources/Figuren/{infiziert,infiziert_laeufer,infiziert_brocken}“: Netz mit drei Fernstufen,
/// Knochen, Trefferzonen, Ragdoll-Gelenke, je drei Kleidungsvarianten. Vor dem Szenenbau aufrufen: InfizierteBau.Baue()
/// Läuft FigurenBau.Baue() im selben Bau, dann davor: Es legt sonst seinen eigenen „infiziert“ an dieselbe Stelle.
/// Körper und Texturen macht Basis/Figuren/Modellbau~/infizierte.py (MakeHuman, CC0).
public static class InfizierteBau
{
    const string QUELLE = "Assets/Basis/Figuren/Modelle/Infizierte/", AUS = "Assets/Erzeugt/Infizierte", VORLAGEN = "Assets/Erzeugt/Figuren/Resources/Figuren";
    static readonly (string typ, string datei, InfiziertHaltung.Art art, float dick, float gross)[] TYPEN =
    {
        ("infiziert", "infiziert", InfiziertHaltung.Art.Schlurfer, 1, 1), ("infiziert_laeufer", "laeufer", InfiziertHaltung.Art.Laeufer, .94f, 1), ("infiziert_brocken", "brocken", InfiziertHaltung.Art.Brocken, 1.32f, 1.14f),
    };
    static readonly string[] KLEIDER = { "a", "b", "c" };
    /// Bildhöhe (Anteil), ab der die nächste Stufe kommt: etwa 9 m, 28 m, 250 m bei 60° Blickwinkel
    static readonly float[] WECHSEL = { .27f, .075f, .006f };
    static NetzLager lager;

    [MenuItem("Nachtflut/Infizierte bauen")]
    public static void Baue()
    {
        // Stoffe gehören gerade dem Spiel, das baut: Ziel umstellen und danach zurückgeben
        string vorher = Stoffe.Aus;
        Stoffe.Aus = AUS;
        try
        {
            foreach (var o in new[] { AUS + "/Texturen", AUS + "/Materialien", VORLAGEN }) Directory.CreateDirectory(o);
            AssetDatabase.Refresh();
            AssetDatabase.DeleteAsset(AUS + "/Netze.asset");
            lager = ScriptableObject.CreateInstance<NetzLager>();
            AssetDatabase.CreateAsset(lager, AUS + "/Netze.asset");
            foreach (var t in TYPEN)
            {
                var o = Eine(t.typ, t.datei, t.art, t.dick);
                o.transform.localScale = Vector3.one * t.gross;
                PrefabUtility.SaveAsPrefabAsset(o, $"{VORLAGEN}/{t.typ}.prefab", out bool gut);
                Object.DestroyImmediate(o);
                if (!gut) Debug.LogError("INFIZIERTE Vorlage nicht gespeichert: " + t.typ);
            }
            EditorUtility.SetDirty(lager);
            AssetDatabase.SaveAssets();
            Debug.Log($"INFIZIERTE ok: {TYPEN.Length} Vorlagen mit je {KLEIDER.Length} Varianten in {VORLAGEN}");
        }
        finally { Stoffe.Aus = vorher; }
    }

    static Material Stoff(string datei, string variante)
    {
        string q = QUELLE + datei + "_";
        var s = new Stoffe.Satz { farbe = Stoffe.Tex(q + variante + "_farbe.jpg", klemmen: true), normal = Stoffe.Tex(q + "normal.jpg", normal: true, klemmen: true) };
        // Quelle: R Schatten, G Rauheit, B Metall. HDRP: R Metall, G Schatten, A Glätte
        s.maske = Stoffe.Maske("inf_" + datei, $"{AUS}/Texturen/{datei}_maske.png", () =>
        {
            var p = Stoffe.Pixel(q + "orm.jpg", out int w, out int h);
            for (int i = 0; i < p.Length; i++) p[i] = new Color32(0, p[i].r, 0, (byte)(255 - p[i].g));
            return (p, w, h);
        });
        return Stoffe.Lit($"inf_{datei}_{variante}", s, 1, null, 0, 1, 1.1f, x =>
        {
            x.SetFloat("_Metallic", 0);
            // Trübe Augen fangen Restlicht: nur ein Schimmer, aber er verrät sie im Dunkeln
            Stoffe.Leuchtet(x, new Color(.82f, .95f, .80f), 260, Stoffe.Tex(q + "leucht.jpg", klemmen: true, max: 512));
        });
    }

    static GameObject Eine(string typ, string datei, InfiziertHaltung.Art art, float dick)
    {
        var q = Glb.Haut($"{QUELLE}{datei}.glb");
        var wurzel = new GameObject(typ) { layer = Ebene.KOERPER };
        // Reihenfolge zählt: GetComponent<Koerper>() muss den lebenden Körper finden, nicht die Leiche
        var k = wurzel.AddComponent<InfiziertKoerper>();
        var m = wurzel.AddComponent<Figur.Mensch>();
        k.typ = m.typ = typ;
        k.art = art;
        k.leiche = m;
        var mass = k.masse = m.masse = new Masse();
        var knochen = k.knochen = m.knochen = new Transform[Masse.N];
        for (int i = 0; i < Masse.N; i++)
        {
            string n = ((K)i).ToString();
            n = char.ToLower(n[0]) + n.Substring(1);
            int e = Masse.ELTERN[i];
            mass.ab[i] = q.Hol(n).ort;
            mass.ort[i] = mass.ab[i] + (e < 0 ? Vector3.zero : mass.ort[e]);
            knochen[i] = Leer(n, e < 0 ? wurzel.transform : knochen[e], mass.ab[i]);
        }
        mass.griffL = q.Hol("griffL").ort;
        mass.griffDrehL = q.Hol("griffL").dreh;
        mass.griffR = q.Hol("griffR").ort;
        mass.griffDrehR = q.Hol("griffR").dreh;
        mass.augen = q.Hol("augen").ort;
        k.augen = m.augen = Leer("augen", knochen[(int)K.Kopf], mass.augen);

        k.kleider = KLEIDER.Select(v => Stoff(datei, v)).ToArray();
        var stufen = k.stufen = m.stufen = new SkinnedMeshRenderer[3];
        for (int s = 0; s < 3; s++)
        {
            var netz = q.netze[q.Hol($"{datei}_{s}").netz];
            AssetDatabase.AddObjectToAsset(netz, lager);
            var o = Leer("netz" + s, wurzel.transform, Vector3.zero).gameObject;
            o.layer = Ebene.KOERPER;
            var r = stufen[s] = o.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = netz;
            r.bones = q.knochen.Select(n => System.Array.Find(knochen, x => x.name == q.knoten[n].name)).ToArray();
            r.rootBone = knochen[0];
            r.sharedMaterial = k.kleider[0];
            r.quality = s == 0 ? SkinQuality.Bone4 : SkinQuality.Bone2;
            r.updateWhenOffscreen = false;
            r.localBounds = new Bounds(new Vector3(0, 0, .1f), new Vector3(2.4f, 2.4f, 2.4f));
        }
        Zonen(m, dick);

        var lod = m.lod = wurzel.AddComponent<LODGroup>();
        lod.fadeMode = LODFadeMode.CrossFade;
        lod.animateCrossFading = true;
        lod.SetLODs(Enumerable.Range(0, 3).Select(s => new LOD(WECHSEL[s], new Renderer[] { stufen[s] })).ToArray());
        lod.localReferencePoint = new Vector3(0, .95f, 0);
        lod.size = 1.9f;
        m.enabled = false; // erst der Tod weckt ihn
        return wurzel;
    }

    static Transform Leer(string name, Transform eltern, Vector3 ort)
    {
        var t = new GameObject(name).transform;
        t.SetParent(eltern, false);
        t.localPosition = ort;
        return t;
    }

    // ---------- Trefferzonen und Ragdoll (wie Figur.Werkstatt.Zonen, Maße für bloße Körper ohne Ausrüstung) ----------
    static void Zonen(Figur.Mensch m, float dick)
    {
        float g = m.masse.ort[(int)K.Kopf].y / 1.625f;
        var teile = new List<Rigidbody>();
        var rollen = new List<Knochenrolle>();

        Rigidbody Teil(K k, float masse, Zone zone, Knochenrolle rolle)
        {
            var t = m.knochen[(int)k].gameObject;
            t.layer = Ebene.TREFFER;
            var r = t.AddComponent<Rigidbody>();
            r.mass = masse * dick;
            r.isKinematic = true;
            r.useGravity = false;
            t.AddComponent<Trefferzone>().zone = zone;
            teile.Add(r);
            rollen.Add(rolle);
            return r;
        }
        void Kasten(Rigidbody r, Vector3 mitte, Vector3 groesse) { var c = r.gameObject.AddComponent<BoxCollider>(); c.center = mitte; c.size = groesse; }
        void Kapsel(Rigidbody r, Vector3 bis, float radius, Zone zone)
        {
            var c = Leer("zone", r.transform, bis / 2);
            c.localRotation = Quaternion.FromToRotation(Vector3.up, bis);
            c.gameObject.layer = Ebene.TREFFER;
            var k = c.gameObject.AddComponent<CapsuleCollider>();
            k.radius = radius;
            k.height = bis.magnitude + radius * 1.2f;
            c.gameObject.AddComponent<Trefferzone>().zone = zone;
        }
        void Gelenk(Rigidbody r, Rigidbody an, Vector3 achse, Vector3 schwung, float tief, float hoch, float seit, float quer)
        {
            var j = r.gameObject.AddComponent<CharacterJoint>();
            j.connectedBody = an;
            j.anchor = Vector3.zero;
            j.axis = achse;
            j.swingAxis = schwung;
            j.lowTwistLimit = new SoftJointLimit { limit = tief };
            j.highTwistLimit = new SoftJointLimit { limit = hoch };
            j.swing1Limit = new SoftJointLimit { limit = seit };
            j.swing2Limit = new SoftJointLimit { limit = quer };
            j.enableProjection = true;
            j.enablePreprocessing = false;
            j.enableCollision = false;
        }

        var becken = Teil(K.Becken, 14, Zone.Rumpf, Knochenrolle.Rumpf);
        Kasten(becken, new Vector3(0, -.01f, 0) * g, new Vector3(.31f * dick, .22f, .22f * dick) * g);
        var brust = Teil(K.Brust, 23, Zone.Rumpf, Knochenrolle.Rumpf);
        Kasten(brust, new Vector3(0, .07f, .02f) * g, new Vector3(.33f * dick, .52f, .25f * dick) * g);
        Gelenk(brust, becken, Vector3.right, Vector3.forward, -45, 25, 25, 25);
        var kopf = Teil(K.Kopf, 5.5f, Zone.Kopf, Knochenrolle.Kopf);
        var kugel = kopf.gameObject.AddComponent<SphereCollider>();
        kugel.center = new Vector3(0, .055f, .015f) * g;
        kugel.radius = .125f * g;
        Gelenk(kopf, brust, Vector3.right, Vector3.forward, -45, 35, 35, 35);
        foreach (bool l in new[] { true, false })
        {
            K oa = l ? K.OberarmL : K.OberarmR, ua = oa + 1, os = l ? K.OberschenkelL : K.OberschenkelR, us = os + 1;
            Vector3 e = m.masse.ab[(int)ua], h = m.masse.ab[(int)ua + 1], kn = m.masse.ab[(int)us], fu = m.masse.ab[(int)us + 1];
            var a = Teil(oa, 2.8f, Zone.Arm, Knochenrolle.Arm);
            Kapsel(a, e, .055f * dick * g, Zone.Arm);
            Gelenk(a, brust, Vector3.up, Vector3.forward, -80, 70, 75, 70);
            var u = Teil(ua, 2.4f, Zone.Arm, Knochenrolle.Arm);
            Kapsel(u, h + h.normalized * .10f, .046f * dick * g, Zone.Arm);
            Gelenk(u, a, Vector3.Cross(e, h).normalized, e.normalized, -95, 40, 8, 12); // Ruhelage ist schon gebeugt, beugen zählt minus
            var b = Teil(os, 8.5f, Zone.Bein, Knochenrolle.Bein);
            Kapsel(b, kn, .078f * dick * g, Zone.Bein);
            Gelenk(b, becken, Vector3.right, Vector3.forward, -25, 95, 32, 20);
            var w = Teil(us, 5, Zone.Bein, Knochenrolle.Bein);
            Kapsel(w, fu, .057f * dick * g, Zone.Bein);
            var fz = w.gameObject.AddComponent<BoxCollider>();
            fz.center = fu + new Vector3(0, -.045f, .06f) * g;
            fz.size = new Vector3(.10f, .09f, .27f) * g;
            Gelenk(w, b, Vector3.right, Vector3.forward, -125, 0, 4, 4);
        }
        m.teile = teile.ToArray();
        m.rollen = rollen.ToArray();
    }
}
