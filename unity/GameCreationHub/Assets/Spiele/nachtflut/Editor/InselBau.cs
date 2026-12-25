using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Nachtflut
{
    /// Baut die Funkinsel: Boden, Meer, Mast, Schuppen, Steg, Pflanzen, Licht für Abend und Nacht, Bodennebel. Orte aus Daten/nachtflut/insel.json, Form aus InselForm.
    /// Zum Greifen für das Spiel (Kinder von „Insel“): „Boot“, „Feuer“, „Batterie b1…b3“, „Relais 1…3“ (aus), „Impulslicht“ (aus),
    /// „Abend“ und „Nacht“ (umschalten mit Inselwetter.Stelle). Bringt Sonne, Mond, Himmel und Nebel selbst mit: danach kein Stimmung.Baue mehr aufrufen
    public static class InselBau
    {
        const string AUS = "Assets/Erzeugt/Nachtflut/Insel", HIER = "Assets/Spiele/nachtflut", DATEN = "Assets/Daten/nachtflut/insel.json";
        static readonly Color WARM = new(1, .66f, .34f), GLUT = new(1, .46f, .14f);
        static JObject D;
        static Transform insel;

        static Vector3 V(JToken t) => new((float)t[0], (float)t[1], (float)t[2]);
        static Vector3 Boden(float x, float z, float tief = 0) => new(x, InselForm.Hoehe(x, z) - tief, z);

        public static Transform Baue(Transform welt)
        {
            // Der gemeinsame Baukasten merkt sich Stoffe je Bau: eigenen Ordner benutzen und danach alles zurückstellen
            string altAus = Stoffe.Aus, altCC0 = Stoffe.CC0Ordner;
            var altM = new Dictionary<string, Material>(Stoffe.m);
            var altS = new Dictionary<string, Stoffe.Satz>(Stoffe.saetze);
            try
            {
                Stoffe.Neustart(AUS, "Assets/Spiele/haeuserkampf/CC0");
                InselModelle.Neustart();
                D = File.Exists(DATEN) ? JObject.Parse(File.ReadAllText(DATEN)) : new JObject();
                if (!D.HasValues) Debug.LogWarning("INSEL Daten fehlen, baue nach InselForm: " + DATEN);
                insel = new GameObject("Insel").transform;
                insel.SetParent(welt, false);
                Material();
                Gelaende();
                var meer = Wasser();
                Gebautes();
                Bewuchs();
                Grenze();
                Wetter(meer);
                new GameObject("Küstenton").AddComponent<Kuestenton>().transform.SetParent(insel, false);
                Fotos();
                AssetDatabase.SaveAssets();
                return insel;
            }
            finally
            {
                Stoffe.Aus = altAus;
                Stoffe.CC0Ordner = altCC0;
                Stoffe.m.Clear();
                foreach (var x in altM) Stoffe.m[x.Key] = x.Value;
                Stoffe.saetze.Clear();
                foreach (var x in altS) Stoffe.saetze[x.Key] = x.Value;
            }
        }

        // ---------- Stoffe ----------
        static void Material()
        {
            var holz = Stoffe.Bib("aussen", "holz_fassade");
            Stoffe.Lit("holz", holz, 2.6f, new Color(1.15f, 1.12f, 1.05f), 0, .32f, 1.2f);
            Stoffe.Lit("holz_alt", holz, 2.4f, new Color(.92f, .98f, 1), 0, .28f, 1.3f);
            Stoffe.Lit("kohle", holz, 1.4f, new Color(.16f, .15f, .14f), 0, .25f, 1.4f, x => Stoffe.Leuchtet(x, new Color(1, .22f, .03f), 6));
            Stoffe.Lit("blech", Stoffe.Bib("aussen", "wellblech"), 1.4f, new Color(.62f, .64f, .62f), 0, .6f);
            Stoffe.Lit("rost", Stoffe.Bib("aussen", "rost"), 1, new Color(.8f, .75f, .7f), 0, .5f);
            Stoffe.Lit("beton", Stoffe.Bib("stadt", "beton_roh"), 2, new Color(.72f, .73f, .70f), 0, .5f);
            Stoffe.Lit("stein", MotocrossNatur.Boden("fels_grau"), 1.2f, new Color(.7f, .7f, .7f), 0, .5f);
            Stoffe.Glatt("stahl", "#4b5052", .42f, .75f);
            Stoffe.Glatt("kabel", "#15171a", .4f);

            Stoffe.Glatt("gelb", "#a87a1e", .35f);
            Stoffe.Glatt("lampe", "#ffd9a0", .5f, 0, x => Stoffe.Leuchtet(x, WARM, 2600));
            Stoffe.Glatt("rot", "#5a0a08", .7f, 0, x => Stoffe.Leuchtet(x, new Color(1, .05f, .02f), 0));
            Stoffe.Glatt("relais", "#1f6a3a", .6f, 0, x => Stoffe.Leuchtet(x, new Color(.15f, 1, .45f), 900));
        }

        static GameObject Setze(string name, Netz n, Transform eltern, Vector3 ort, float yaw = 0, bool schatten = true)
        {
            var m = InselTeile.AlsMesh(n, name, out var mats);
            return Setze(name, InselModelle.Lege(m), mats.Select(Stoffe.Hol).ToArray(), eltern, ort, yaw, schatten);
        }
        static GameObject Setze(string name, Mesh m, Material[] mats, Transform eltern, Vector3 ort, float yaw = 0, bool schatten = true)
        {
            var o = new GameObject(name);
            o.transform.SetParent(eltern, false);
            o.transform.localPosition = ort;
            o.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            o.AddComponent<MeshFilter>().sharedMesh = m;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = schatten ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return o;
        }
        static void Kasten(GameObject o, Vector3 mitte, Vector3 mass) { var b = o.AddComponent<BoxCollider>(); b.center = mitte; b.size = mass; }

        static Flackern Licht(string name, Transform eltern, Vector3 ort, Color farbe, float candela, float weite, Flackern.Art art, bool schatten = false)
        {
            var o = new GameObject(name);
            o.transform.SetParent(eltern, false);
            o.transform.localPosition = ort;
            o.AddHDLight(LightType.Point);
            var l = o.GetComponent<Light>();
            l.color = farbe;
            l.lightUnit = LightUnit.Candela;
            l.intensity = candela;
            l.range = weite;
            l.shadows = schatten ? LightShadows.Soft : LightShadows.None;
            var h = o.GetComponent<HDAdditionalLightData>();
            h.fadeDistance = 90;
            h.volumetricDimmer = 1.4f; // Lichthof im Nebel
            if (schatten)
            {
                h.EnableShadows(true);
                h.SetShadowResolutionOverride(true);
                h.SetShadowResolution(256);
            }
            var f = o.AddComponent<Flackern>();
            f.art = art;
            return f;
        }

        // ---------- Boden ----------
        static void Gelaende()
        {
            const float WEIT = 52;
            const int N = 208, T = 4; // Raster .5 m, 4 × 4 Stücke
            string p = AUS + "/Texturen/inselmaske.png";
            const int A = 640;
            var px = new Color32[A * A];
            for (int j = 0; j < A; j++) for (int i = 0; i < A; i++)
            {
                var g = InselForm.Grund(((i + .5f) / A * 2 - 1) * WEIT, ((j + .5f) / A * 2 - 1) * WEIT);
                px[j * A + i] = new Color32((byte)(g.x * 255), (byte)(g.y * 255), (byte)(g.z * 255), 255);
            }
            var bild = new Texture2D(A, A, TextureFormat.RGBA32, false, true);
            bild.SetPixels32(px);
            File.WriteAllBytes(p, bild.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(bild);
            AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            var w = Color.white;
            const float FELS = 3.2f;
            var stoff = Stoffe.Schichten("boden", Stoffe.Tex(p, linear: true, klemmen: true),
                (MotocrossNatur.Boden("wiese"), 2.4f, new Color(.52f, .64f, .42f), 0, .5f, 1),
                (MotocrossNatur.Boden("lehm_fest"), 2.6f, new Color(.70f, .68f, .66f), 0, .62f, 1),
                (Stoffe.Bib("gelaende", "sand"), 2.2f, new Color(.72f, .70f, .66f), 0, .55f, 1),
                (MotocrossNatur.Boden("fels_grau"), FELS, new Color(.42f, .44f, .46f), 0, .62f, 1.3f));
            // Klippen von drei Seiten belegen, sonst zieht sich der Fels in die Länge
            stoff.SetFloat("_UVBase3", 5);
            stoff.SetFloat("_TexWorldScale3", 1 / FELS);
            stoff.SetTextureScale("_BaseColorMap3", Vector2.one);
            Stoffe.Fertig(stoff);

            var e = new GameObject("Gelände").transform;
            e.SetParent(insel, false);
            for (int b = 0; b < T; b++) for (int a = 0; a < T; a++)
            {
                const int K = N / T;
                var v = new Vector3[(K + 1) * (K + 1)];
                var n = new Vector3[v.Length];
                var u = new Vector2[v.Length];
                var u1 = new Vector2[v.Length];
                var c = new Color32[v.Length];
                for (int j = 0; j <= K; j++) for (int i = 0; i <= K; i++)
                {
                    float x = ((a * K + i) / (float)N * 2 - 1) * WEIT, z = ((b * K + j) / (float)N * 2 - 1) * WEIT;
                    int k = j * (K + 1) + i;
                    v[k] = Boden(x, z);
                    n[k] = InselForm.Normale(x, z);
                    u[k] = new Vector2(x, z);
                    u1[k] = new Vector2(x / WEIT, z / WEIT) * .5f + Vector2.one * .5f;
                    c[k] = new Color32(255, 255, 255, 255);
                }
                var t = new List<int>(K * K * 6);
                for (int j = 0; j < K; j++) for (int i = 0; i < K; i++)
                {
                    int k = j * (K + 1) + i;
                    if (v[k].y <= InselForm.GRUND && v[k + K + 2].y <= InselForm.GRUND && v[k].sqrMagnitude > 2500) continue;
                    t.AddRange(new[] { k, k + K + 1, k + K + 2, k, k + K + 2, k + 1 });
                }
                if (t.Count == 0) continue;
                var m = new Mesh { name = $"Boden {a}{b}", vertices = v, normals = n, uv = u, uv2 = u1, colors32 = c };
                m.triangles = t.ToArray();
                m.RecalculateTangents();
                m.RecalculateBounds();
                var o = Setze(m.name, InselModelle.Lege(m), new[] { stoff }, e, default);
                o.AddComponent<MeshCollider>().sharedMesh = m;
                o.isStatic = true;
            }
        }

        // ---------- Meer ----------
        static Meer Wasser()
        {
            const string T = HIER + "/Texturen/";
            // Zweites Wellenbild als Detail-Normale: HDRP liest Normal-X aus Alpha und Normal-Y aus Grün
            string fein = AUS + "/Texturen/wellen_fein.png";
            if (!File.Exists(fein))
            {
                var q = Stoffe.Pixel(T + "wellen_normal.png", out int w, out int h);
                for (int i = 0; i < q.Length; i++) q[i] = new Color32(128, q[i].g, 128, q[i].r);
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
                t.SetPixels32(q);
                File.WriteAllBytes(fein, t.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(fein);
            }
            var stoff = Stoffe.Lit("meer", new Stoffe.Satz { normal = Stoffe.Tex(T + "wellen_normal.png", normal: true) }, 6.5f, new Color(.010f, .022f, .026f), 0, .93f, .34f, x =>
            {
                x.SetTexture("_DetailMap", Stoffe.Tex(fein, linear: true));
                x.SetTextureScale("_DetailMap", Vector2.one / 2.3f);
                x.SetFloat("_LinkDetailsWithBase", 0);
                x.SetFloat("_DetailNormalScale", .30f);
                x.SetFloat("_DetailAlbedoScale", 0);
                x.SetFloat("_DetailSmoothnessScale", 0);
            });

            const int S = 168, R = 36;
            var v = new List<Vector3>();
            var u = new List<Vector2>();
            var tri = new List<int>();
            for (int j = 0; j <= R; j++)
            {
                float k = j / (float)R, r = 27 + 24 * k + 69 * k * k * k;
                for (int i = 0; i <= S; i++)
                {
                    float w = i * 2 * Mathf.PI / S, x = Mathf.Sin(w) * r, z = Mathf.Cos(w) * r;
                    v.Add(new Vector3(x, 0, z));
                    u.Add(new Vector2(x, z));
                }
            }
            for (int j = 0; j < R; j++) for (int i = 0; i < S; i++)
            {
                int a = j * (S + 1) + i, b = a + S + 1;
                tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            Mesh Netzt(string name)
            {
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v);
                m.SetUVs(0, u);
                m.SetNormals(v.Select(_ => Vector3.up).ToArray());
                m.SetTriangles(tri, 0);
                m.RecalculateTangents();
                m.bounds = new Bounds(default, new Vector3(3000, 6, 3000));
                return m;
            }
            var nah = Setze("Meer", InselModelle.Lege(Netzt("meer nah")), new[] { stoff }, insel, new Vector3(0, InselForm.MEER, 0), 0, false);
            // Fernes Wasser: ruhiger Ring bis zum Horizont, gleicher Stoff
            v.Clear(); u.Clear(); tri.Clear();
            for (int j = 0; j <= 5; j++) for (int i = 0; i <= S; i++)
            {
                float r = 120 * Mathf.Pow(12.5f, j / 5f), w = i * 2 * Mathf.PI / S;
                v.Add(new Vector3(Mathf.Sin(w) * r, 0, Mathf.Cos(w) * r));
                u.Add(new Vector2(v[^1].x, v[^1].z));
                if (j == 5 || i == S) continue;
                int a = j * (S + 1) + i, b = a + S + 1;
                tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            var fern = Setze("Meer fern", InselModelle.Lege(Netzt("meer fern")), new[] { stoff }, insel, new Vector3(0, InselForm.MEER, 0), 0, false);

            // Schaumkante: Band entlang der Wasserlinie, am Strand breit, an den Klippen schmal
            Stoffe.Lit("schaum", new Stoffe.Satz { farbe = Stoffe.Tex(T + "schaum.png") }, 1, Color.white, 0, .55f, 1, x =>
            {
                x.SetFloat("_Metallic", 0);
                Stoffe.Durchsichtig(x, .8f);
                x.SetFloat("_TransparentDepthPrepassEnable", 0);
            });
            v.Clear(); u.Clear(); tri.Clear();
            float lauf = 0;
            Vector3 vor = default;
            const int U = 360;
            for (int i = 0; i <= U; i++)
            {
                float w = i % U * 2 * Mathf.PI / U, x = Mathf.Sin(w), z = Mathf.Cos(w), r = 27;
                while (r < 52 && InselForm.Hoehe(x * r, z * r) > InselForm.MEER) r += .1f;
                var kante = new Vector3(x * r, 0, z * r);
                if (i > 0) lauf += Mathf.Min(1.2f, Vector3.Distance(vor, kante));
                vor = kante;
                float st = InselForm.Strand(x * 31, z * 31), innen = Mathf.Lerp(.35f, 1.5f, st), aussen = Mathf.Lerp(1.5f, 3.2f, st);
                for (int k = 0; k <= 5; k++)
                {
                    float t = k / 5f, q = r + Mathf.Lerp(aussen, -innen, t), y = Mathf.Max(InselForm.MEER + .045f + .05f * (1 - t), InselForm.Hoehe(x * q, z * q) + .03f);
                    v.Add(new Vector3(x * q, Mathf.Min(y, InselForm.MEER + .5f), z * q));
                    u.Add(new Vector2(lauf / 6.5f, t * 1.15f));
                }
                if (i == U) break;
                for (int k = 0; k < 5; k++) { int a = i * 6 + k, b = a + 6; tri.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
            }
            var schaum = Setze("Schaumkante", InselModelle.Lege(Netzt("schaum")), new[] { Stoffe.Hol("schaum") }, insel, default, 0, false);
            var meer = nah.AddComponent<Meer>();
            meer.flaeche = nah.GetComponent<MeshFilter>();
            meer.schaum = schaum.GetComponent<MeshRenderer>();
            // Der ferne Ring zieht mit: gleicher Stoff, eigene Lage ist nicht nötig, weil er unbewegt im Dunst liegt
            fern.isStatic = true;
            return meer;
        }

        // ---------- Gebautes ----------
        static void Gebautes()
        {
            float hoch = (float?)D["mast"]?["hoehe"] ?? 12;
            var mast = Setze("Mast", InselTeile.Mast(hoch), insel, D["mast"] is { } mq ? V(mq["ort"]) : default);
            Kasten(mast, new Vector3(0, .7f, 0), new Vector3(1.8f, 1.4f, 1.8f));
            Kasten(mast, new Vector3(0, hoch / 2, 0), new Vector3(.9f, hoch, .9f));
            foreach (float w in InselTeile.ANKER) Kasten(mast, new Vector3(Mathf.Sin(w * Mathf.Deg2Rad), .02f, Mathf.Cos(w * Mathf.Deg2Rad)) * 8.3f + Vector3.up * .1f, new Vector3(.6f, .5f, .6f));
            for (int i = 0; i < 3; i++)
            {
                float y = 3.4f + i * 3;
                var ring = Setze("Relais " + (i + 1), InselTeile.Relais(y, hoch), mast.transform, new Vector3(0, y, 0), 0, false);
                Licht("Schein", ring.transform, default, new Color(.35f, 1, .6f), 160, 9, Flackern.Art.Lampe);
                ring.SetActive(false);
            }
            var rot = Setze("Mastlicht", InselTeile.Spitze(), mast.transform, new Vector3(.0f, hoch + 2.68f, 0), 0, false);
            var blink = Licht("Blinklicht", rot.transform, default, new Color(1, .09f, .04f), 700, 26, Flackern.Art.Blinken);
            blink.glas = rot.GetComponent<MeshRenderer>();
            blink.glut = new Color(1, .05f, .02f) * 9000;
            // Für die Entladung: Helligkeit steuert allein das Spiel, darum ohne Flackern
            var impuls = Licht("Impulslicht", mast.transform, new Vector3(0, 4.5f, 0), new Color(.55f, .85f, 1), 900, 30, Flackern.Art.Lampe);
            impuls.GetComponent<Light>().enabled = false;
            UnityEngine.Object.DestroyImmediate(impuls);
            Licht("Schranklampe", mast.transform, new Vector3(0, 1.75f, -1.25f), WARM, 260, 8, Flackern.Art.Lampe);

            var kisten = InselTeile.Batterie();
            for (int i = 0; i < 3; i++)
            {
                var q = D["schuppen"]?[i];
                var s = InselForm.SCHUPPEN[i];
                var ort = q != null ? V(q["ort"]) : new Vector3(s.x, 0, s.y);
                float yaw = q != null ? (float)q["yaw"] : s.z;
                if (Mathf.Abs(ort.x - s.x) + Mathf.Abs(ort.z - s.y) > .5f) Debug.LogWarning($"INSEL Schuppen {i + 1} steht anders als in InselForm.SCHUPPEN, dort nachziehen (Boden, Wege)");
                string id = (string)q?["id"] ?? "b" + (i + 1);
                var o = Setze("Schuppen " + id, InselTeile.Schuppen(i), insel, ort, yaw);
                Kasten(o, new Vector3(0, .45f, 0), new Vector3(1, .9f, 1));
                Kasten(o, new Vector3(0, 1.3f, -2), new Vector3(5, 2.6f, .22f));
                Kasten(o, new Vector3(2.4f, 1.3f, 0), new Vector3(.24f, 2.6f, 4));
                Kasten(o, new Vector3(0, 2.75f, 0), new Vector3(5.3f, .18f, 4.6f));
                Kasten(o, new Vector3(-2.35f, 1.2f, 1.95f), new Vector3(.13f, 2.4f, .13f));
                Kasten(o, new Vector3(2.35f, 1.2f, 1.95f), new Vector3(.13f, 2.4f, .13f));
                Licht("Lampe", o.transform, new Vector3(0, 2.08f, .9f), WARM, 620, 12, Flackern.Art.Lampe, true);
                Setze("Batterie " + id, i == 0 ? kisten : InselTeile.Batterie(), o.transform, new Vector3(0, .9f, 0), 90);
            }

            var f = D["feuer"]?["ort"] is { } fq ? V(fq) : new Vector3(InselForm.FEUER.x, 0, InselForm.FEUER.y);
            var platz = Setze("Leuchtfeuer", InselTeile.Leuchtfeuer(), insel, f);
            Kasten(platz, new Vector3(0, .3f, 0), new Vector3(1.5f, .6f, 1.5f));
            foreach (int s in new[] { -1, 1 })
            {
                Kasten(platz, new Vector3(s * 2, 2, 0), new Vector3(.17f, 4, .17f));
                Licht("Laterne", platz.transform, new Vector3(s * 2.02f, 3.1f, -.5f), WARM, 260, 10, Flackern.Art.Lampe);
            }
            var feuer = new GameObject("Feuer").transform;
            feuer.SetParent(insel, false);
            feuer.localPosition = f + Vector3.up * .35f;
            var fl = Stoffe.Neu("feuer", "Basis/Feuer");
            fl.SetTexture("_Bild", Stoffe.Tex("Assets/Spiele/haeuserkampf/Texturen/feuer.png", linear: true, klemmen: true));
            fl.SetFloat("_Nits", 2600);
            EditorUtility.SetDirty(fl);
            Setze("Flammen", InselModelle.Lege(Requisiten.Feuer("Inselfeuer", 9, .85f, 1.45f, .26f, 5)), new[] { fl }, feuer, default, 0, false);
            Licht("Feuerschein", feuer, new Vector3(0, .95f, 0), GLUT, 1900, 19, Flackern.Art.Feuer, true);

            // Steg etwas breiter und länger als im Browser-Spiel, damit man vom Strand hinaufkommt
            var steg = Setze("Steg", InselTeile.Steg(-2.9f, -1.0f, -30.4f, -35.3f), insel, default);
            Kasten(steg, new Vector3(-1.95f, .02f, -32.85f), new Vector3(1.9f, .2f, 4.9f));
            Boot();
        }

        static void Boot()
        {
            const string p = HIER + "/Modelle/boot_kajuete.glb";
            var o = new GameObject("Boot");
            o.transform.SetParent(insel, false);
            // Bug zeigt aufs Meer, Rumpf 25 cm im Wasser
            o.transform.localPosition = new Vector3(0, InselForm.MEER, -34.7f);
            if (!File.Exists(p)) { Debug.LogError("INSEL Boot fehlt: " + p); return; }
            string B(int i, string n) => Glb.Bild(p, i, $"{AUS}/Texturen/boot_{n}.jpg");
            var satz = new Stoffe.Satz { farbe = Stoffe.Tex(B(0, "farbe")), normal = Stoffe.Tex(B(2, "normal"), normal: true) };
            string mr = B(1, "mr"), ao = B(3, "ao");
            satz.maske = Stoffe.Maske("boot", AUS + "/Texturen/boot_maske.png", () =>
            {   // glTF: Grün = Rauheit, Blau = Metall; Rot des zweiten Bilds = Schatten
                var q = Stoffe.Pixel(mr, out int w, out int h);
                var s = Stoffe.Pixel(ao, out int w2, out int h2);
                for (int i = 0; i < q.Length; i++)
                {
                    int x = i % w * w2 / w, y = i / w * h2 / h;
                    q[i] = new Color32(q[i].b, s[y * w2 + x].r, 0, (byte)(255 - q[i].g));
                }
                return (q, w, h);
            });
            void Beidseitig(Material x) { x.SetFloat("_DoubleSidedEnable", 1); x.SetFloat("_DoubleSidedNormalMode", 1); }
            Stoffe.Lit("boot", satz, 1, new Color(.82f, .82f, .80f), 0, .85f, 1, Beidseitig);
            Stoffe.Lit("bootsglas", default, 1, new Color(.05f, .07f, .08f), 0, .92f, 1, x => { x.SetFloat("_Metallic", 0); Beidseitig(x); Stoffe.Durchsichtig(x, .62f); });
            var t = Glb.Lies(p, true)[0];
            var b = t.mesh.bounds;
            var r = Setze("Rumpf", InselModelle.Lege(t.mesh, 4), t.mats.Select(x => Stoffe.Hol(x == "glass" ? "bootsglas" : "boot")).ToArray(), o.transform, default);
            float g = 4.7f / Mathf.Max(.01f, Mathf.Max(b.size.x, b.size.z)), dreh = b.size.x > b.size.z ? 90 : 0;
            r.transform.localScale = Vector3.one * g;
            r.transform.localRotation = Quaternion.Euler(0, dreh, 0);
            r.transform.localPosition = r.transform.localRotation * (new Vector3(-b.center.x, 0, -b.center.z) * g) + Vector3.up * (-b.min.y * g - .25f);
            Kasten(o, new Vector3(0, .35f, 0), new Vector3(1.75f, 1.2f, 4.6f));
            Licht("Bootslampe", o.transform, new Vector3(0, 1.35f, .2f), WARM, 190, 8, Flackern.Art.Lampe);
        }

        // ---------- Pflanzen, Felsen, Kisten ----------
        static void Bewuchs()
        {
            var formen = InselModelle.Alle();
            // Bäume aus dem Repertoire, vom Seewind klein gehalten: 9 bis 15 m statt 12 bis 28 m
            Basis.Hub.Editor.HubSzenenBau.Beginne("nachtflut");
            GameObject[] R(string id, float weite, float stamm = 0) 
            {
                var l = Basis.Hub.Editor.HubSzenenBau.Sorten("rep:" + id, weite, stamm);
                // Die volle Stufe nur ganz nah: am Rand stehen über hundert Pflanzen, und jede kostet auch im Schatten
                foreach (var o in l)
                {
                    var g = o.GetComponent<LODGroup>();
                    var st = g.GetLODs();
                    for (int i = 0; i < st.Length - 1; i++) st[i].screenRelativeTransitionHeight = Mathf.Max(new[] { 1.1f, .48f, .17f, .1f }[Mathf.Min(i, 3)] * (stamm < 0 ? .45f : 1), st[^1].screenRelativeTransitionHeight * (st.Length - i));
                    // fallend und unter 1 halten, sonst nimmt Unity die Stufen nicht an
                    for (int i = 0; i < st.Length - 1; i++) st[i].screenRelativeTransitionHeight = Mathf.Min(st[i].screenRelativeTransitionHeight, .98f - i * .02f);
                    g.SetLODs(st);
                    if (stamm < 0) foreach (var r in o.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                }
                return l;
            }
            var wald = new Dictionary<InselForm.Art, (GameObject[] vorlagen, float mass)>
            {
                [InselForm.Art.Fichtenwald] = (R("fichte_gross", 160).Concat(R("fichte_mittel", 160)).ToArray(), .58f), [InselForm.Art.Fichte] = (R("fichte_mittel", 160), .86f), [InselForm.Art.Kiefer] = (R("kiefer_gross", 160), .62f),
                [InselForm.Art.Laubbaum] = (R("laubbaum_schlank", 160), .78f), [InselForm.Art.Jungfichte] = (R("fichte_jung", 70, -1), .95f), [InselForm.Art.Busch] = (R("busch_laub", 70, -1).Concat(R("busch_dunkel", 70, -1)).ToArray(), .8f),
            };
            var gruppen = new Dictionary<InselForm.Art, Transform>();
            Transform G(InselForm.Art a) { if (!gruppen.TryGetValue(a, out var t)) { gruppen[a] = t = new GameObject(a.ToString()).transform; t.SetParent(insel, false); } return t; }
            var baeume = D["baeume"]?.Select(b => new Vector3((float)b["ort"][0], (float)b["ort"][2], (float?)b["groesse"] ?? 1)).ToList();
            var zaun = Enumerable.Range(0, 4).Select(i => { var m = InselTeile.AlsMesh(InselTeile.Zaun(i), "Zaun " + i, out var s); return (InselModelle.Lege(m), s.Select(Stoffe.Hol).ToArray()); }).ToArray();
            var laterne = InselTeile.AlsMesh(InselTeile.Laterne(), "Laterne", out var ls);
            var kiste = InselTeile.AlsMesh(InselTeile.Kiste(), "Kiste", out var ks);
            InselModelle.Lege(kiste, 3);
            var km = ks.Select(Stoffe.Hol).ToArray();
            InselModelle.Lege(laterne);
            var lm = ls.Select(Stoffe.Hol).ToArray();
            int zahl = 0;
            foreach (var d in InselForm.Plan(baeume))
            {
                zahl++;
                var ort = new Vector3(d.x, d.y, d.z);
                if (d.art == InselForm.Art.Zaun)
                {
                    var (m, s) = zaun[d.form % 4];
                    var z = Setze("Zaun", m, s, G(d.art), ort, d.yaw);
                    Kasten(z, new Vector3(0, .55f, .05f), new Vector3(3.1f, 1.1f, .12f));
                    continue;
                }
                if (d.art == InselForm.Art.Laterne)
                {
                    var z = Setze("Laterne", laterne, lm, G(d.art), ort, d.yaw);
                    Kasten(z, new Vector3(0, 1.1f, 0), new Vector3(.14f, 2.2f, .14f));
                    Licht("Licht", z.transform, InselTeile.LATERNE, WARM, 330, 10, Flackern.Art.Lampe);
                    continue;
                }
                if (d.art == InselForm.Art.Kiste)
                {
                    var z = Setze("Kiste", kiste, km, G(d.art), ort, d.yaw);
                    z.transform.localScale = Vector3.one * d.groesse;
                    Kasten(z, new Vector3(0, .37f, 0), new Vector3(1.1f, .74f, .7f));
                    continue;
                }
                if (wald.TryGetValue(d.art, out var w) && w.vorlagen.Length > 0)
                {
                    var v = w.vorlagen[d.form % w.vorlagen.Length];
                    var b = UnityEngine.Object.Instantiate(v, G(d.art));
                    b.name = v.name;
                    b.transform.localPosition = ort;
                    b.transform.localRotation = Quaternion.Euler(0, d.yaw, 0);
                    b.transform.localScale = Vector3.one * d.groesse * w.mass;
                    b.SetActive(true);
                    continue;
                }
                if (!formen.TryGetValue(d.art, out var l) || l.Length == 0) continue;
                var f = l[d.form % l.Length];
                var o = (GameObject)PrefabUtility.InstantiatePrefab(f.vorlage, G(d.art));
                o.transform.localPosition = ort;
                o.transform.localRotation = Quaternion.Euler(0, d.yaw, 0);
                o.transform.localScale = Vector3.one * d.groesse;
                if (d.art == InselForm.Art.Fichte)
                {
                    var c = o.AddComponent<CapsuleCollider>();
                    c.radius = d.form < 2 ? .20f : .10f;
                    c.height = 4;
                    c.center = Vector3.up * 1.6f;
                }
                else if (d.art != InselForm.Art.Farn && Mathf.Sqrt(d.x * d.x + d.z * d.z) < 46)
                    Kasten(o, f.mass.center, d.art == InselForm.Art.Fels ? Vector3.Scale(f.mass.size, new Vector3(.74f, .86f, .74f)) : f.mass.size);
            }
            var gras = new GameObject("Gras").AddComponent<Inselgras>();
            gras.transform.SetParent(insel, false);
            gras.bueschel = InselModelle.Gras();
            Basis.Hub.Editor.HubSzenenBau.Beende();
            Debug.Log($"INSEL {zahl} Dinge aufgestellt: " + string.Join(", ", gruppen.Select(g => $"{g.Key} {g.Value.childCount}")));
        }

        /// Unsichtbarer Ring im knietiefen Wasser und an der Klippenkante. Ebene 2 (Ignore Raycast): hält Figuren auf, nicht Schüsse
        static void Grenze()
        {
            var e = new GameObject("Grenze").transform;
            e.SetParent(insel, false);
            Vector3 P(int i)
            {
                float w = i * 5f, r = InselForm.Grenze(w);
                if (Mathf.Abs(w - 180) < 8) r = 36; // Steg und Boot bleiben erreichbar
                return new Vector3(Mathf.Sin(w * Mathf.Deg2Rad) * r, 0, Mathf.Cos(w * Mathf.Deg2Rad) * r);
            }
            for (int i = 0; i < 72; i++)
            {
                Vector3 a = P(i), b = P((i + 1) % 72), m = (a + b) / 2, d = b - a;
                var o = new GameObject("Wand") { layer = 2 };
                o.transform.SetParent(e, false);
                // 18 m hoch, damit auch vom Felskopf im Norden kein Sprung hinüberreicht
                o.transform.localPosition = new Vector3(m.x, 8, m.z);
                o.transform.localRotation = Quaternion.Euler(0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
                o.AddComponent<BoxCollider>().size = new Vector3(.3f, 20, d.magnitude + .3f);
            }
        }

        // ---------- Licht und Nebel ----------
        static void Wetter(Meer meer)
        {
            var o = new GameObject("Wetter");
            o.transform.SetParent(insel, false);
            GameObject Gruppe(string name) { var g = new GameObject(name); g.transform.SetParent(o.transform, false); Directory.CreateDirectory($"{AUS}/{name}"); AssetDatabase.Refresh(); return g; }
            var abend = Gruppe("Abend");
            // Sonne knapp über dem Meer im Westen, langes warmes Streiflicht
            Stimmung.Baue(abend.transform, AUS + "/Abend", new Stimmung.Werte
            {
                sonne = new Vector3(11, 90, 0), farbe = new Color(1, .56f, .32f), lux = 9000, himmel = 1500, sicht = 150, nebelboden = .5f, nebelhoehe = 22, waerme = 10, belichtung = .1f,
                hell = new Vector2(8.2f, 10.4f), dunst = new Color(1, .80f, .66f), dunstlicht = new Color(1, .78f, .62f), schatten = 55,
            });
            var nacht = Gruppe("Nacht");
            // Mond über dem Steg: Rückenlicht für alles, was aus dem Meer kommt
            Stimmung.Baue(nacht.transform, AUS + "/Nacht", new Stimmung.Werte
            {
                bild = HIER + "/Texturen/himmel_mondnacht.hdr", sonne = new Vector3(27, 20, 0), farbe = new Color(.62f, .76f, 1), lux = 120, himmel = 16, schattenlicht = 2.4f, sicht = 90, nebelboden = .3f, nebelhoehe = 16,
                waerme = -14, belichtung = .05f, hell = new Vector2(4.8f, 6.6f), dunst = new Color(.78f, .90f, 1), dunstlicht = new Color(.74f, .86f, 1), kontrast = 8, saettigung = -12, schatten = 55,
            });
            // Schwacher Himmelsschein flach aus Norden, ohne Schatten: gibt Figuren eine helle Kante, der Boden bekommt fast nichts ab
            var kante = new GameObject("Mondkante");
            kante.transform.SetParent(nacht.transform, false);
            kante.transform.localRotation = Quaternion.Euler(9, 196, 0);
            kante.AddHDLight(LightType.Directional);
            var kl = kante.GetComponent<Light>();
            kl.color = new Color(.56f, .74f, 1);
            kl.lightUnit = LightUnit.Lux;
            kl.intensity = 70;
            kl.shadows = LightShadows.None;
            var kh = kante.GetComponent<HDAdditionalLightData>();
            kh.interactsWithSky = false;
            kh.affectsVolumetric = true; // der Dunst hinter den Figuren leuchtet, davor stehen sie als dunkle Umrisse
            kh.volumetricDimmer = 1.1f;
            var n = new GameObject("Bodennebel");
            n.transform.SetParent(o.transform, false);
            n.transform.localPosition = new Vector3(0, InselForm.MEER + 1.45f, 0);
            var nebel = n.AddComponent<LocalVolumetricFog>();
            var q = new LocalVolumetricFogArtistParameters(new Color(.80f, .86f, .92f), 30, .35f);
            q.size = new Vector3(130, 3.4f, 130);
            q.positiveFade = new Vector3(.12f, .75f, .12f);
            q.negativeFade = new Vector3(.12f, .02f, .12f);
            q.volumeMask = Schwaden();
            q.textureTiling = new Vector3(4, 1, 4);
            q.textureScrollingSpeed = new Vector3(.010f, 0, .022f); // vom Meer her über den Strand
            q.distanceFadeStart = 90;
            q.distanceFadeEnd = 110;
            nebel.parameters = q;
            var w = o.AddComponent<Inselwetter>();
            w.abend = abend;
            w.nacht = nacht;
            w.bodennebel = nebel;
            w.meer = meer;
            nacht.SetActive(false);
        }

        /// Kachelbare 3D-Wolke: Farbe weiß, Dichte im Alpha
        static Texture3D Schwaden()
        {
            const int B = 48, H = 12;
            var c = new Color32[B * H * B];
            // Gitter-Rauschen, das sich nach p Schritten wiederholt
            float N(float x, float y, float z, int p, int s)
            {
                int i = (int)x, j = (int)y, k = (int)z;
                float a = x - i, b = y - j, d = z - k;
                a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b); d = d * d * (3 - 2 * d);
                float Z(int u, int v, int w) => InselForm.Zahl(u % p + (v + 1) * 101, w % p, s);
                return Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(Z(i, j, k), Z(i + 1, j, k), a), Mathf.Lerp(Z(i, j + 1, k), Z(i + 1, j + 1, k), a), b),
                    Mathf.Lerp(Mathf.Lerp(Z(i, j, k + 1), Z(i + 1, j, k + 1), a), Mathf.Lerp(Z(i, j + 1, k + 1), Z(i + 1, j + 1, k + 1), a), b), d);
            }
            for (int k = 0; k < B; k++) for (int j = 0; j < H; j++) for (int i = 0; i < B; i++)
            {
                float x = i / (float)B, y = j / (float)H, z = k / (float)B;
                float r = N(x * 4, y * 2, z * 4, 4, 1) * .55f + N(x * 8, y * 3, z * 8, 8, 2) * .3f + N(x * 16, y * 4, z * 16, 16, 3) * .15f;
                float dicht = InselForm.Weich(.34f + .16f * y, .72f, r);
                c[(k * H + j) * B + i] = new Color32(255, 255, 255, (byte)(255 * (.12f + .88f * dicht)));
            }
            string p = AUS + "/Texturen/schwaden.asset";
            AssetDatabase.DeleteAsset(p);
            var t = new Texture3D(B, H, B, TextureFormat.RGBA32, false) { name = "schwaden", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            t.SetPixels32(c);
            t.Apply(false);
            AssetDatabase.CreateAsset(t, p);
            return t;
        }

        /// Kamerapunkte für den Prüflauf, dieselben drei Blicke wie die Kontrollbilder ohne Unity
        static void Fotos()
        {
            var e = new GameObject("Fotopunkte").transform;
            e.SetParent(insel, false);
            foreach (var (titel, von, nach, grad) in BLICKE)
            {
                var o = new GameObject(titel);
                o.transform.SetParent(e, false);
                o.transform.localPosition = von;
                o.transform.localRotation = Quaternion.LookRotation(nach - von);
                var f = o.AddComponent<Basis.Hub.FotoPunkt>();
                f.titel = titel;
                f.blickwinkel = grad;
            }
        }
        public static readonly (string, Vector3, Vector3, float)[] BLICKE =
        {
            ("Vom Steg zum Mast", new Vector3(-2.2f, 1.75f, -34.6f), new Vector3(.6f, 3.4f, -8), 62),
            ("Schuppen am Weg", new Vector3(9.5f, 1.7f, -1.2f), new Vector3(21, 1.4f, -7.4f), 60),
            ("Mond über dem Steg", new Vector3(2.6f, 1.7f, -15), new Vector3(-1.6f, 3.4f, -34), 64),
            ("Insel von oben", new Vector3(44, 21, -58), new Vector3(0, 1, -4), 46),
        };
    }
}
