using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Basis.Hub
{
    /// <summary>
    /// Stellwerte des Spiels, live änderbar. Reihenfolge: Regler im Hub (Datei hinter "-hubWerte"),
    /// dann werte.json des Spiels, dann die Vorgabe im Code.
    /// Werte in Update lesen oder auf Geaendert hören, dann wirken die Regler sofort.
    /// </summary>
    public static class HubWerte
    {
        const float Abstand = 0.5f;

        static readonly Dictionary<string, object> spiel = new Dictionary<string, object>();
        static readonly Dictionary<string, object> regler = new Dictionary<string, object>();
        static string spielDatei, reglerDatei;
        static long spielStand, reglerStand;
        static bool bereit;

        /// <summary>Mindestens ein Wert hat sich geändert, während das Spiel läuft.</summary>
        public static event Action Geaendert;

        public static float Zahl(string key, float vorgabe)
        {
            object w = Hole(key);
            if (w is double d) return (float)d;
            if (w is bool b) return b ? 1f : 0f;
            if (w is string s && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) return f;
            return vorgabe;
        }

        public static int Ganz(string key, int vorgabe)
        {
            return Mathf.RoundToInt(Zahl(key, vorgabe));
        }

        public static bool An(string key, bool vorgabe)
        {
            object w = Hole(key);
            if (w is bool b) return b;
            if (w is double d) return Math.Abs(d) > 1e-9;
            if (w is string s)
            {
                s = s.Trim().ToLowerInvariant();
                if (s == "true" || s == "an" || s == "ja" || s == "1") return true;
                if (s == "false" || s == "aus" || s == "nein" || s == "0") return false;
            }
            return vorgabe;
        }

        public static string Text(string key, string vorgabe)
        {
            object w = Hole(key);
            if (w is string s) return s;
            if (w is double d) return d.ToString(CultureInfo.InvariantCulture);
            if (w is bool b) return b ? "true" : "false";
            return vorgabe;
        }

        /// <summary>Liest eine bestimmte werte.json. Im Spiel nicht nötig, das Bauwerkzeug nutzt es beim Szenenbau.</summary>
        public static void Lade(string pfad)
        {
            bereit = true;
            spielDatei = pfad;
            reglerDatei = HubDatei.Argument("-hubWerte");
            spielStand = reglerStand = 0;
            spiel.Clear();
            regler.Clear();
            Pruefe();
        }

        static object Hole(string key)
        {
            if (!bereit) Lade(SpielDatei());
            if (regler.TryGetValue(key, out object w) && w != null) return w;
            return spiel.TryGetValue(key, out w) ? w : null;
        }

        static string SpielDatei()
        {
            if (!Application.isEditor) return Path.Combine(Application.dataPath, "..", "werte.json");
            // Im Editor: Assets/Spiele/<slug>/ der offenen Szene.
            string[] teile = SceneManager.GetActiveScene().path.Split('/');
            return teile.Length > 3 && teile[1] == "Spiele"
                ? Path.Combine(Application.dataPath, "Spiele", teile[2], "werte.json")
                : null;
        }

        /// <summary>Liest geänderte Dateien neu. true = ein Wert ist jetzt anders.</summary>
        static bool Pruefe()
        {
            bool a = Datei(spielDatei, "regler", spiel, ref spielStand);
            bool b = Datei(reglerDatei, "werte", regler, ref reglerStand);
            return a || b;
        }

        static bool Datei(string pfad, string liste, Dictionary<string, object> ziel, ref long stand)
        {
            if (string.IsNullOrEmpty(pfad)) return false;
            try
            {
                if (!File.Exists(pfad)) return false;
                long neu = File.GetLastWriteTimeUtc(pfad).Ticks;
                if (neu == stand) return false;
                // Kaputt oder halb geschrieben: alte Werte behalten, beim nächsten Mal wieder versuchen.
                if (!HubJson.Lies(File.ReadAllText(pfad), out object wurzel)) return false;
                if (!(HubJson.Feld(wurzel, liste) is List<object> eintraege)) return false;
                stand = neu;

                var frisch = new Dictionary<string, object>();
                foreach (object e in eintraege)
                    if (HubJson.Feld(e, "key") is string key && key.Length > 0) frisch[key] = HubJson.Feld(e, "wert");

                bool anders = frisch.Count != ziel.Count;
                foreach (KeyValuePair<string, object> p in frisch)
                    if (!ziel.TryGetValue(p.Key, out object alt) || !Equals(alt, p.Value)) anders = true;
                if (!anders) return false;
                ziel.Clear();
                foreach (KeyValuePair<string, object> p in frisch) ziel[p.Key] = p.Value;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen()
        {
            bereit = false;
            Geaendert = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Starte()
        {
            if (!Application.isEditor && HubDatei.Argument("-hubWerte") == null) return;
            var go = new GameObject("Hub Werte") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Waechter>();
        }

        sealed class Waechter : MonoBehaviour
        {
            float naechste;

            void Update()
            {
                if (Time.unscaledTime < naechste) return;
                naechste = Time.unscaledTime + Abstand;
                if (!bereit || !Pruefe()) return;
                try { Geaendert?.Invoke(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }
}
