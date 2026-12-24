using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kampf;
using UnityEditor;
using UnityEngine;

/// Kurzer Name für die Spiele-Bauer: FigurenBau.Baue()
public static class FigurenBau { public static void Baue() => Figur.Werkstatt.Baue(); }

namespace Figur
{
    /// Baut aus den GLB-Dateien in Basis/Figuren/Modelle je Typ eine Vorlage „Resources/Figuren/<typ>“: Netz mit drei Fernstufen,
    /// Knochen, Waffe, Schild, Trefferzonen, Ragdoll-Gelenke. Vor dem Bau eines Shooters aufrufen: FigurenBau.Baue()
    public static class Werkstatt
    {
        const string QUELLE = "Assets/Basis/Figuren/Modelle/", AUS = "Assets/Erzeugt/Figuren", VORLAGEN = AUS + "/Resources/Figuren";
        static readonly (string typ, string waffe)[] TYPEN = { ("soldat", "gewehr"), ("sturm", "mp"), ("schwer", "mg"), ("schild", "pistole"), ("schuetze", "langgewehr"), ("infiziert", null), ("mara", null) };
        /// Bildhöhe (Anteil), ab der auf die nächste Stufe gewechselt wird: etwa 10 m, 35 m, 250 m bei 60° Blickwinkel
        static readonly float[] WECHSEL = { .16f, .045f, .006f };
        static NetzLager lager;
        static Glb.Modell waffen;
        static Material waffenStoff, glas, blitz;

        [MenuItem("Häuserkampf/Figuren bauen")]
        public static void Baue()
        {
            // Stoffe gehören gerade dem Spiel, das baut: Ziel umstellen und danach zurückgeben
            string vorher = Stoffe.Aus;
            Stoffe.Aus = AUS;
            try
            {
                foreach (var o in new[] { "Texturen", "Materialien", "Resources/Figuren" }) Directory.CreateDirectory($"{AUS}/{o}");
                AssetDatabase.Refresh();
                AssetDatabase.DeleteAsset(AUS + "/Netze.asset");
                lager = ScriptableObject.CreateInstance<NetzLager>();
                AssetDatabase.CreateAsset(lager, AUS + "/Netze.asset");
                var webart = Webart();
                waffenStoff = Stoff("waffen", null, 1500);
                glas = Stoffe.Glatt("figur_glas", "#5c7a8c", .94f, 0, x => Stoffe.Durchsichtig(x, .30f));
                blitz = Blitz();
                waffen = Glb.Haut(QUELLE + "waffen.glb");
                foreach (var n in waffen.netze) AssetDatabase.AddObjectToAsset(n, lager);
                foreach (var (typ, waffe) in TYPEN)
                {
                    var o = Eine(typ, waffe, webart);
                    PrefabUtility.SaveAsPrefabAsset(o, $"{VORLAGEN}/{typ}.prefab", out bool gut);
                    Object.DestroyImmediate(o);
                    if (!gut) Debug.LogError("FIGUR Vorlage nicht gespeichert: " + typ);
                }
                EditorUtility.SetDirty(lager);
                AssetDatabase.SaveAssets();
                Debug.Log($"FIGUREN ok: {TYPEN.Length} Vorlagen in {VORLAGEN}");
            }
            finally { Stoffe.Aus = vorher; }
        }

        // ---------- Stoffe ----------
        static Material Stoff(string name, Texture2D webart, float nits)
        {
            string q = QUELLE + name + "_";
            var s = new Stoffe.Satz { farbe = Stoffe.Tex(q + "farbe.jpg", klemmen: true), normal = Stoffe.Tex(q + "normal.jpg", normal: true, klemmen: true) };
            // Quelle: R Schatten, G Rauheit, B Metall. HDRP: R Metall, G Schatten, B Gewicht der Webart, A Glätte
            s.maske = Stoffe.Maske(name, $"{AUS}/Texturen/{name}_maske.png", () =>
            {
                var p = Stoffe.Pixel(q + "orm.jpg", out int w, out int h);
                for (int i = 0; i < p.Length; i++)
                {
                    var c = p[i];
                    float stoff = Mathf.InverseLerp(168, 205, c.g) * (1 - c.b / 255f);
                    p[i] = new Color32(c.b, c.r, (byte)(stoff * 255), (byte)(255 - c.g));
                }
                return (p, w, h);
            });
            return Stoffe.Lit("figur_" + name, s, 1, null, 0, 1, 1, x =>
            {
                if (webart)
                {
                    x.SetTexture("_DetailMap", webart);
                    x.SetTextureScale("_DetailMap", Vector2.one * 70);
                    x.SetFloat("_LinkDetailsWithBase", 0);
                    x.SetFloat("_DetailAlbedoScale", .55f);
                    x.SetFloat("_DetailNormalScale", .9f);
                    x.SetFloat("_DetailSmoothnessScale", .5f);
                }
                if (File.Exists(q + "leucht.jpg")) Stoffe.Leuchtet(x, Color.white, nits, Stoffe.Tex(q + "leucht.jpg", klemmen: true, max: 512));
            });
        }

        /// Leinwandbindung für alle Stoffe: R Farbe, G Normale Y, B Glätte, A Normale X (HDRP-Detailkarte)
        static Texture2D Webart() => Stoffe.Maske("webart", AUS + "/Texturen/webart.png", () =>
        {
            const int N = 256, FADEN = 16;
            var hoehe = new float[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float u = x / (float)FADEN, v = y / (float)FADEN;
                bool kette = ((int)u + (int)v) % 2 == 0;
                float quer = Mathf.Sin((kette ? u % 1 : v % 1) * Mathf.PI), laengs = Mathf.Sin((kette ? v % 1 : u % 1) * Mathf.PI);
                hoehe[y * N + x] = quer * (.45f + .55f * laengs);
            }
            var p = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float H(int a, int b) => hoehe[(b + N) % N * N + (a + N) % N];
                var n = new Vector3((H(x - 1, y) - H(x + 1, y)) * 1.6f, (H(x, y - 1) - H(x, y + 1)) * 1.6f, 1).normalized;
                float h = H(x, y);
                byte B(float w) => (byte)Mathf.Clamp(w * 255, 0, 255);
                p[y * N + x] = new Color32(B(.30f + .30f * h), B(n.y * .5f + .5f), B(.42f + .12f * h), B(n.x * .5f + .5f));
            }
            return (p, N, N);
        });

        /// Stern für das Aufblitzen des Zielfernrohrs, additiv
        static Material Blitz()
        {
            string pfad = AUS + "/Texturen/glanz.png";
            var stern = Stoffe.Maske("glanz", pfad, () =>
            {
                const int N = 128;
                var p = new Color32[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x + .5f) / N * 2 - 1, v = (y + .5f) / N * 2 - 1, r = Mathf.Sqrt(u * u + v * v), rand = Mathf.Clamp01(1 - r);
                    float k = Mathf.Exp(-r * r * 60) + .35f * Mathf.Exp(-r * 7) + .6f * (Mathf.Exp(-Mathf.Abs(v) * 70) + Mathf.Exp(-Mathf.Abs(u) * 70)) * rand * rand;
                    byte b = (byte)(Mathf.Clamp01(k * Mathf.Min(1, rand * 4)) * 255);
                    p[y * N + x] = new Color32(b, b, b, 255);
                }
                return (p, N, N);
            });
            var m = Stoffe.Neu("figur_blitz", "HDRP/Unlit");
            m.SetFloat("_SurfaceType", 1);
            m.SetFloat("_BlendMode", 1);
            m.SetFloat("_ZWrite", 0);
            m.SetFloat("_DoubleSidedEnable", 1);
            m.SetColor("_UnlitColor", Color.black);
            m.SetFloat("_UseEmissiveIntensity", 0);
            m.SetColor("_EmissiveColor", Color.white * 20000);
            m.SetTexture("_EmissiveColorMap", stern);
            Stoffe.Fertig(m);
            return m;
        }

        // ---------- Eine Figur ----------
        static GameObject Eine(string typ, string waffe, Texture2D webart)
        {
            var q = Glb.Haut($"{QUELLE}{typ}.glb");
            var stoff = Stoff(typ, webart, typ == "infiziert" ? 1200 : 4000);
            var wurzel = new GameObject(typ) { layer = Ebene.KOERPER };
            var m = wurzel.AddComponent<Mensch>();
            m.typ = typ;
            var mass = m.masse = new Masse();
            m.knochen = new Transform[Masse.N];
            for (int i = 0; i < Masse.N; i++)
            {
                string n = ((K)i).ToString();
                n = char.ToLower(n[0]) + n.Substring(1);
                int e = Masse.ELTERN[i];
                mass.ab[i] = q.Hol(n).ort;
                mass.ort[i] = mass.ab[i] + (e < 0 ? Vector3.zero : mass.ort[e]);
                var t = m.knochen[i] = new GameObject(n).transform;
                t.SetParent(e < 0 ? wurzel.transform : m.knochen[e], false);
                t.localPosition = mass.ab[i];
            }
            mass.griffL = q.Hol("griffL").ort;
            mass.griffDrehL = q.Hol("griffL").dreh;
            mass.griffR = q.Hol("griffR").ort;
            mass.griffDrehR = q.Hol("griffR").dreh;
            mass.augen = q.Hol("augen").ort;
            m.augen = Leer("augen", m.knochen[(int)K.Kopf], mass.augen);

            // Netz mit Fernstufen
            var stufen = new List<Renderer>[] { new(), new(), new() };
            m.stufen = new SkinnedMeshRenderer[3];
            for (int s = 0; s < 3; s++)
            {
                var k = q.Hol($"{typ}_{s}");
                var netz = q.netze[k.netz];
                AssetDatabase.AddObjectToAsset(netz, lager);
                var o = new GameObject("netz" + s) { layer = Ebene.KOERPER };
                o.transform.SetParent(wurzel.transform, false);
                var r = m.stufen[s] = o.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = netz;
                r.bones = q.knochen.Select(n => m.knochen[System.Array.FindIndex(m.knochen, x => x.name == q.knoten[n].name)]).ToArray();
                r.rootBone = m.knochen[0];
                r.sharedMaterials = q.mats[k.netz].Select(x => x == "glas" ? glas : stoff).ToArray();
                r.quality = SkinQuality.Bone4;
                r.updateWhenOffscreen = false;
                r.localBounds = new Bounds(new Vector3(0, 0, .1f), new Vector3(2.2f, 2.3f, 2.2f));
                stufen[s].Add(r);
            }

            if (waffe != null)
            {
                m.waffe = Ding(waffe, wurzel.transform, stufen);
                int nr = waffen.Nr(waffe);
                Vector3 Ort(string n) => waffen.knoten.First(k => k.eltern == nr && k.name == n).ort;
                m.muendung = Leer("muendung", m.waffe, Ort("muendung"));
                mass.vorn = Ort("vorn");
                mass.magazin = Ort("magazin");
                mass.art = waffe == "pistole" ? Waffenart.Pistole : Waffenart.Gewehr;
                (mass.stuetze, mass.visier) = waffe switch { "mp" => (-.268f, .098f), "mg" => (-.283f, .100f), "langgewehr" => (-.310f, .112f), _ => (-.260f, .098f) };
                m.waffe.localPosition = new Vector3(.2f, 1.1f, .3f);
            }
            if (typ == "schuetze")
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.name = "glanz";
                g.transform.SetParent(m.waffe, false);
                g.transform.localPosition = new Vector3(0, .112f, .225f);
                var r = g.GetComponent<MeshRenderer>();
                r.sharedMaterial = blitz;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                m.glanz = g.transform;
                g.SetActive(false);
            }
            if (typ == "schild")
            {
                mass.schild = true;
                m.schild = Ding("schild", wurzel.transform, stufen);
                m.schild.localPosition = new Vector3(0, 1.1f, .47f);
                var z = Leer("schildzone", m.schild, Vector3.zero).gameObject;
                z.layer = Ebene.TREFFER;
                var r = z.AddComponent<Rigidbody>();
                r.isKinematic = true;
                r.useGravity = false;
                var c = z.AddComponent<BoxCollider>();
                c.center = new Vector3(0, 0, -.045f);
                c.size = new Vector3(.60f, 1.24f, .10f);
                z.AddComponent<Trefferzone>().zone = Zone.Schild;
                m.schildKasten = c;
            }
            Zonen(m, typ);

            var lod = m.lod = wurzel.AddComponent<LODGroup>();
            lod.fadeMode = LODFadeMode.CrossFade;
            lod.animateCrossFading = true;
            lod.SetLODs(Enumerable.Range(0, 3).Select(s => new LOD(WECHSEL[s], stufen[s].ToArray())).ToArray());
            lod.localReferencePoint = new Vector3(0, .95f, 0);
            lod.size = 1.9f;
            return wurzel;
        }

        static Transform Leer(string name, Transform eltern, Vector3 ort)
        {
            var t = new GameObject(name).transform;
            t.SetParent(eltern, false);
            t.localPosition = ort;
            return t;
        }

        /// Waffe oder Schild: feinstes Netz am Teil selbst, die anderen Stufen als Kinder
        static Transform Ding(string name, Transform eltern, List<Renderer>[] stufen)
        {
            Transform erstes = null;
            for (int s = 0; s < 3; s++)
            {
                var k = waffen.Hol(s == 0 ? name : $"{name}_{s}");
                var t = Leer(s == 0 ? "ding_" + name : "stufe" + s, s == 0 ? eltern : erstes, Vector3.zero);
                t.gameObject.layer = Ebene.KOERPER;
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = waffen.netze[k.netz];
                var r = t.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterials = waffen.mats[k.netz].Select(_ => waffenStoff).ToArray();
                stufen[s].Add(r);
                if (s == 0) erstes = t;
            }
            return erstes;
        }

        // ---------- Trefferzonen und Ragdoll ----------
        static void Zonen(Mensch m, string typ)
        {
            var o = m.masse.ort;
            float g = o[(int)K.Kopf].y / 1.625f, dick = typ == "schwer" ? 1.22f : typ == "schild" ? 1.12f : 1;
            var teile = new List<Rigidbody>();
            var rollen = new List<Knochenrolle>();

            Rigidbody Teil(K k, float masse, Zone zone, Knochenrolle rolle)
            {
                var t = m.knochen[(int)k].gameObject;
                t.layer = Ebene.TREFFER;
                var r = t.AddComponent<Rigidbody>();
                r.mass = masse;
                r.isKinematic = true;
                r.useGravity = false;
                t.AddComponent<Trefferzone>().zone = zone;
                teile.Add(r);
                rollen.Add(rolle);
                return r;
            }
            void Kasten(Rigidbody r, Vector3 mitte, Vector3 groesse) { var c = r.gameObject.AddComponent<BoxCollider>(); c.center = mitte; c.size = groesse; }
            // Kapsel liegt immer entlang einer Hauptachse; schräge Glieder bekommen einen gedrehten Kinderknoten
            void Kapsel(Rigidbody r, Vector3 von, Vector3 bis, float radius, Zone zone)
            {
                var c = Leer("zone", r.transform, (von + bis) / 2);
                c.localRotation = Quaternion.FromToRotation(Vector3.up, bis - von);
                c.gameObject.layer = Ebene.TREFFER;
                var k = c.gameObject.AddComponent<CapsuleCollider>();
                k.radius = radius;
                k.height = (bis - von).magnitude + radius * 1.2f;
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

            var becken = Teil(K.Becken, 15, Zone.Rumpf, Knochenrolle.Rumpf);
            Kasten(becken, new Vector3(0, -.01f, 0) * g, new Vector3(.34f * dick, .22f, .24f * dick) * g);
            var brust = Teil(K.Brust, 27, Zone.Rumpf, Knochenrolle.Rumpf);
            Kasten(brust, new Vector3(0, .07f, .045f) * g, new Vector3(.36f * dick, .52f, .33f * dick) * g);
            Gelenk(brust, becken, Vector3.right, Vector3.forward, -45, 25, 25, 25);
            var kopf = Teil(K.Kopf, 6, Zone.Kopf, Knochenrolle.Kopf);
            var kugel = kopf.gameObject.AddComponent<SphereCollider>();
            kugel.center = new Vector3(0, .055f, .015f) * g;
            kugel.radius = (typ is "schwer" or "schild" ? .150f : .130f) * g;
            Gelenk(kopf, brust, Vector3.right, Vector3.forward, -45, 35, 35, 35);
            foreach (var s in new[] { "L", "R" })
            {
                bool l = s == "L";
                K oa = l ? K.OberarmL : K.OberarmR, ua = oa + 1, os = l ? K.OberschenkelL : K.OberschenkelR, us = os + 1;
                Vector3 e = m.masse.ab[(int)ua], h = m.masse.ab[(int)ua + 1], kn = m.masse.ab[(int)us], fu = m.masse.ab[(int)us + 1];
                var a = Teil(oa, 3, Zone.Arm, Knochenrolle.Arm);
                Kapsel(a, Vector3.zero, e, .060f * dick * g, Zone.Arm);
                Gelenk(a, brust, Vector3.up, Vector3.forward, -80, 70, 75, 70);
                var u = Teil(ua, 2.6f, Zone.Arm, Knochenrolle.Arm);
                Kapsel(u, Vector3.zero, h + h.normalized * .10f, .050f * dick * g, Zone.Arm);
                // Ruhelage hat den Ellenbogen schon 46° gebeugt. Die Grenzwerte zählen entgegen der Drehrichtung (wie im Ragdoll-Assistenten von Unity): beugen ist minus
                Gelenk(u, a, Vector3.Cross(e, h).normalized, e.normalized, -95, 40, 8, 12);
                var b = Teil(os, 9, Zone.Bein, Knochenrolle.Bein);
                Kapsel(b, Vector3.zero, kn, .085f * dick * g, Zone.Bein);
                Gelenk(b, becken, Vector3.right, Vector3.forward, -25, 95, 32, 20);
                var w = Teil(us, 5.5f, Zone.Bein, Knochenrolle.Bein);
                Kapsel(w, Vector3.zero, fu, .062f * dick * g, Zone.Bein);
                var fz = w.gameObject.AddComponent<BoxCollider>();
                fz.center = fu + new Vector3(0, -.045f, .06f) * g;
                fz.size = new Vector3(.10f, .09f, .27f) * g;
                Gelenk(w, b, Vector3.right, Vector3.forward, -125, 0, 4, 4);
            }
            m.teile = teile.ToArray();
            m.rollen = rollen.ToArray();
        }
    }
}
