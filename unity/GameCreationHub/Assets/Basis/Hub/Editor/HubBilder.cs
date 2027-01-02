using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Basis.Hub.Editor
{
    /// <summary>
    /// Bilder einer Szene ohne Programm und ohne Fenster, alles in einem Unity-Start, auch während Joni spielt:
    ///   Unity -batchmode -quit -executeMethod Basis.Hub.Editor.HubBilder.Lauf -hubSzenenPfade &lt;a.unity,b.unity&gt; -hubFotos &lt;ordner&gt; [-hubBau Klasse.Methode [-hubSzenen id,id]] [-hubAn Name]
    /// Baut zuerst die Szenen mit der Methode des Spiels (-hubBau), öffnet sie dann und zeichnet jeden FotoPunkt im Editor.
    /// Was erst im laufenden Spiel entsteht (Gras, Publikum, Partikel, Anzeigen), fehlt auf diesen Bildern.
    /// Wirft nur, wenn der Bau scheitert. Was mit den Bildern war, steht in bilder.json.
    /// </summary>
    public static class HubBilder
    {
        // HDRP braucht ein paar Bilder, bis Belichtung, Umgebungslicht und Kantenglättung stehen; im Editor zählt jedes Zeichnen als neues Bild.
        const int Breite = 1600, Hoehe = 900, ErsteRunden = 40, Runden = 20, JeSzene = 8;

        [Serializable] class Foto { public string datei = "", szene = "", titel = ""; }
        [Serializable] class Bericht { public List<Foto> bilder = new List<Foto>(); public List<string> meldungen = new List<string>(); }

        public static void Lauf()
        {
            string ziel = HubDatei.Argument("-hubFotos") ?? throw new ArgumentException("Es fehlt -hubFotos <ordner>");
            string[] pfade = (HubDatei.Argument("-hubSzenenPfade") ?? throw new ArgumentException("Es fehlt -hubSzenenPfade")).Split(',');
            string bau = HubDatei.Argument("-hubBau");
            if (!string.IsNullOrEmpty(bau)) Baue(bau);

            var bericht = new Bericht();
            bool strom = QualitySettings.streamingMipmapsActive, nachladen = ShaderUtil.allowAsyncCompilation;
            try
            {
                Directory.CreateDirectory(ziel);
                string grund = HubSzenenBau.PipelineFehler();
                if (grund != null) throw new InvalidOperationException(grund);
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) throw new InvalidOperationException("Unity hat keine Grafikkarte gefunden.");
                // Sonst sind auf den ersten Bildern türkise Platzhalter und verwaschene Texturen.
                ShaderUtil.allowAsyncCompilation = false;
                QualitySettings.streamingMipmapsActive = false;
                foreach (string pfad in pfade)
                {
                    if (!File.Exists(pfad)) { bericht.meldungen.Add("Die Szene " + pfad + " gibt es noch nicht."); continue; }
                    try { Szene(pfad, pfade.Length > 1, ziel, HubDatei.Argument("-hubAn"), bericht); }
                    catch (Exception e) { Debug.LogException(e); bericht.meldungen.Add(Path.GetFileNameWithoutExtension(pfad) + ": " + e.Message); }
                }
            }
            catch (Exception e) { Debug.LogException(e); bericht.meldungen.Add(e.Message); }
            finally
            {
                QualitySettings.streamingMipmapsActive = strom;
                ShaderUtil.allowAsyncCompilation = nachladen;
            }
            HubDatei.SchreibeAtomar(Path.Combine(ziel, "bilder.json"), JsonUtility.ToJson(bericht));
        }

        /// <summary>Ruft die Bau-Methode des Spiels auf („Klasse.Methode“ wie bei -executeMethod).</summary>
        static void Baue(string name)
        {
            int punkt = name.LastIndexOf('.');
            Type typ = punkt < 1 ? null : AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name.Substring(0, punkt))).FirstOrDefault(t => t != null);
            MethodInfo m = typ?.GetMethod(name.Substring(punkt + 1), BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (m == null) throw new MissingMethodException("Die Bau-Methode " + name + " gibt es nicht.");
            try { m.Invoke(null, null); }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                // Mit dem Stapel des Spiels ins Log, damit der Hub die Zeile nennen kann
                Debug.LogException(e.InnerException);
                throw new InvalidOperationException("Der Bau ist abgebrochen: " + e.InnerException.Message);
            }
        }

        static void Szene(string pfad, bool mehrere, string ziel, string an, Bericht bericht)
        {
            EditorSceneManager.OpenScene(pfad, OpenSceneMode.Single);
            string szene = Path.GetFileNameWithoutExtension(pfad);
            Camera vorlage = Camera.main;
            if (vorlage == null) vorlage = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.targetTexture == null);

            // Zwischen zwei Aufnahmen vergeht im Editor keine Zeit: Die Belichtung muss springen. Nur im Speicher, gesichert wird hier nichts.
            foreach (Volume v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.sharedProfile != null && v.sharedProfile.TryGet(out Exposure b)) b.adaptationMode.Override(AdaptationMode.Fixed);
            foreach (Canvas c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.renderMode != RenderMode.WorldSpace) c.enabled = false;
            ReflectionProbe.UpdateCachedState();

            var go = new GameObject("Hub Bild");
            var kamera = go.AddComponent<Camera>();
            if (vorlage != null) kamera.CopyFrom(vorlage);
            var hd = go.AddComponent<HDAdditionalCameraData>();
            if (vorlage != null && vorlage.TryGetComponent(out HDAdditionalCameraData alt)) alt.CopyTo(hd);
            hd.volumeAnchorOverride = null;
            hd.hasPersistentHistory = true; // sonst vergisst HDRP Belichtung und Glättung zwischen zwei Zeichnungen
            hd.allowDynamicResolution = false;
            kamera.enabled = false;
            kamera.rect = new Rect(0f, 0f, 1f, 1f);
            float normal = vorlage != null ? vorlage.fieldOfView : 60f;

            bool erstes = true;
            void Nimm(string titel, Vector3 ort, Quaternion blick, float winkel)
            {
                go.transform.SetPositionAndRotation(ort, blick);
                kamera.fieldOfView = winkel > 1f ? winkel : normal;
                string datei = Name((mehrere ? szene + "-" : "") + titel, bericht);
                File.WriteAllBytes(Path.Combine(ziel, datei), Zeichne(kamera, erstes ? ErsteRunden : Runden));
                erstes = false;
                bericht.bilder.Add(new Foto { datei = datei, szene = szene, titel = titel });
            }

            if (!string.IsNullOrEmpty(an))
            {
                if (!Finde(an, false, out Transform ding, out Bounds box) && !Zeige(an, out ding, out box)) bericht.meldungen.Add(szene + ": „" + an + "“ gibt es in der Szene nicht.");
                else
                {
                    Vector3 vorn = Vector3.ProjectOnPlane(ding.forward, Vector3.up).normalized;
                    if (vorn.sqrMagnitude < 0.5f) vorn = Vector3.forward;
                    Vector3 rechts = Vector3.Cross(Vector3.up, vorn);
                    float weit = box.extents.magnitude / Mathf.Sin(20f * Mathf.Deg2Rad);
                    void Um(string titel, Vector3 richtung, float naeher) { Vector3 ort = box.center + richtung.normalized * (weit * naeher); Nimm(titel, ort, Quaternion.LookRotation(box.center - ort, Vector3.up), 40f); }
                    Um("ding-vorn", vorn - rechts * 0.7f + Vector3.up * 0.35f, 1f);
                    Um("ding-hinten", -vorn + rechts * 0.7f + Vector3.up * 0.35f, 1f);
                    Um("ding-seite", -rechts + Vector3.up * 0.1f, 0.95f);
                    Um("ding-nah", vorn - rechts * 0.5f + Vector3.up * 0.2f, 0.55f);
                }
                return;
            }

            FotoPunkt[] punkte = UnityEngine.Object.FindObjectsByType<FotoPunkt>(FindObjectsSortMode.None)
                .OrderBy(p => p.transform.GetSiblingIndex()).ThenBy(p => p.titel, StringComparer.Ordinal).Take(JeSzene).ToArray();
            foreach (FotoPunkt p in punkte) Nimm(p.titel, p.transform.position, p.transform.rotation, p.blickwinkel);
            if (punkte.Length == 0 && vorlage != null) Nimm("kamera", vorlage.transform.position, vorlage.transform.rotation, 0f);
            if (punkte.Length == 0 && vorlage == null) bericht.meldungen.Add(szene + ": weder FotoPunkt noch Kamera.");
        }

        /// <summary>Genauer Name vor „beginnt mit“ vor „enthält“; unter gleichen das größte Ding, das man sieht.</summary>
        static bool Finde(string name, bool ausgeschaltet, out Transform ding, out Bounds box)
        {
            ding = null;
            box = default;
            int beste = 0;
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(ausgeschaltet ? FindObjectsInactive.Include : FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                int guete = string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase) ? 3
                    : t.name.StartsWith(name, StringComparison.OrdinalIgnoreCase) ? 2
                    : t.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0;
                if (guete == 0 || guete < beste) continue;
                Renderer[] r = t.GetComponentsInChildren<Renderer>(ausgeschaltet).Where(x => x is MeshRenderer || x is SkinnedMeshRenderer).ToArray();
                if (r.Length == 0) continue;
                Bounds b = r[0].bounds;
                foreach (Renderer x in r) b.Encapsulate(x.bounds);
                if (guete == beste && b.size.sqrMagnitude <= box.size.sqrMagnitude) continue;
                beste = guete;
                ding = t;
                box = b;
            }
            return ding != null;
        }

        /// <summary>Vorlagen liegen oft ausgeschaltet in der Szene, erst das Spiel stellt sie auf (Wagen im Schrott-Derby): für die Bilder einschalten. Gesichert wird das nicht.</summary>
        static bool Zeige(string name, out Transform ding, out Bounds box)
        {
            if (!Finde(name, true, out ding, out box)) return false;
            for (Transform t = ding; t != null; t = t.parent) t.gameObject.SetActive(true);
            Renderer[] r = ding.GetComponentsInChildren<Renderer>().Where(x => x is MeshRenderer || x is SkinnedMeshRenderer).ToArray();
            if (r.Length == 0) return false;
            box = r[0].bounds;
            foreach (Renderer x in r) box.Encapsulate(x.bounds);
            return true;
        }

        static byte[] Zeichne(Camera kamera, int runden)
        {
            var bild = new RenderTexture(Breite, Hoehe, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var lesen = new Texture2D(Breite, Hoehe, TextureFormat.RGB24, false);
            RenderTexture alt = RenderTexture.active;
            try
            {
                bild.Create();
                kamera.targetTexture = bild;
                for (int i = 0; i < runden; i++) kamera.Render();
                RenderTexture.active = bild;
                lesen.ReadPixels(new Rect(0f, 0f, Breite, Hoehe), 0, 0);
                return lesen.EncodeToJPG(90);
            }
            finally
            {
                RenderTexture.active = alt;
                kamera.targetTexture = null;
                bild.Release();
                UnityEngine.Object.DestroyImmediate(bild);
                UnityEngine.Object.DestroyImmediate(lesen);
            }
        }

        static string Name(string titel, Bericht bericht)
        {
            string s = "bild-" + HubPruefung.DateiName(titel), frei = s;
            for (int n = 2; bericht.bilder.Any(b => b.datei == frei + ".jpg"); n++) frei = s + "-" + n;
            return frei + ".jpg";
        }
    }
}
