using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spiele.Inselreiche
{
    /// <summary>Holt Vorlagen und Materialien aus dem Katalog, bringt sie auf Maß und baut Ersatz, wo etwas fehlt.</summary>
    public sealed class BrettStoffe
    {
        readonly Katalog k;
        readonly Transform lager;
        readonly List<UnityEngine.Object> muell = new List<UnityEngine.Object>();
        readonly Dictionary<long, Material> stoffe = new Dictionary<long, Material>();
        readonly Dictionary<string, (Mesh netz, Stoffart[] arten)> formen = new Dictionary<string, (Mesh, Stoffart[])>();
        readonly Dictionary<GameObject, Bounds> kaesten = new Dictionary<GameObject, Bounds>();

        public BrettStoffe(Katalog k, Transform lager) { this.k = k; this.lager = lager; }
        public Katalog Katalog => k;
        public T Merke<T>(T o) where T : UnityEngine.Object { if (o != null) muell.Add(o); return o; }
        public void Weg() { foreach (UnityEngine.Object o in muell) if (o != null) UnityEngine.Object.Destroy(o); muell.Clear(); stoffe.Clear(); boeden.Clear(); formen.Clear(); }

        /// <summary>Erstes vorhandenes Material.</summary>
        public Material Erstes(params Material[] wahl)
        {
            foreach (Material m in wahl) if (m != null) return m;
            foreach (Material m in new[] { k.strand, k.fels, k.wiese, k.holz, k.acker, k.messing, k.teamStoff.Length > 0 ? k.teamStoff[0] : null }) if (m != null) return m;
            return Farbstoff(new Color(0.5f, 0.45f, 0.4f), 0.2f, 0f);
        }

        public Material Team(int team)
        {
            team = Mathf.Clamp(team, 0, 1);
            return team < k.teamStoff.Length && k.teamStoff[team] != null ? k.teamStoff[team] : Farbstoff(Mass.TeamFarbe[team], 0.3f, 0f);
        }

        /// <summary>Fahnentuch in Teamfarbe. Nicht Team(): Dessen Bild ist der Atlas der Miniaturen und auf einem ganzen Tuch fast schwarz.</summary>
        public Material Fahne(int team) => Farbstoff(Mathf.Clamp(team, 0, 1) == 0 ? new Color(0.92f, 0.13f, 0.08f) : new Color(0.10f, 0.36f, 0.95f), 0.22f, 0f);

        readonly Dictionary<string, Material> boeden = new Dictionary<string, Material>();

        /// <summary>
        /// Heller, gut lesbarer Boden: Farbbild aus zwei Tönen gerechnet, Relief und Rauheit vom Katalog-Material. Die gemalten Bilder sind
        /// bei Kerzenlicht aus Spielerabstand zu dunkel und zu ähnlich.
        /// </summary>
        public Material Boden(string name, Material quelle, Color hell, Color dunkel, float relief, float glatt = 0.25f, float metall = 0f)
        {
            if (boeden.TryGetValue(name, out Material m) && m != null) return m;
            if (quelle == null) return Farbstoff(hell, glatt, metall);
            m = new Material(quelle) { name = "Brett " + name };
            const int n = 256; var p = new Color32[n * n]; int s = name.Length * 17 + name[0];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float u = (i + 0.5f) / n, v = (j + 0.5f) / n, g = 0.5f + 0.42f * BrettNetz.Kachel(u, v, 5, s) + 0.26f * BrettNetz.Kachel(u, v, 13, s + 1) + 0.18f * BrettNetz.Kachel(u, v, 37, s + 2) + 0.16f * BrettNetz.Kachel(u, v, 110, s + 3);
                    p[i + j * n] = Color.Lerp(dunkel, hell, Mathf.Clamp01(g));
                }
            var t = Merke(new Texture2D(n, n, TextureFormat.RGBA32, true, false) { name = "Brett " + name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 });
            t.SetPixels32(p); t.Apply(true, true);
            if (m.HasProperty("_BaseColorMap")) m.SetTexture("_BaseColorMap", t);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            Zahl(m, "_NormalScale", relief); Zahl(m, "_AORemapMin", 0.72f); Zahl(m, "_SmoothnessRemapMax", glatt * 2f); Zahl(m, "_Smoothness", glatt);
            Zahl(m, "_Metallic", metall); Zahl(m, "_MetallicRemapMin", metall); Zahl(m, "_MetallicRemapMax", Mathf.Max(metall, 0.001f));
            return boeden[name] = Merke(m);
        }

        public Material Sand => Boden("Sand", Erstes(k.strand), new Color(0.94f, 0.85f, 0.65f), new Color(0.84f, 0.71f, 0.49f), 0.35f);
        /// <summary>Weg zwischen den Feldern: noch heller als der Strand, damit das Sechseckraster bei jedem Wetter lesbar bleibt.</summary>
        public Material Wegsand => Boden("Wegsand", Erstes(k.strand), new Color(0.97f, 0.92f, 0.77f), new Color(0.90f, 0.81f, 0.61f), 0.25f);

        /// <summary>Setzt ein Material auf alle Teile.</summary>
        public static void Ueberzieh(GameObject g, Material m)
        {
            if (m == null) return;
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true)) { var l = new Material[r.sharedMaterials.Length]; for (int i = 0; i < l.Length; i++) l[i] = m; r.sharedMaterials = l; }
        }

        /// <summary>Einfarbige Kopie eines Katalog-Materials. Die Bilder fallen weg, die Shader-Variante bleibt dieselbe wie im Bau.</summary>
        public Material Farbstoff(Color farbe, float glatt, float metall)
        {
            long s = ((Color32)farbe).r | (long)((Color32)farbe).g << 8 | (long)((Color32)farbe).b << 16 | (long)(glatt * 100f) << 24 | (long)(metall * 100f) << 32;
            if (stoffe.TryGetValue(s, out Material m) && m != null) return m;
            Material quelle = null;
            foreach (Material x in new[] { k.holz, k.strand, k.fels, k.wiese, k.messing, k.teamStoff.Length > 0 ? k.teamStoff[0] : null }) if (x != null) { quelle = x; break; }
            if (quelle != null) m = new Material(quelle);
            else { Shader sh = Shader.Find("HDRP/Lit"); if (sh == null) return null; m = new Material(sh); }
            m.name = "Brett Farbe";
            foreach (string t in new[] { "_BaseColorMap", "_NormalMap", "_MaskMap", "_DetailMap" }) if (m.HasProperty(t)) m.SetTexture(t, null);
            Zahl(m, "_SmoothnessRemapMin", glatt); Zahl(m, "_SmoothnessRemapMax", glatt); Zahl(m, "_Smoothness", glatt);
            Zahl(m, "_MetallicRemapMin", metall); Zahl(m, "_MetallicRemapMax", metall); Zahl(m, "_Metallic", metall);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", farbe);
            stoffe[s] = Merke(m);
            return m;
        }

        public static void Zahl(Material m, string name, float w) { if (m.HasProperty(name)) m.SetFloat(name, w); }

        public Material Art(Stoffart a, int team)
        {
            switch (a)
            {
                case Stoffart.Holz: return Farbstoff(new Color(0.40f, 0.25f, 0.14f), 0.25f, 0f);
                case Stoffart.Stein: return Farbstoff(new Color(0.55f, 0.52f, 0.48f), 0.18f, 0f);
                case Stoffart.Putz: return Farbstoff(new Color(0.84f, 0.77f, 0.64f), 0.15f, 0f);
                case Stoffart.Dunkel: return Farbstoff(new Color(0.05f, 0.045f, 0.04f), 0.1f, 0f);
                case Stoffart.Nadel: return Farbstoff(new Color(0.12f, 0.27f, 0.14f), 0.2f, 0f);
                case Stoffart.Laub: return Farbstoff(new Color(0.32f, 0.46f, 0.14f), 0.2f, 0f);
                case Stoffart.Gold: return Farbstoff(new Color(1f, 0.76f, 0.26f), 0.74f, 0.55f); // nur halb Metall, sonst spiegelt es das dunkle Zimmer
                case Stoffart.Licht: return Lampe != null ? Lampe : Farbstoff(new Color(1f, 0.8f, 0.4f), 0.5f, 0f);
                case Stoffart.Team: return Team(team);
                case Stoffart.Halm: return Farbstoff(new Color(1f, 0.80f, 0.28f), 0.3f, 0f);
                case Stoffart.Metall: return Farbstoff(new Color(0.72f, 0.74f, 0.77f), 0.7f, 1f);
                default: return Farbstoff(new Color(0.90f, 0.87f, 0.80f), 0.2f, 0f);
            }
        }

        Material lampe;
        /// <summary>Warmes Licht für Fenster und Laternen.</summary>
        public Material Lampe => lampe != null ? lampe : lampe = Merke(Licht(new Color(1f, 0.60f, 0.22f), 1100f, 0.95f, 0f));

        /// <summary>Neue Kopie des Hologramm-Materials, null = Katalog hat keins. Der Aufrufer räumt sie weg (oder Merke).</summary>
        public Material Licht(Color farbe, float nits, float deckung, float zeilen)
        {
            if (k.hologramm == null) return null;
            var m = new Material(k.hologramm) { name = "Brett Licht" };
            m.SetColor("_Farbe", farbe); m.SetFloat("_Staerke", nits); m.SetFloat("_Deckung", deckung); m.SetFloat("_Zeilen", zeilen);
            m.SetFloat("_Schnitt", 999f); m.SetFloat("_Schnitt2", -999f);
            return m;
        }

        // ---------- Vorlagen ----------

        /// <summary>Größe einer Vorlage, so wie sie nach Instantiate unter einem neutralen Elternteil steht.</summary>
        Bounds Kasten(GameObject v)
        {
            if (kaesten.TryGetValue(v, out Bounds b)) return b;
            return kaesten[v] = Messe(v, Matrix4x4.TRS(Vector3.zero, v.transform.localRotation, v.transform.localScale) * v.transform.worldToLocalMatrix);
        }

        /// <summary>Höhe eines aufgestellten Teils über seinem Fuß.</summary>
        public static float Hoch(GameObject huelle) => huelle == null ? 0.4f : Mathf.Clamp(Messe(huelle, huelle.transform.worldToLocalMatrix).max.y, 0.05f, 1.6f);

        static Bounds Messe(GameObject v, Matrix4x4 her)
        {
            var b = new Bounds(); bool da = false;
            void Dazu(Mesh n, Transform t)
            {
                if (n == null) return;
                Matrix4x4 m = her * t.localToWorldMatrix; Bounds g = n.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = m.MultiplyPoint3x4(g.center + Vector3.Scale(g.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (da) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); da = true; }
                }
            }
            foreach (MeshFilter f in v.GetComponentsInChildren<MeshFilter>(true)) Dazu(f.sharedMesh, f.transform);
            foreach (SkinnedMeshRenderer f in v.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Dazu(f.sharedMesh, f.transform);
            return da ? b : new Bounds(Vector3.up * 0.5f, Vector3.one);
        }

        public static GameObject Waehle(GameObject[] v, int i)
        {
            if (v == null || v.Length == 0) return null;
            for (int n = 0; n < v.Length; n++) { GameObject g = v[(i + n) % v.Length]; if (g != null) return g; }
            return null;
        }

        public Vector3 Groesse(GameObject v) => Kasten(v).size;

        /// <summary>
        /// Stellt eine Vorlage in eine leere Hülle (die Hülle darf man frei bewegen und skalieren). hoehe = Wunschhöhe,
        /// genau = immer anpassen, sonst nur bei groben Abweichungen. Ohne Vorlage kommt die eigene Form.
        /// </summary>
        public GameObject Stelle(string name, GameObject vorlage, Func<BrettNetz> ersatz, Transform eltern, Vector3 ort, float gier, float hoehe, float breite, int team, bool schatten = true, bool genau = false)
        {
            var huelle = new GameObject(name);
            huelle.transform.SetParent(eltern, false);
            huelle.transform.localPosition = ort;
            huelle.transform.localRotation = Quaternion.Euler(0f, gier, 0f);
            GameObject g; Vector3 mass;
            if (vorlage != null)
            {
                g = UnityEngine.Object.Instantiate(vorlage, huelle.transform);
                g.transform.localPosition = Vector3.zero;
                g.SetActive(true);
                mass = Kasten(vorlage).size;
                if (team >= 0 && k.teamStoff.Length > 1 && k.teamStoff[0] != null && k.teamStoff[1] != null) k.Faerbe(g, team);
                // Bei Figuren mit Knochen stimmt der Kasten oft nicht, dort gilt das Maß des Katalogs
                if (!genau && g.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) return huelle;
                foreach (Collider c in g.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
            }
            else
            {
                (Mesh netz, Stoffart[] arten) = Form(name, ersatz);
                g = new GameObject("Form");
                g.transform.SetParent(huelle.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = netz;
                var r = g.AddComponent<MeshRenderer>();
                var m = new Material[arten.Length];
                for (int i = 0; i < m.Length; i++) m[i] = Art(arten[i], Mathf.Max(0, team));
                r.sharedMaterials = m;
                mass = netz.bounds.size;
            }
            float f = 1f;
            if (hoehe > 0f && mass.y > 0.0001f) { f = hoehe / mass.y; if (!genau && f > 0.7f && f < 1.45f) f = 1f; }
            float b = Mathf.Max(mass.x, mass.z) * f;
            if (breite > 0f && b > breite) f *= breite / b;
            g.transform.localScale *= f;
            if (!schatten) foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            return huelle;
        }

        /// <summary>Eigene Form mit festem Namen, nur einmal gerechnet.</summary>
        public (Mesh netz, Stoffart[] arten) Form(string name, Func<BrettNetz> bau)
        {
            if (formen.TryGetValue(name, out var f) && f.netz != null) return f;
            BrettNetz b = bau();
            var arten = new List<Stoffart>(); var teile = new List<List<int>>();
            for (int i = 0; i < b.teile.Count; i++) if (b.teile[i].Count > 0) { arten.Add((Stoffart)i); teile.Add(b.teile[i]); }
            b.teile.Clear(); b.teile.AddRange(teile);
            return formen[name] = (Merke(b.Mache("Brett " + name)), arten.ToArray());
        }

        /// <summary>Einzelnes Netz als Objekt. Ohne Material bleibt es unsichtbar.</summary>
        public static MeshRenderer Teil(string name, Transform eltern, Mesh netz, bool schatten, params Material[] m)
        {
            var g = new GameObject(name);
            g.transform.SetParent(eltern, false);
            g.AddComponent<MeshFilter>().sharedMesh = netz;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterials = m;
            r.shadowCastingMode = schatten ? ShadowCastingMode.On : ShadowCastingMode.Off;
            foreach (Material x in m) if (x == null) r.enabled = false;
            return r;
        }

        /// <summary>Durchsichtige Lichtkopie eines aufgestellten Teils.</summary>
        public BrettHolo Holo(GameObject echt, Color farbe, Transform eltern, float nits = 250f)
        {
            Material m = Licht(farbe, nits, 0.4f, 0.6f);
            if (m == null || echt == null) return new BrettHolo(null, m);
            GameObject g = UnityEngine.Object.Instantiate(echt, eltern);
            g.name = "Hologramm";
            g.transform.SetPositionAndRotation(echt.transform.position, echt.transform.rotation);
            g.transform.localScale = echt.transform.localScale;
            g.SetActive(true);
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) { r.enabled = false; continue; }
                var l = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < l.Length; i++) l[i] = m;
                r.sharedMaterials = l;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return new BrettHolo(g, m);
        }
    }

    /// <summary>Ein Hologramm mit eigenem Material. Weg() räumt beides auf.</summary>
    public sealed class BrettHolo
    {
        static readonly int IdStaerke = Shader.PropertyToID("_Staerke"), IdSchnitt = Shader.PropertyToID("_Schnitt"), IdSchnitt2 = Shader.PropertyToID("_Schnitt2"), IdDeckung = Shader.PropertyToID("_Deckung");
        public readonly GameObject go; public readonly Material stoff;
        public BrettHolo(GameObject go, Material stoff) { this.go = go; this.stoff = stoff; }
        public float Staerke { set { if (stoff != null) stoff.SetFloat(IdStaerke, value); } }
        public float Oben { set { if (stoff != null) stoff.SetFloat(IdSchnitt, value); } }
        public float Unten { set { if (stoff != null) stoff.SetFloat(IdSchnitt2, value); } }
        public float Deckung { set { if (stoff != null) stoff.SetFloat(IdDeckung, value); } }
        public void Weg() { if (go != null) UnityEngine.Object.Destroy(go); if (stoff != null) UnityEngine.Object.Destroy(stoff); }
    }
}
