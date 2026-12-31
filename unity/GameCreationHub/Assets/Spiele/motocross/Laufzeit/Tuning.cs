using System;
using System.Collections.Generic;
using System.Linq;

/// Die Werkstatt: Teile zum Umbauen, fertige Pakete und der Aufbau eines Bikes. Reine Zahlen, das Menü zeigt sie, Fuhrpark baut die Teile an, Fahrwerk fährt damit
namespace Mx
{
    /// Steckplätze. Reihenfolge = Platz in Aufbau.teile, neue nur hinten anhängen
    public enum Steck { Motor, Auspuff, Uebersetzung, Fahrwerk, Reifen, Bremsen, Lenker, Schutz }

    /// Ein Teil. Die Zahlen sind Faktoren auf das, was das Bike ab Werk hat (1 = wie Serie). Jedes Teil hat einen Vorteil und einen Preis
    public class Teil
    {
        /// plus und minus = je ein kurzer Satzteil für die Karte
        public string id, name, text, plus = "", minus = "";
        /// Andere Beschreibung fürs E-Bike, leer = dieselbe
        public string elektro = "";
        public string Text(Bike b) => elektro != "" && b?.motor == MotorArt.Elektro ? elektro : text;
        public Steck steck;
        /// Antrieb. unten/oben = Kraft bei niedriger und hoher Drehzahl · gang = Faktor auf alle Gänge (kurz < 1 < lang, mit Zugkraft und Endtempo)
        public float leistung = 1, unten = 1, oben = 1, gang = 1, ansprechen = 1, schwung = 1, motorbremse = 1, wheelie = 1, heck = 1;
        /// gewicht in kg dazu oder weg
        public float gewicht, bremse = 1, blockiert = 1, lenkung = 1, nicken = 1, drehen = 1;
        /// Fahrwerk: Federhärte · was Fehler verzeiht · wie hart Stämme, Steine und Wurzeln durchkommen · wie schnell das Schlingern aufhört
        public float federweg = 1, standfest = 1, hart = 1, ruhe = 1;
        /// Reifen: Halt in loser Erde, auf fester Erde, im Matsch, auf Holz und Stein · Rollwiderstand auf festem Boden in m/s²
        public float sand = 1, fest = 1, matsch = 1, fels = 1, walk;
        /// Prallt an Ästen und Stämmen ab, die man nur streift: bis zu diesem Tempo quer dazu (m/s)
        public float schutz;
        public bool Serie => id == "serie";
        /// Der Elektromotor hat keinen Auspuff
        public bool Passt(Bike b) => steck != Steck.Auspuff || Serie || b == null || b.motor != MotorArt.Elektro;
    }

    public class Paket
    {
        public string id, name, text;
        /// Kennung je Steckplatz, wie Aufbau.teile
        public string[] teile;
    }

    public static class Tuning
    {
        public static readonly int PLAETZE = Enum.GetValues(typeof(Steck)).Length;
        public static readonly string[] STECK = { "Motor", "Auspuff", "Übersetzung", "Fahrwerk", "Reifen", "Bremsen", "Lenker", "Schutz" };

        static Teil Serie(Steck s, string text) => new() { id = "serie", name = "Serie", text = text, steck = s };
        /// Je Steckplatz steht die Serie vorn
        public static readonly Teil[] Alle =
        {
            Serie(Steck.Motor, "Ausgewogen, so wie das Bike gedacht ist."),
            new() { steck = Steck.Motor, id = "drehmoment", name = "Drehmoment", text = "Mehr Hub, schwere Kurbelwelle. Zieht aus jeder Ecke, oben geht die Luft aus.", elektro = "Stärkere Wicklung, mehr Strom beim Anfahren. Zieht aus jeder Ecke, oben lässt er nach.", plus = "Druck von unten", minus = "oben zäh", unten = 1.24f, oben = .91f, schwung = 1.25f, ansprechen = .92f, motorbremse = 1.1f, heck = .92f },
            new() { steck = Steck.Motor, id = "drehzahl", name = "Drehzahl", text = "Scharfe Nockenwelle, leichte Kurbel. Oben schreit er, unten passiert wenig.", elektro = "Leichter Rotor, der schneller drehen darf. Oben kommt viel, unten passiert wenig.", plus = "oben viel Kraft", minus = "unten schwach", unten = .79f, oben = 1.13f, schwung = .75f, ansprechen = 1.12f, motorbremse = .85f, heck = 1.12f },
            new() { steck = Steck.Motor, id = "werks", name = "Werksmotor", text = "Überall mehr Kraft. Dafür hängt er giftig am Gas und verzeiht wenig.", plus = "mehr Kraft überall", minus = "giftig, Heck kommt schnell", leistung = 1.09f, ansprechen = 1.35f, wheelie = 1.18f, heck = 1.28f, standfest = .95f },

            Serie(Steck.Auspuff, "Leise genug und überall brauchbar."),
            new() { steck = Steck.Auspuff, id = "titan", name = "Titan", text = "Leicht und offen. Mehr Kraft oben, unten fehlt etwas Druck.", plus = "leichter, oben kräftiger", minus = "unten etwas dünner", gewicht = -2.5f, unten = .93f, oben = 1.075f, heck = 1.06f },
            new() { steck = Steck.Auspuff, id = "leise", name = "Leise", text = "Langer Dämpfer. Sanfte Kraft, die das Hinterrad am Boden hält.", plus = "sanfter Zug, mehr Halt", minus = "schwerer, oben zugeschnürt", gewicht = 2, unten = 1.06f, oben = .95f, heck = .8f, ansprechen = .92f },

            Serie(Steck.Uebersetzung, "Passt zu allen Strecken."),
            new() { steck = Steck.Uebersetzung, id = "kurz", name = "Kurz", text = "Größeres Kettenrad. Springt aus den Kurven, dreht auf Geraden aus.", plus = "stärkerer Antritt", minus = "weniger Endtempo", gang = .91f },
            new() { steck = Steck.Uebersetzung, id = "lang", name = "Lang", text = "Kleineres Kettenrad. Rennt auf langen Geraden, braucht aber Anlauf.", plus = "mehr Endtempo", minus = "träger Antritt", gang = 1.1f },

            Serie(Steck.Fahrwerk, "Mittelweg zwischen Komfort und großen Sprüngen."),
            new() { steck = Steck.Fahrwerk, id = "weich", name = "Weich", text = "Schluckt Wurzeln, Steine und Stämme. Bei großen Sprüngen schlägt es durch.", plus = "ruhig über Wurzeln und Steine", minus = "schlägt bei großen Sprüngen durch", federweg = .76f, hart = .62f, ruhe = 1.25f, lenkung = .98f },
            new() { steck = Steck.Fahrwerk, id = "hart", name = "Hart", text = "Trägt die größten Sprünge. Auf Wurzeln und Steinen springt es herum.", plus = "steckt große Sprünge weg", minus = "bockt auf Wurzeln und Steinen", federweg = 1.28f, hart = 1.3f, ruhe = .85f, lenkung = 1.02f },
            new() { steck = Steck.Fahrwerk, id = "werks", name = "Werks", text = "Straff und genau, wie auf Schienen. Fehler gibt es ungefiltert zurück.", plus = "lenkt sehr genau", minus = "verzeiht wenig", federweg = 1.14f, hart = 1.34f, lenkung = 1.05f, standfest = .91f, ruhe = .9f },

            Serie(Steck.Reifen, "Mittlere Stollen für mittlere Erde."),
            new() { steck = Steck.Reifen, id = "sand", name = "Weichboden", text = "Hohe, weit gesetzte Stollen. Gräbt sich durch lose Erde und Matsch, schmiert auf hartem Boden.", plus = "Halt in loser Erde und Matsch", minus = "schmiert auf hartem Boden", sand = 1.14f, matsch = 1.18f, fest = .90f, fels = .9f, walk = .35f },
            new() { steck = Steck.Reifen, id = "hart", name = "Hartboden", text = "Viele niedrige Stollen. Beißt auf fester Erde, schwimmt in loser und im Matsch.", plus = "Halt auf fester Erde", minus = "schwimmt in loser Erde und Matsch", sand = .91f, matsch = .82f, fest = 1.10f, fels = .95f, walk = -.12f },
            new() { steck = Steck.Reifen, id = "enduro", name = "Enduro", text = "Weicher Gummi, wenig Druck. Klebt auf Wurzeln und Steinen, ist auf schnellen Bahnen schwammig.", plus = "klebt auf Wurzeln und Steinen", minus = "schwammig bei Tempo", sand = .96f, matsch = 1.04f, fest = .92f, fels = 1.42f, walk = .4f },

            Serie(Steck.Bremsen, "Gut dosierbar."),
            new() { steck = Steck.Bremsen, id = "gross", name = "Große Scheibe", text = "Größere Scheibe vorn. Man bremst später, das Vorderrad blockiert aber leichter.", plus = "kürzerer Bremsweg", minus = "blockiert vorn leichter, schwerer", gewicht = 1.5f, bremse = 1.17f, blockiert = .86f, standfest = .96f },

            Serie(Steck.Lenker, "Normale Höhe."),
            new() { steck = Steck.Lenker, id = "hoch", name = "Hoch", text = "Steht gut im Stehen. Ruhig auf Wurzeln und Wellen, dafür träger in engen Ecken.", plus = "ruhig im Stehen", minus = "lenkt träger ein", lenkung = .97f, ruhe = 1.5f, hart = .92f, standfest = 1.06f },
            new() { steck = Steck.Lenker, id = "flach", name = "Flach", text = "Mehr Gewicht aufs Vorderrad. Lenkt schnell, wird auf Wellen nervös.", plus = "lenkt schneller", minus = "nervös auf Wellen", lenkung = 1.06f, drehen = 1.08f, ruhe = .7f, hart = 1.05f, standfest = .95f },

            Serie(Steck.Schutz, "Nackt und leicht."),
            new() { steck = Steck.Schutz, id = "handschutz", name = "Handschutz", text = "Äste schlagen auf den Schutz statt auf die Finger.", plus = "Äste werfen einen seltener ab", minus = "etwas schwerer", gewicht = 1.5f, schutz = 4, standfest = 1.04f },
            new() { steck = Steck.Schutz, id = "enduro", name = "Enduro-Schutz", text = "Handschutz, Motorschutz, Licht und Ständer. Steckt Steine, Stämme und Stürze weg.", plus = "steckt Steine und Stürze weg", minus = "spürbar schwerer", gewicht = 7, schutz = 6.5f, hart = .82f, standfest = 1.12f },
        };

        public static readonly Paket[] Pakete =
        {
            new() { id = "serie", name = "Serie", text = "Wie aus dem Laden. Kann alles ordentlich.", teile = P() },
            new() { id = "tempo", name = "Tempo", text = "Lange Geraden, viel Drehzahl. In engen Ecken zäh.", teile = P(motor: "drehzahl", auspuff: "titan", uebersetzung: "lang", reifen: "hart", bremsen: "gross") },
            new() { id = "wendig", name = "Wendig", text = "Springt aus engen Kurven und beißt in weicher Erde. Auf harten, schnellen Strecken fehlt Tempo.", teile = P(motor: "drehmoment", uebersetzung: "kurz", reifen: "sand", lenker: "flach") },
            new() { id = "enduro", name = "Enduro", text = "Für Wurzeln, Steine und Stämme. Auf der Rennstrecke schwer und langsam.", teile = P(motor: "drehmoment", auspuff: "leise", uebersetzung: "kurz", fahrwerk: "weich", reifen: "enduro", lenker: "hoch", schutz: "enduro") },
            new() { id = "strecke", name = "Rennstrecke", text = "Straff und stark. Schnell auf Motocross-Bahnen, verzeiht aber wenig.", teile = P(motor: "werks", auspuff: "titan", fahrwerk: "werks", bremsen: "gross") },
            new() { id = "freeride", name = "Freeride", text = "Trägt große Sprünge und dreht leicht in der Luft. Bockig auf Wurzeln.", teile = P(fahrwerk: "hart", reifen: "hart", lenker: "flach", auspuff: "titan") },
        };
        static string[] P(string motor = "serie", string auspuff = "serie", string uebersetzung = "serie", string fahrwerk = "serie", string reifen = "serie", string bremsen = "serie", string lenker = "serie", string schutz = "serie")
            => new[] { motor, auspuff, uebersetzung, fahrwerk, reifen, bremsen, lenker, schutz };

        public static Teil[] Fuer(Steck s, Bike b) => Alle.Where(t => t.steck == s && t.Passt(b)).ToArray();
        /// Unbekannte Kennung = Serie
        public static Teil Finde(Steck s, string id) => Array.Find(Alle, t => t.steck == s && t.id == id) ?? Array.Find(Alle, t => t.steck == s);
        public static Paket FindePaket(string id) => Array.Find(Pakete, p => p.id == id);
    }

    /// Was an einem Bike verbaut ist
    public class Aufbau
    {
        public string bike;
        /// Kennung je Steckplatz, in der Reihenfolge von Steck
        public string[] teile;
        public Aufbau() : this(Bikes.Standard.id) { }
        public Aufbau(string bike) { this.bike = bike; teile = Enumerable.Repeat("serie", Tuning.PLAETZE).ToArray(); }

        Bike Rad => Bikes.Finde(bike) ?? Bikes.Standard;
        public Teil Hol(Steck s) { var t = Tuning.Finde(s, teile[(int)s]); return t.Passt(Rad) ? t : Tuning.Finde(s, "serie"); }
        /// Teile, die nicht passen, bleiben weg
        public void Setze(Teil t) { if (t != null && t.Passt(Rad)) teile[(int)t.steck] = t.id; }
        public void Nimm(Paket p) { for (int i = 0; i < teile.Length; i++) teile[i] = "serie"; if (p != null) for (int i = 0; i < teile.Length && i < p.teile.Length; i++) Setze(Tuning.Finde((Steck)i, p.teile[i])); }
        /// Nichts umgebaut
        public bool Serie { get { for (int i = 0; i < teile.Length; i++) if (!Hol((Steck)i).Serie) return false; return true; } }
        /// Das Paket, das genau so verbaut ist, sonst null (eigener Aufbau)
        public Paket Paket() => Array.Find(Tuning.Pakete, p => { var a = new Aufbau(bike); a.Nimm(p); for (int i = 0; i < teile.Length; i++) if (a.Hol((Steck)i) != Hol((Steck)i)) return false; return true; });
        public Aufbau Kopie() => new(bike) { teile = (string[])teile.Clone() };

        /// von = was die Regler sagen, nach = Werte des Spielers. Mit Serienteilen genau wie Bike.Fuelle
        public void Fuelle(MotorradWerte von, MotorradWerte nach)
        {
            Rad.Fuelle(von, nach); if (Serie) return;
            nach.gaenge = (float[])nach.gaenge.Clone(); if (Rad.Standard) { nach.sprunghilfe = true; nach.sprungrand = .035f; } // der 450er springt von allein, die Hilfe fängt nur ab, was der Umbau verstellt
            for (int i = 0; i < teile.Length; i++)
            {
                var t = Hol((Steck)i);
                nach.leistung *= t.leistung / MathF.Pow(t.gang, 1.6f); nach.spitze *= t.gang; for (int g = 0; g < nach.gaenge.Length; g++) nach.gaenge[g] *= t.gang;
                nach.unten *= t.unten; nach.oben *= t.oben; nach.ansprechen *= t.ansprechen; nach.schwung *= t.schwung; nach.motorbremse *= t.motorbremse / t.gang; nach.wheelie *= t.wheelie; nach.heck *= t.heck;
                nach.gewicht += t.gewicht * von.gewicht / GEWICHT; nach.bremse *= t.bremse; nach.blockiert *= t.blockiert; nach.lenkung *= t.lenkung; nach.luftNicken *= t.nicken; nach.luftDrehen *= t.drehen;
                nach.federweg *= t.federweg; nach.landen *= t.federweg; nach.standfest *= t.standfest; nach.schlaege *= t.hart; nach.ruhe *= t.ruhe;
                nach.haltSand *= t.sand; nach.haltFest *= t.fest; nach.haltMatsch *= t.matsch; nach.haltFels *= t.fels; nach.walk += t.walk; nach.schutz = Math.Max(nach.schutz, t.schutz);
            }
        }
        const float GEWICHT = 175;

        /// Durchzug, Spitze, Wendigkeit, Beherrschbar, Gelände: 0…1, zum Zeigen im Menü
        public float[] Balken()
        {
            var w0 = new MotorradWerte(); var s = new MotorradWerte(); var n = new MotorradWerte(); Rad.Fuelle(w0, s); Fuelle(w0, n); var b = Rad.balken;
            static float K(float v) => Math.Clamp(v, .04f, 1); float schwer = n.gewicht / s.gewicht;
            return new[]
            {
                K(b[0] + ((n.leistung / s.leistung * (n.unten * .7f + n.oben * .3f) / schwer) - 1) * 1.6f),
                K(b[1] + ((n.spitze / s.spitze) - 1) * 1.6f + (n.oben * n.leistung * n.spitze / (s.leistung * s.spitze) - 1) * .8f),
                K(b[2] + ((n.lenkung / s.lenkung) - 1) * 2.4f - (schwer - 1) * 2 + ((n.luftDrehen / s.luftDrehen) - 1) * .6f),
                K(b[3] + ((n.standfest / s.standfest) - 1) * 1.1f - (n.heck / s.heck - 1) * .35f + (n.ruhe - 1) * .2f - (n.blockiert < 1 ? .05f : 0)),
                K(.30f + b[3] * .25f + (1 - n.schlaege) * .55f + (n.haltFels - 1) * .7f + (n.ruhe - 1) * .2f + (n.unten - 1) * .5f + n.schutz * .012f),
            };
        }

        /// Zum Speichern, z. B. „donner,drehzahl,titan,…“
        public string AlsText() => bike + "," + string.Join(",", teile);
        /// Fremder oder kaputter Text ergibt null, unbekannte Teile werden zu Serie
        public static Aufbau Lies(string text)
        {
            var f = (text ?? "").Split(','); if (f.Length < 2 || Bikes.Finde(f[0]) == null) return null; var a = new Aufbau(f[0]);
            for (int i = 0; i < a.teile.Length && i + 1 < f.Length; i++) a.Setze(Tuning.Finde((Steck)i, f[i + 1])); return a;
        }
    }
}
