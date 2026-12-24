using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

// Gemeinsame Sprache aller Ego-Shooter (Häuserkampf, Straßenrausch, Nachtflut).
// Hier steht nur, was Waffen, Figuren, Gegner, Spieler und Einsätze voneinander wissen. Wer es ausfüllt, steht jeweils dabei.
// Jede Komponente steht in einer Datei mit ihrem Namen, sonst verliert Unity sie beim Speichern der Szene.
// Achsen wie überall: Meter, X = Ost, Y = oben, Z = Nord.
namespace Kampf
{
    public enum Seite { Spieler, Gegner, Neutral }
    public enum Zone { Rumpf, Kopf, Arm, Bein, Schild }

    /// Feste Ebenen (ProjectSettings/TagManager.asset). Die Welt liegt auf Default
    public static class Ebene
    {
        public const int KOERPER = 8, TREFFER = 9, LOSE = 10, WAFFE = 11; // Laufkapsel · Trefferzonen · Hülsen, Ragdolls, Magazine · Ego-Waffe
        public const int WELT = 1 << 0, SCHUSS = 1 << 0 | 1 << TREFFER, SICHT = 1 << 0;
    }

    public struct Treffer
    {
        public float schaden; public Vector3 ort, richtung, normale; public Zone zone; public Seite von; public string waffe; public bool explosion;
        /// Wucht in N·s für Ragdoll und lose Teile
        public float wucht;
    }

    /// Alles, was Schaden nimmt: Spieler, Gegner, Autos, Fässer, Scheiben
    public interface ITreffbar { Seite Seite { get; } bool Lebt { get; } /** gibt den wirklich angerichteten Schaden zurück */ float Treffe(in Treffer t); }

    /// Spieler, wie ihn Gegner und Einsätze sehen. Füllt aus: Basis/Kampf/Spieler
    public interface ISpieler : ITreffbar
    {
        Transform Koerper { get; } Vector3 Auge { get; } Vector3 Tempo { get; } bool Geduckt { get; } float Leben { get; } float MaxLeben { get; }
        void Heile(float menge); void Munition(float anteil); void Wackle(float staerke);
    }

    /// Schwarzes Brett: Wer lebt, wer macht Lärm. Kein Verweis zwischen den Bausteinen nötig
    public static class Lage
    {
        public static ISpieler spieler; public static readonly List<Gegner> gegner = new();
        /// Lärm: Ort, Reichweite in Metern, wer. Schüsse 60 (Schalldämpfer 14), Explosion 90, Sprint 9
        public static event Action<Vector3, float, Seite> Laerm; public static void Laut(Vector3 ort, float weite, Seite von) => Laerm?.Invoke(ort, weite, von);
        /// Kugel fliegt vorbei (Anfang, Ende, von wem): für Pfeifen am Ohr und In-Deckung-Gehen
        public static event Action<Vector3, Vector3, Seite> Kugel; public static void Flug(Vector3 a, Vector3 b, Seite von) => Kugel?.Invoke(a, b, von);
        public static event Action<Gegner, Treffer> Getroffen, Getoetet; public static void Trifft(Gegner g, in Treffer t) => Getroffen?.Invoke(g, t); public static void Toetet(Gegner g, in Treffer t) => Getoetet?.Invoke(g, t);
        /// 0 leicht · 1 normal · 2 schwer (gegner.json „schwierigkeit“)
        public static int stufe = 1;
        /// Beim Laden jeder Szene aufrufen (statische Felder überleben sonst den Neustart)
        public static void Leeren() { spieler = null; gegner.Clear(); Laerm = null; Kugel = null; Getroffen = Getoetet = null; }
    }

    // ---------- Figuren (füllt aus: Basis/Figuren) ----------
    /// Baut einen Körper zur Laufzeit aus der Vorlage, die der Szenenbau angelegt hat (Resources „Figuren/<typ>“)
    public static class Figuren
    {
        public static Koerper Stelle(string typ, Vector3 ort, float yaw, Transform eltern = null)
        {
            var vorlage = Resources.Load<GameObject>("Figuren/" + typ) ?? Resources.Load<GameObject>("Figuren/soldat"); if (!vorlage) { Debug.LogError("FIGUR fehlt: " + typ); return null; }
            var k = UnityEngine.Object.Instantiate(vorlage, ort, Quaternion.Euler(0, yaw, 0), eltern).GetComponent<Koerper>(); k.typ = typ; return k;
        }
    }

    // ---------- Gegner (füllt aus: Basis/Kampf/KI) ----------
    public struct Aufstellung
    {
        public string typ; public Vector3 ort; public float yaw;
        /// halten = bleibt in seinem Abschnitt · alarm = weiß sofort, wo der Spieler ist · jagt = verliert die Spur nie
        public bool halten, alarm, jagt; /** gleicher Name = teilt sich die Rollen */ public string trupp; /** Marke für Missionsziele, z. B. „a1“ */ public string tag; public Vector3[] streife;
    }
    // ---------- Schüsse und Wirkung (füllt aus: Basis/Kampf/Waffen) ----------
    /// Von Spieler UND Gegnern benutzt
    public static class Schuss
    {
        /// Hitscan mit Streuung (rad), Leuchtspur, Einschlag nach Untergrund, Schaden über Trefferzone/ITreffbar, Lage.Flug. Gibt zurück, was getroffen wurde
        public delegate RaycastHit? Kugel(Vector3 von, Vector3 richtung, WaffenWerte w, float schadenFaktor, Seite seite, Vector3 muendung);
        public delegate void Knall(Vector3 ort, float radius, float schaden, Seite seite, string waffe);
        public delegate void Wurf(Vector3 von, Vector3 tempo, float zuender, Seite seite);
        /// Klang und Mündungsfeuer an einer Gegnerwaffe
        public delegate void Muendung(Transform muendung, string waffe, bool leise);
        public static Kugel Feuere; public static Knall Explodiere; public static Wurf Granate; public static Muendung Blitz;
    }

    // ---------- Werte aus Assets/Daten/haeuserkampf/*.json ----------
    public class WaffenWerte
    {
        [JsonProperty("Name")] public string id; [JsonProperty("short")] public string kurz; [JsonProperty("name")] public string name; public string type, sound; public float dmg, rpm, reload, spread, ads, recoil = 1, range, fov, adsTime, mobility = 1, splash, fuse; [JsonProperty("throw")] public float wurf;
        public string[] modes; public int mag, reserve, pellets = 1, pierce; public bool perShell; public float[] kick, falloff;
    }
    public class AufsatzWerte { [JsonProperty("Name")] public string id; [JsonProperty("name")] public string name; [JsonExtensionData] public IDictionary<string, Newtonsoft.Json.Linq.JToken> rest; }
    public class GegnerTyp { [JsonProperty("Name")] public string id; public string name, squad; public float hp = 1, tempo = 1, ziel = 1, salve = 1, schaden = 1, schild, dreh = 1, gross = 1, vorlauf; public bool zaeh, nah, fern; public int punkte = 1; }
    public class Stufe { [JsonProperty("Name")] public string id; public string name; public float schaden = 1, genau = 1, reaktion = 1, hp = 1, anzahl = 1, regen = 1, punkte = 1; }
    public class GegnerBasis { public float hp = 100, damage = 8, accuracy = .35f, reaction = .6f, sight = 55, speed = 3.7f, burst = 4, drop = .5f; public bool cover = true; }
    public class GegnerWerte { public GegnerBasis basis; public GegnerTyp[] typen; [JsonProperty("schwierigkeit")] public Stufe[] stufen; }
    public class SpielerWerte { public float hp = 100, speed = 4.4f, sprint = 1.6f, crouch = .5f, jump = 5.2f, gravity = 15, fov = 75, regen = 9, regenDelay = 4, stamina = 6, height = 1.8f, sens = 1; public Newtonsoft.Json.Linq.JObject loadout; }
}
