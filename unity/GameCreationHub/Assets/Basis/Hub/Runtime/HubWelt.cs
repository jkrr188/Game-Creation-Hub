using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
#if HUB_HDRP
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
#endif

namespace Basis.Hub
{
    /// <summary>
    /// Änderungen an Licht und Dingen ohne Bau: Das Spiel liest welt.json neben dem Programm, beim Start und sobald sie sich ändert.
    /// Jede Änderung geht vom gebauten Stand aus: Erst wird alles zurückgenommen, dann die ganze Datei neu angewendet.
    /// Format und Grenzen: docs/unity-api.md. Der Hub legt die Datei aus Assets/Spiele/&lt;slug&gt;/welt.json dorthin (tools/unity/wunsch.mjs).
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public sealed class HubWelt : MonoBehaviour
    {
        const float Abstand = 0.4f;
        /// <summary>Manche Spiele stellen Bäume und Figuren erst nach dem Laden auf. So lange wird weiter gesucht, geantwortet wird schon früher.</summary>
        const float Suchzeit = 12f, Antwortzeit = 3f;
        /// <summary>Ein Ding, das weiter weg vom genannten Ort steht, ist nicht das gemeinte.</summary>
        const float Umkreis = 25f;
        const int MaxKopien = 200;

        class Aenderung { public string szene, ding; public float[] nahe; public Lage lage; public List<Lage> kopien = new List<Lage>(); }
        class Lage { public float[] ort, schieb, dreh; public float groesse = 1f; public Color? farbe; public bool aus; }
        class Licht { public string szene; public float sonne = 1f, nebel = 1f, helligkeit, saettigung, kontrast; public Color? sonnenfarbe, farbton; }

        /// <summary>Wie es vorher war.</summary>
        class Vorher
        {
            public Aenderung von;
            public Transform t;
            public Vector3 ort, groesse;
            public Quaternion dreh;
            public bool an;
            public List<KeyValuePair<Renderer, Material[]>> stoffe = new List<KeyValuePair<Renderer, Material[]>>();
        }

        static HubWelt da;

        string pfad, austausch, text;
        long gelesen = -1;
        float naechste, seit, suche;
        int wurzeln;
        bool offen;
        readonly List<Aenderung> alle = new List<Aenderung>(), fehlend = new List<Aenderung>();
        readonly List<Licht> lichter = new List<Licht>();
        readonly List<Vorher> vorher = new List<Vorher>();
        readonly List<UnityEngine.Object> erzeugt = new List<UnityEngine.Object>();
        readonly List<string> meldungen = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Anlegen()
        {
            if (Application.isEditor) return;
            string datei = Path.Combine(Application.dataPath, "..", "welt.json"), ordner = HubDatei.Argument("-hubWunsch");
            bool spielt = !string.IsNullOrEmpty(ordner) && Directory.Exists(ordner);
            if (!spielt && !File.Exists(datei)) return;
            var go = new GameObject("Hub Welt") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            da = go.AddComponent<HubWelt>();
            da.pfad = datei;
            da.austausch = spielt ? ordner : null;
            SceneManager.sceneLoaded += da.Geladen;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= Geladen;
        }

        void Geladen(Scene s, LoadSceneMode m)
        {
            Zurueck();
            Beginne();
        }

        void Update() => Pruefe();

        /// <summary>Läuft auch, während das Spiel mit F8 angehalten ist.</summary>
        internal static void Takt()
        {
            if (da == null) return;
            da.Pruefe();
            da.Sonne();
        }

        void LateUpdate() => Sonne();

        // ---------- Datei ----------

        void Pruefe()
        {
            float jetzt = Time.unscaledTime;
            if (jetzt < naechste) return;
            naechste = jetzt + Abstand;
            if (Lies()) { Zurueck(); Beginne(); }
            if (alle.Count > 0)
            {
                // Neu aufgebaut (Level, Brett) oder ein anderer Teil der Welt ist jetzt an: noch einmal suchen
                int an = 0;
                foreach (GameObject g in SceneManager.GetActiveScene().GetRootGameObjects()) if (g.activeSelf) an++;
                bool weg = false;
                for (int i = vorher.Count - 1; i >= 0; i--)
                    if (vorher[i].t == null) { if (!fehlend.Contains(vorher[i].von)) fehlend.Add(vorher[i].von); vorher.RemoveAt(i); weg = true; }
                if (weg || an != wurzeln) { wurzeln = an; suche = jetzt + Suchzeit; }
                if (fehlend.Count > 0 && jetzt < suche) Suche();
            }
            if (offen && (fehlend.Count == 0 || jetzt > seit + Antwortzeit)) Antworte();
            Stimmung();
        }

        /// <summary>true = es gibt etwas Neues anzuwenden. Kaputte Dateien ändern nichts.</summary>
        bool Lies()
        {
            string neu;
            try
            {
                long am = File.Exists(pfad) ? File.GetLastWriteTimeUtc(pfad).Ticks : 0;
                if (am == gelesen) return false;
                neu = am == 0 ? "" : File.ReadAllText(pfad);
                gelesen = am;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
            seit = Time.unscaledTime;
            if (neu == (text ?? "")) { offen = neu.Length > 0; return false; }
            offen = true;
            meldungen.Clear();
            object wurzel = null;
            if (neu.Length > 0 && !HubJson.Lies(neu, out wurzel)) { meldungen.Add("welt.json ist kein gültiges JSON, es gilt der Stand davor."); Antworte(); return false; }
            text = neu;
            alle.Clear();
            lichter.Clear();
            foreach (object o in Liste(wurzel, "dinge"))
            {
                var a = new Aenderung { szene = Text(o, "szene"), ding = Text(o, "ding"), nahe = Zahlen(o, "nahe", 3), lage = LageVon(o) };
                if (string.IsNullOrWhiteSpace(a.ding)) { meldungen.Add("Ein Eintrag in „dinge“ hat kein Feld „ding“."); continue; }
                foreach (object k in Liste(o, "kopien").Take(MaxKopien)) a.kopien.Add(LageVon(k));
                alle.Add(a);
            }
            foreach (object o in Liste(wurzel, "licht"))
                lichter.Add(new Licht
                {
                    szene = Text(o, "szene"), sonne = Mathf.Max(0f, Zahl(o, "sonne", 1f)), nebel = Mathf.Clamp(Zahl(o, "nebel", 1f), 0.01f, 100f), helligkeit = Mathf.Clamp(Zahl(o, "helligkeit", 0f), -8f, 8f),
                    saettigung = Zahl(o, "saettigung", 0f), kontrast = Zahl(o, "kontrast", 0f), sonnenfarbe = Farbe(o, "sonnenfarbe"), farbton = Farbe(o, "farbton"),
                });
            return true;
        }

        Lage LageVon(object o) => new Lage
        {
            ort = Zahlen(o, "ort", 2, 3), schieb = Zahlen(o, "schieb", 3), dreh = HubJson.Feld(o, "dreh") is double d ? new[] { 0f, (float)d, 0f } : Zahlen(o, "dreh", 3),
            groesse = Mathf.Clamp(Zahl(o, "groesse", 1f), 0.01f, 100f), farbe = Farbe(o, "farbe"), aus = HubJson.Feld(o, "aus") is bool b && b,
        };

        static IEnumerable<object> Liste(object o, string name) => o != null && HubJson.Feld(o, name) is List<object> l ? l : Enumerable.Empty<object>();
        static string Text(object o, string name) => HubJson.Feld(o, name) as string ?? "";
        static float Zahl(object o, string name, float sonst) => HubJson.Feld(o, name) is double d ? (float)d : sonst;

        float[] Zahlen(object o, string name, params int[] laenge)
        {
            object w = HubJson.Feld(o, name);
            if (w == null) return null;
            if (w is List<object> l && laenge.Contains(l.Count) && l.All(x => x is double)) return l.Select(x => (float)(double)x).ToArray();
            meldungen.Add("„" + name + "“ braucht " + string.Join(" oder ", laenge) + " Zahlen in eckigen Klammern.");
            return null;
        }

        Color? Farbe(object o, string name)
        {
            string t = Text(o, name);
            if (t.Length == 0) return null;
            if (ColorUtility.TryParseHtmlString(t, out Color c)) return c;
            meldungen.Add("„" + name + "“: " + t + " ist keine Farbe, erwartet wird #rrggbb.");
            return null;
        }

        [Serializable] class Antwort { public double zeit; public int gefunden; public List<string> meldungen; }

        void Antworte()
        {
            offen = false;
            if (austausch == null) return;
            var a = new Antwort { zeit = Math.Floor((DateTime.UtcNow - DateTime.UnixEpoch).TotalMilliseconds), gefunden = vorher.Count, meldungen = new List<string>(meldungen) };
            if (fehlend.Count > 0)
            {
                List<Transform> welt = Alles();
                foreach (Aenderung f in fehlend) a.meldungen.Add(Hilfe(f, welt));
            }
            try { HubDatei.SchreibeAtomar(Path.Combine(austausch, "welt-antwort.json"), JsonUtility.ToJson(a)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Hub: " + e.Message); }
        }

        static string Hilfe(Aenderung a, List<Transform> welt)
        {
            string[] weg = a.ding.Split('/');
            if (a.nahe != null)
            {
                Transform n = Naechstes(welt, weg, Punkt(a.nahe), out float weit);
                if (n != null) return "„" + a.ding + "“ gibt es nicht bei [" + string.Join(", ", a.nahe) + "], das nächste steht " + Mathf.RoundToInt(weit) + " m entfernt bei " + Ort(Fuss(n)) + ".";
            }
            string kern = weg[weg.Length - 1].Split('(')[0].TrimEnd(' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            var aehnlich = kern.Length < 2 ? new List<string>() : welt.Where(t => t.name.IndexOf(kern, StringComparison.OrdinalIgnoreCase) >= 0).Select(t => t.name).Distinct().Take(6).ToList();
            return "„" + a.ding + "“ gibt es gerade nicht in der Welt." + (aehnlich.Count > 0 ? " Ähnlich: " + string.Join(", ", aehnlich) : "");
        }

        static string Ort(Vector3 p) => "[" + p.x.ToString("0.#") + "; " + p.y.ToString("0.#") + "; " + p.z.ToString("0.#") + "]";

        // ---------- Dinge ----------

        static bool Gilt(string szene)
        {
            if (string.IsNullOrEmpty(szene)) return true;
            Scene s = SceneManager.GetActiveScene();
            return string.Equals(szene, s.path, StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFileNameWithoutExtension(szene), s.name, StringComparison.OrdinalIgnoreCase);
        }

        void Beginne()
        {
            fehlend.Clear();
            fehlend.AddRange(alle.Where(a => Gilt(a.szene)));
            seit = Time.unscaledTime;
            suche = seit + Suchzeit;
            if (fehlend.Count > 0) Suche();
        }

        static List<Transform> Alles() => FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).ToList();

        void Suche()
        {
            List<Transform> welt = Alles();
            // Erst alle finden, dann ändern: Sonst fände der zweite Eintrag das schon verschobene Ding des ersten nicht mehr
            var treffer = new List<KeyValuePair<Aenderung, List<Transform>>>();
            foreach (Aenderung a in fehlend)
            {
                string[] weg = a.ding.Split('/');
                List<Transform> l;
                if (a.nahe != null)
                {
                    Transform n = Naechstes(welt, weg, Punkt(a.nahe), out float weit);
                    l = n != null && weit <= Umkreis ? new List<Transform> { n } : new List<Transform>();
                }
                else l = welt.Where(t => Passt(t, weg)).ToList();
                if (l.Count > 0) treffer.Add(new KeyValuePair<Aenderung, List<Transform>>(a, l));
            }
            foreach (KeyValuePair<Aenderung, List<Transform>> p in treffer)
            {
                fehlend.Remove(p.Key);
                foreach (Transform t in p.Value)
                {
                    if (t == null) continue;
                    try { Wende(p.Key, t); }
                    catch (Exception e) { Debug.LogException(e); meldungen.Add("„" + p.Key.ding + "“: " + e.Message); }
                }
            }
        }

        static bool Passt(Transform t, string[] weg)
        {
            for (int i = weg.Length - 1; i >= 0; i--, t = t.parent)
                if (t == null || !string.Equals(t.name, weg[i].Trim(), StringComparison.Ordinal)) return false;
            return true;
        }

        static Transform Naechstes(List<Transform> welt, string[] weg, Vector3 ort, out float weit)
        {
            Transform best = null;
            weit = float.MaxValue;
            foreach (Transform t in welt)
            {
                if (t == null || !Passt(t, weg)) continue;
                float d = Vector3.Distance(Fuss(t), ort);
                if (d < weit) { weit = d; best = t; }
            }
            return best;
        }

        void Wende(Aenderung a, Transform t)
        {
            // Kopien zuerst, sie gehen vom unveränderten Ding aus
            for (int i = 0; i < a.kopien.Count; i++)
            {
                Vector3? ziel = Ziel(a.kopien[i], t);
                GameObject k = Instantiate(t.gameObject, t.position, t.rotation, t.parent);
                k.transform.localScale = t.localScale;
                k.name = t.name + " Kopie " + (i + 1);
                erzeugt.Add(k);
                Stelle(k.transform, a.kopien[i], ziel, null);
            }
            var v = new Vorher { von = a, t = t, ort = t.localPosition, dreh = t.localRotation, groesse = t.localScale, an = t.gameObject.activeSelf };
            vorher.Add(v);
            Stelle(t, a.lage, Ziel(a.lage, t), v.stoffe);
        }

        /// <summary>Wohin der Fuß des Dings soll. Bei [x, z] steht es auf dem Boden.</summary>
        static Vector3? Ziel(Lage l, Transform t)
        {
            Vector3 fuss = Fuss(t);
            if (l.ort != null) return l.ort.Length == 3 ? Punkt(l.ort) : new Vector3(l.ort[0], Boden(l.ort[0], l.ort[1], fuss.y), l.ort[1]);
            return l.schieb != null ? fuss + Punkt(l.schieb) : (Vector3?)null;
        }

        void Stelle(Transform t, Lage l, Vector3? ziel, List<KeyValuePair<Renderer, Material[]>> stoffe)
        {
            // Immer um die sichtbare Mitte: Bei manchen Dingen liegt der Nullpunkt weit weg
            if (l.dreh != null)
            {
                Vector3 mitte = Grenzen(t).center;
                Quaternion q = Quaternion.Euler(l.dreh[0], l.dreh[1], l.dreh[2]);
                t.SetPositionAndRotation(mitte + q * (t.position - mitte), q * t.rotation);
            }
            if (l.groesse != 1f)
            {
                Vector3 fuss = Fuss(t);
                t.localScale *= l.groesse;
                t.position = fuss + (t.position - fuss) * l.groesse;
            }
            if (ziel.HasValue) t.position += ziel.Value - Fuss(t);
            if (l.farbe.HasValue)
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] alt = r.sharedMaterials, neu = new Material[alt.Length];
                    for (int i = 0; i < alt.Length; i++)
                    {
                        if (alt[i] == null) continue;
                        // Der Name bleibt: Schritte und Einschläge klingen danach
                        neu[i] = new Material(alt[i]) { name = alt[i].name };
                        erzeugt.Add(neu[i]);
                        foreach (string f in new[] { "_BaseColor", "_Color", "_UnlitColor" })
                            if (neu[i].HasProperty(f)) neu[i].SetColor(f, new Color(l.farbe.Value.r, l.farbe.Value.g, l.farbe.Value.b, neu[i].GetColor(f).a));
                    }
                    stoffe?.Add(new KeyValuePair<Renderer, Material[]>(r, alt));
                    r.sharedMaterials = neu;
                }
            if (l.aus) t.gameObject.SetActive(false);
        }

        void Zurueck()
        {
            // Rückwärts, falls zwei Einträge dasselbe Ding ändern
            for (int i = vorher.Count - 1; i >= 0; i--)
            {
                Vorher v = vorher[i];
                foreach (KeyValuePair<Renderer, Material[]> s in v.stoffe) if (s.Key != null) s.Key.sharedMaterials = s.Value;
                if (v.t == null) continue;
                v.t.localPosition = v.ort;
                v.t.localRotation = v.dreh;
                v.t.localScale = v.groesse;
                if (v.t.gameObject.activeSelf != v.an) v.t.gameObject.SetActive(v.an);
            }
            vorher.Clear();
            foreach (UnityEngine.Object o in erzeugt)
            {
                if (o == null) continue;
                // Zerstört wird erst am Ende des Bilds, bis dahin darf die Suche sie nicht finden
                if (o is GameObject g) g.SetActive(false);
                Destroy(o);
            }
            erzeugt.Clear();
        }

        static Vector3 Punkt(float[] z) => new Vector3(z[0], z[1], z[2]);

        internal static Bounds Grenzen(Transform t)
        {
            var b = new Bounds(t.position, Vector3.zero);
            bool erstes = true;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (erstes) { b = r.bounds; erstes = false; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        internal static Vector3 Fuss(Transform t) => Fuss(Grenzen(t));
        internal static Vector3 Fuss(Bounds b) => new Vector3(b.center.x, b.min.y, b.center.z);

        static float Boden(float x, float z, float sonst)
        {
            foreach (Terrain g in Terrain.activeTerrains)
            {
                Vector3 p = g.GetPosition(), n = g.terrainData.size;
                if (x >= p.x && z >= p.z && x <= p.x + n.x && z <= p.z + n.z) return p.y + g.SampleHeight(new Vector3(x, 0f, z));
            }
            return Physics.Raycast(new Vector3(x, sonst + 30f, z), Vector3.down, out RaycastHit t, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? t.point.y : sonst;
        }

        // ---------- Licht ----------

        Light sonne;
        float staerke, gesetzt;
        Color farbe, farbeGesetzt;

        Licht Jetzt() { for (int i = lichter.Count - 1; i >= 0; i--) if (Gilt(lichter[i].szene)) return lichter[i]; return null; }

        /// <summary>Nach allen Skripten des Spiels: Stellt eins die Sonne jedes Bild neu, gilt sein Wert als Ausgangspunkt.</summary>
        void Sonne()
        {
            if (aktuell == null || aktuell.sonne == 1f && aktuell.sonnenfarbe == null) { SonneZurueck(); return; }
            if (sonne == null || !sonne.isActiveAndEnabled) return; // Stimmung sucht die neue
            if (sonne.intensity != gesetzt) staerke = sonne.intensity;
            if (sonne.color != farbeGesetzt) farbe = sonne.color;
            sonne.intensity = staerke * aktuell.sonne;
            sonne.color = aktuell.sonnenfarbe ?? farbe;
            gesetzt = sonne.intensity;
            farbeGesetzt = sonne.color;
        }

        void SonneZurueck()
        {
            if (sonne != null)
            {
                if (sonne.intensity == gesetzt) sonne.intensity = staerke;
                if (sonne.color == farbeGesetzt) sonne.color = farbe;
            }
            sonne = null;
        }

        Licht aktuell;

        void Stimmung()
        {
            aktuell = Jetzt();
            if (aktuell != null && (sonne == null || !sonne.isActiveAndEnabled))
            {
                SonneZurueck();
                foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.isActiveAndEnabled && (sonne == null || l.intensity > sonne.intensity)) sonne = l;
                if (sonne != null) { gesetzt = staerke = sonne.intensity; farbeGesetzt = farbe = sonne.color; }
            }
#if HUB_HDRP
            Schleier();
#endif
        }

#if HUB_HDRP
        Volume schicht;
        Fog dunst;
        ColorAdjustments bild;

        /// <summary>Eigene Schicht über allen Stimmungen des Spiels, nur mit den geänderten Werten. Sie rechnet von dem aus, was gerade darunter gilt.</summary>
        void Schleier()
        {
            if (aktuell == null) { if (schicht != null) schicht.enabled = false; return; }
            if (schicht == null)
            {
                var go = new GameObject("Hub Stimmung");
                go.transform.SetParent(transform, false);
                schicht = go.AddComponent<Volume>();
                schicht.isGlobal = true;
                schicht.priority = 50f;
                schicht.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                dunst = schicht.sharedProfile.Add<Fog>();
                bild = schicht.sharedProfile.Add<ColorAdjustments>();
            }
            schicht.enabled = true;
            float weit = 0f, hell = 0f, satt = 0f, kontrast = 0f;
            Color ton = Color.white;
            foreach (Volume v in FindObjectsByType<Volume>(FindObjectsSortMode.None).Where(v => v != schicht && v.isGlobal && v.weight > 0.5f && v.priority < 90f).OrderBy(v => v.priority))
            {
                VolumeProfile p = v.HasInstantiatedProfile() ? v.profile : v.sharedProfile;
                if (p == null) continue;
                schicht.gameObject.layer = v.gameObject.layer;
                if (p.TryGet(out Fog f) && f.active && f.meanFreePath.overrideState) weit = f.meanFreePath.value;
                if (!p.TryGet(out ColorAdjustments c) || !c.active) continue;
                if (c.postExposure.overrideState) hell = c.postExposure.value;
                if (c.saturation.overrideState) satt = c.saturation.value;
                if (c.contrast.overrideState) kontrast = c.contrast.value;
                if (c.colorFilter.overrideState) ton = c.colorFilter.value;
            }
            Licht l = aktuell;
            Setze(dunst.meanFreePath, weit / l.nebel, l.nebel != 1f && weit > 0f);
            Setze(bild.postExposure, hell + l.helligkeit, l.helligkeit != 0f);
            Setze(bild.saturation, satt + l.saettigung, l.saettigung != 0f);
            Setze(bild.contrast, kontrast + l.kontrast, l.kontrast != 0f);
            Setze(bild.colorFilter, ton * (l.farbton ?? Color.white), l.farbton != null);
        }

        static void Setze<T>(VolumeParameter<T> p, T wert, bool gilt)
        {
            p.overrideState = gilt;
            if (gilt) p.value = wert;
        }
#endif
    }
}
