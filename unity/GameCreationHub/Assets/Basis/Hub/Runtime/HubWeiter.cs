using System;
using System.IO;
using UnityEngine;

namespace Basis.Hub
{
    /// <summary>
    /// Weiterspielen nach dem Neuladen: Ist ein neuer Stand gebaut, startet der Hub das Programm neu. Ein Spiel, das sich hier
    /// anmeldet, macht danach an derselben Stelle weiter:
    /// <code>
    /// // beim Start, bevor das Menü kommt:
    /// HubWeiter.Sichern = () => laeuft ? new Stelle { ort = figur.position, zeit = zeit } : null;
    /// if (HubWeiter.Hole(out Stelle s)) { … dorthin setzen und gleich loslegen }
    /// </code>
    /// Nur sichern, was zum Spielverlauf gehört (Ort, Zeit, Punkte), nie Stellwerte: Die alten würden den neuen Stand überdecken.
    /// </summary>
    public static class HubWeiter
    {
        /// <summary>
        /// Liefert den Spielverlauf als [Serializable]-Objekt mit öffentlichen Feldern. null = gerade gibt es nichts zu merken (Menü).
        /// Wer sich nie anmeldet, wird nicht von selbst neu geladen, sonst wäre der Lauf weg.
        /// </summary>
        public static Func<object> Sichern;

        /// <summary>false = gerade nicht von selbst neu laden, erst mit F9: Der Lauf ließe sich nicht fortsetzen (Geisterjagd, Ergebnisseite). Ohne Eintrag immer ja.</summary>
        public static Func<bool> VonSelbst;

        internal static bool LaedtSelbst
        {
            get
            {
                try { return Sichern != null && (VonSelbst == null || VonSelbst()); }
                catch (Exception e) { Debug.LogException(e); return false; }
            }
        }

        static string text;

        /// <summary>Holt den gesicherten Verlauf. Genau einmal true, danach und bei einem normalen Start false.</summary>
        public static bool Hole<T>(out T stand) where T : class
        {
            if (!Sieh(out stand)) return false;
            text = null;
            return true;
        }

        /// <summary>Wie Hole, lässt den Verlauf aber liegen: für Spiele, die erst noch die richtige Szene laden müssen.</summary>
        public static bool Sieh<T>(out T stand) where T : class
        {
            stand = null;
            if (string.IsNullOrEmpty(text)) return false;
            try { stand = JsonUtility.FromJson<T>(text); }
            catch (ArgumentException) { text = null; }
            return stand != null;
        }

        /// <summary>Verlauf als Text. Ein Fehler im Spiel darf das Neuladen nicht verhindern.</summary>
        internal static string Text()
        {
            try
            {
                object o = Sichern?.Invoke();
                return o == null ? "" : JsonUtility.ToJson(o);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return "";
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Beginne()
        {
            Sichern = null;
            VonSelbst = null;
            text = null;
            if (Application.isEditor || HubDatei.Argument("-hubPruefung") != null) return;
            string pfad = HubDatei.Argument("-hubWeiter");
            if (string.IsNullOrEmpty(pfad)) return;
            try { text = File.ReadAllText(pfad); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("Hub: Der Spielverlauf ist nicht lesbar: " + e.Message); }
        }
    }
}
