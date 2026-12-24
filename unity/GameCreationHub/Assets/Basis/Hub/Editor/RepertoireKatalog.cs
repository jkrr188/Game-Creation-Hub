using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Basis.Hub.Editor
{
    /// <summary>Ein Eintrag aus Assets/Basis/Repertoire/katalog.json. Felder, die dort fehlen, stehen auf 0 oder null.</summary>
    public sealed class RepertoireEintrag
    {
        public string id = "", art = "", gruppe = "", name = "", wofuer = "", quelle = "", stufe = "";
        public string[] tags = new string[0];

        // Material
        public float kachelMeter, tiefeCm;
        /// <summary>Dämpft den Glanz, 1 = wie im Bild.</summary>
        public float glaette = 1f;
        public Color? toenung;
        /// <summary>Kennung einer Detailkarte (art "detail") oder null.</summary>
        public string detail;

        // Modell: Breite, Höhe, Tiefe in Metern; weite = Sichtweite, stamm = Radius der Kollision
        public Vector3 masse;
        public int dreiecke;
        public bool streuen;
        public float weite, stamm;
        /// <summary>Namen der Objekte in einem Satz, für den Parameter "teil" von Modell().</summary>
        public string[] teile = new string[0];
        /// <summary>Teil → alle Objekte im Modell, die dazu gehören (Hydrant mit Kappen und Kette). Teile aus nur einem Objekt stehen nicht hier.</summary>
        public Dictionary<string, string[]> objekte = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Faktor, der ein Modell in falscher Größe auf die echte bringt. masse ist schon umgerechnet.</summary>
        public float massstab = 1f;

        // Decal: masse = Breite und Höhe in Metern
        /// <summary>"wand" oder "boden".</summary>
        public string flaeche = "";
        /// <summary>"x" oder "y": in dieser Richtung nahtlos wiederholbar, sonst leer.</summary>
        public string kachelt = "";
        /// <summary>Darf man es beliebig drehen? Falsch zum Beispiel bei sichtbaren Ziegelreihen.</summary>
        public bool drehen = true;

        // Himmel
        public string stimmung = "";
        /// <summary>Höhe der Sonne über dem Horizont in Grad und ihre Stelle im Bild (0 bis 1). NaN = steht nicht im Katalog.</summary>
        public float sonneHoehe = float.NaN, sonneU = float.NaN;
        public float sonnenLux, himmelLux, kelvin, nebelSicht;
        public Color? nebelFarbe;
        /// <summary>Kleinster und größter Belichtungswert, null = steht nicht im Katalog.</summary>
        public Vector2? belichtung;
        public float korrektur;
        /// <summary>Keine klare Sonne im Bild (bedeckt, Dämmerung, Halle): weiches Licht mit weichen Schatten.</summary>
        public bool weich;

        /// <summary>Steht dort etwas, das lebt? Nur dann scheint Licht durch die Flächen mit Durchsicht (Zaun und Etikett nicht).</summary>
        public bool IstPflanze => streuen || Trifft("baum", "strauch", "busch", "pflanze", "pflanzen", "farn", "gras", "laub", "blume", "natur", "tree", "plant", "shrub", "fern", "grass", "flower");

        /// <summary>Kommt eines der Wörter in Kennung, Gruppe oder Suchwörtern vor? Klein und mit ae/oe/ue/ss schreiben.</summary>
        public bool Trifft(params string[] woerter)
        {
            IEnumerable<string> felder = tags.Append(gruppe).Concat(id.Split('_')).Select(RepertoireKatalog.Schlicht);
            return felder.Any(f => woerter.Contains(f));
        }
    }

    /// <summary>
    /// Liest den Katalog des Repertoires und macht aus "rep:&lt;id&gt;" den Ordner im Projekt: Eigen/&lt;id&gt; (im Repo) oder Dateien/&lt;id&gt; (geladen).
    /// Liegt hier und nicht in Basis/Repertoire, weil HubSzenenBau es braucht und das Repertoire seinerseits auf HubSzenenBau aufbaut.
    /// </summary>
    public static class RepertoireKatalog
    {
        public const string Wurzel = "Assets/Basis/Repertoire", Vorsatz = "rep:";

        static Dictionary<string, RepertoireEintrag> eintraege;
        static DateTime stand;

        static string KatalogDatei => HubSzenenBau.Platte(Wurzel + "/katalog.json");

        public static IReadOnlyCollection<RepertoireEintrag> Alle => Lies().Values;

        /// <summary>Ist das ein Verweis wie "rep:asphalt_alt"?</summary>
        public static bool IstVerweis(string pfad)
        {
            return pfad != null && pfad.StartsWith(Vorsatz, StringComparison.Ordinal);
        }

        /// <summary>Liegt diese Datei (Pfad ab Assets/) im Repertoire?</summary>
        public static bool IstDatei(string pfad)
        {
            return pfad != null && pfad.StartsWith(Wurzel + "/", StringComparison.Ordinal);
        }

        /// <summary>Kennung aus "rep:id", "rep:id/datei.fbx" oder "id".</summary>
        public static string Kennung(string verweis)
        {
            string k = IstVerweis(verweis) ? verweis.Substring(Vorsatz.Length) : verweis;
            int strich = k.IndexOf('/');
            return (strich < 0 ? k : k.Substring(0, strich)).Trim();
        }

        /// <summary>Eintrag aus dem Katalog oder null.</summary>
        public static RepertoireEintrag Eintrag(string id)
        {
            return Lies().TryGetValue(Kennung(id), out RepertoireEintrag e) ? e : null;
        }

        /// <summary>
        /// Eintrag zu einem Verweis, null bei gewöhnlichen Ordnern. Für Dateien, die noch nicht im Katalog stehen, ein leerer Eintrag:
        /// So gelten auch dort die Regeln des Repertoires.
        /// </summary>
        public static RepertoireEintrag Zu(string ordner)
        {
            return IstVerweis(ordner) ? Eintrag(ordner) ?? new RepertoireEintrag { id = Kennung(ordner), name = Kennung(ordner) } : null;
        }

        /// <summary>Liegen die Dateien auf der Platte?</summary>
        public static bool Vorhanden(string id)
        {
            return OrdnerOderNull(Kennung(id)) != null;
        }

        /// <summary>Ordner (oder Datei darin) ab Assets/. Fehlt er, gibt es einen Hinweis mit dem Befehl zum Laden.</summary>
        public static string Ordner(string verweis)
        {
            string id = Kennung(verweis);
            string rest = verweis.Substring(verweis.IndexOf(id, StringComparison.Ordinal) + id.Length);
            string ordner = OrdnerOderNull(id);
            if (ordner == null)
            {
                ordner = Wurzel + "/Dateien/" + id;
                HubSzenenBau.Hinweis(Eintrag(id) != null
                    ? "Aus dem Repertoire fehlt " + id + ". Laden: " + LadeBefehl(id)
                    : "Das Repertoire kennt \"" + id + "\" nicht." + Aehnliche(id));
            }
            return ordner + rest;
        }

        public static string LadeBefehl(string id)
        {
            return "node tools/unity/hub.mjs holen " + Kennung(id);
        }

        /// <summary>Katalog beim nächsten Zugriff neu lesen.</summary>
        internal static void Vergiss()
        {
            eintraege = null;
        }

        static string OrdnerOderNull(string id)
        {
            foreach (string o in new[] { "/Eigen/", "/Dateien/" })
            {
                string voll = HubSzenenBau.Platte(Wurzel + o + id);
                if (id.Length > 0 && Directory.Exists(voll) && Directory.EnumerateFileSystemEntries(voll).Any()) return Wurzel + o + id;
            }
            return null;
        }

        /// <summary>Hilft bei Tippfehlern: Kennungen mit einem gemeinsamen Wort.</summary>
        static string Aehnliche(string id)
        {
            string[] worte = id.Split('_').Where(w => w.Length > 2).ToArray();
            string[] nah = Lies().Keys.Where(k => worte.Any(w => k.Contains(w))).OrderBy(k => k, StringComparer.Ordinal).Take(6).ToArray();
            return nah.Length == 0 ? " Suchen: node tools/unity/hub.mjs suchen" : " Ähnlich: " + string.Join(", ", nah);
        }

        internal static string Schlicht(string wort)
        {
            return wort.ToLowerInvariant().Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("ß", "ss");
        }

        // ---------- Lesen ----------

        static Dictionary<string, RepertoireEintrag> Lies()
        {
            string datei = KatalogDatei;
            DateTime jetzt = File.Exists(datei) ? File.GetLastWriteTimeUtc(datei) : DateTime.MinValue;
            if (eintraege != null && jetzt == stand) return eintraege;
            stand = jetzt;
            eintraege = new Dictionary<string, RepertoireEintrag>(StringComparer.Ordinal);
            if (jetzt == DateTime.MinValue)
            {
                HubSzenenBau.Hinweis("Der Katalog " + Wurzel + "/katalog.json fehlt (node tools/unity/repertoire.mjs katalog)");
                return eintraege;
            }
            if (!HubJson.Lies(File.ReadAllText(datei), out object alles))
            {
                HubSzenenBau.Hinweis("Der Katalog " + Wurzel + "/katalog.json ist kaputt");
                return eintraege;
            }
            // Entweder direkt eine Liste oder ein Objekt mit einer Liste darin ("eintraege").
            var liste = alles as List<object> ?? (HubJson.Feld(alles, "eintraege") as List<object>)
                ?? (alles as Dictionary<string, object>)?.Values.OfType<List<object>>().FirstOrDefault() ?? new List<object>();
            foreach (object roh in liste)
            {
                RepertoireEintrag e = Aus(roh);
                if (e.id.Length > 0) eintraege[e.id] = e;
            }
            return eintraege;
        }

        static RepertoireEintrag Aus(object roh)
        {
            object sonne = HubJson.Feld(roh, "sonne");
            float[] masse = Zahlen(roh, "masse"), hell = Zahlen(roh, "belichtung");
            var e = new RepertoireEintrag
            {
                id = Text(roh, "id"),
                art = Text(roh, "art"),
                gruppe = Text(roh, "gruppe"),
                name = Text(roh, "name"),
                wofuer = Text(roh, "wofuer"),
                quelle = Text(roh, "quelle"),
                stufe = Text(roh, "stufe"),
                tags = Texte(HubJson.Feld(roh, "tags")),
                kachelMeter = Zahl(roh, "kachelMeter", 0f),
                tiefeCm = Zahl(roh, "tiefeCm", 0f),
                glaette = Zahl(roh, "glaette", 1f),
                toenung = Farbe(roh, "toenung"),
                detail = HubJson.Feld(roh, "detail") as string,
                dreiecke = (int)Zahl(roh, "dreiecke", 0f),
                streuen = HubJson.Feld(roh, "streuen") is bool s && s,
                weite = Zahl(roh, "weite", 0f),
                stamm = Zahl(roh, "stamm", 0f),
                massstab = Zahl(roh, "massstab", 1f),
                flaeche = Text(roh, "flaeche"),
                kachelt = Text(roh, "kachelt"),
                drehen = !(HubJson.Feld(roh, "drehen") is bool d) || d,
                stimmung = Text(roh, "stimmung"),
                sonneHoehe = Zahl(sonne, "hoehe", float.NaN),
                sonneU = Zahl(sonne, "u", float.NaN),
                sonnenLux = Zahl(roh, "sonnenLux", 0f),
                himmelLux = Zahl(roh, "himmelLux", 0f),
                kelvin = Zahl(roh, "kelvin", 0f),
                nebelSicht = Zahl(roh, "nebelSicht", 0f),
                nebelFarbe = Farbe(roh, "nebelFarbe"),
                korrektur = Zahl(roh, "korrektur", 0f),
                weich = HubJson.Feld(roh, "weich") is bool w && w,
            };
            if (masse.Length >= 2) e.masse = new Vector3(masse[0], masse[1], masse.Length > 2 ? masse[2] : 0f);
            if (hell.Length == 2) e.belichtung = new Vector2(hell[0], hell[1]);
            // teile: Liste aus Namen oder aus Objekten mit "name"
            if (HubJson.Feld(roh, "teile") is List<object> teile)
            {
                e.teile = teile.Select(t => t as string ?? HubJson.Feld(t, "name") as string).Where(t => !string.IsNullOrEmpty(t)).ToArray();
                foreach (object t in teile)
                {
                    string[] objekte = Texte(HubJson.Feld(t, "objekte"));
                    if (objekte.Length > 0) e.objekte[Text(t, "name")] = objekte;
                }
            }
            return e;
        }

        static string Text(object roh, string feld)
        {
            return HubJson.Feld(roh, feld) as string ?? "";
        }

        static string[] Texte(object liste)
        {
            return liste is List<object> l ? l.OfType<string>().ToArray() : new string[0];
        }

        static float Zahl(object roh, string feld, float sonst)
        {
            return HubJson.Feld(roh, feld) is double d ? (float)d : sonst;
        }

        static float[] Zahlen(object roh, string feld)
        {
            return HubJson.Feld(roh, feld) is List<object> l ? l.OfType<double>().Select(d => (float)d).ToArray() : new float[0];
        }

        static Color? Farbe(object roh, string feld)
        {
            float[] z = Zahlen(roh, feld);
            return z.Length >= 3 ? new Color(z[0], z[1], z[2]) : (Color?)null;
        }
    }
}
