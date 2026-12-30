// Die Bühne für die Ablauf-Prüfung: spielt Unitys Hauptschleife (Szenen, Awake, Start, Update, OnGUI, Coroutinen) mit dem echten Motocross.cs.
// Alles, was nur Bild oder Ton ist, sind hier leere Hüllen
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Mx;
using UnityEngine;
using UnityEngine.InputSystem;

public static class Buehne
{
    public static Motocross spiel;
    public static readonly HashSet<string> fehlt = new();
    public static readonly List<string> bilder = new();
    public static readonly List<string> schrift = new();
    public static bool beendet;
    public static int szenen;
    public static string szene;
    static string laden;
    static readonly List<(Stack<IEnumerator> stapel, float warten)> laeufe = new();
    const BindingFlags ALLES = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    /// Programmstart mit diesen Schaltern. Was beim Spieler gespeichert ist (PlayerPrefs), bleibt stehen
    public static void Starte(params string[] schalter)
    {
        if (spiel != null) Ruf("OnDestroy");
        Environment.schalter = schalter;
        foreach (string s in new[] { "nachSzene", "uebernommen" }) typeof(Motocross).GetField(s, ALLES).SetValue(null, s == "uebernommen" ? false : null);
        Strecken.Aktiv = "heide";
        Kampf.Bedienung.Leere();
        InputSystem.AddDevice<Keyboard>();
        Gamepad.current = null;
        AudioListener.volume = 1;
        beendet = false;
        szenen = 0;
        bilder.Clear();
        Szene(Strecken.Alle[0].szene);
    }
    public static void Lade(string pfad) => laden = pfad;
    static void Szene(string pfad)
    {
        if (spiel != null && szenen > 0) { Ruf("OnDisable"); Ruf("OnDestroy"); }
        laeufe.Clear();
        laden = null;
        szene = pfad;
        szenen++;
        // Awake kommt in Unity in keiner festen Reihenfolge: hier der ungünstige Fall, der Fahrer wacht erst nach dem Spiel auf
        spiel = new Motocross { rad = new Motorrad(), fahrer = new Fahrer(), kamera = new Camera(), klang = new Motorklang(), dreck = new Dreck(), natur = new Natur() };
        spiel.gameObject.scene = new() { path = pfad };
        spiel.strecke = Array.Find(Strecken.Alle, s => s.szene == pfad).id;
        Ruf("Awake");
        Ruf("Start");
    }
    /// Wie in Unity läuft eine Coroutine beim Start gleich bis zum ersten yield
    public static void Ablauf(IEnumerator a)
    {
        laeufe.Add((new Stack<IEnumerator>(new[] { a }), 0));
        Weiter(laeufe.Count - 1);
    }

    static readonly Dictionary<string, MethodInfo> rufe = new();
    public static void Ruf(string name, params object[] mit)
    {
        if (!rufe.TryGetValue(name, out var m)) rufe[name] = m = typeof(Motocross).GetMethod(name, ALLES);
        if (m == null) return;
        try { m.Invoke(spiel, mit); }
        catch (TargetInvocationException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); }
    }
    public static T Feld<T>(string name) => (T)typeof(Motocross).GetField(name, ALLES).GetValue(spiel);
    public static void Setze(string name, object wert) => typeof(Motocross).GetField(name, ALLES).SetValue(spiel, wert);

    public static Rennen R => Feld<Rennen>("rennen");
    public static Fahrwerk B => Feld<Fahrwerk>("b");
    public static Menue M => Feld<Menue>("menue");
    public static Spielstand Gespeichert => Spielstand.Lies(PlayerPrefs.GetString("mx2-karriere"));

    /// Ein Bild wie in Unity: Eingabe, Update, Coroutinen, OnGUI (Layout, Maus, Repaint), dann ein Szenenwechsel
    public static void Bild(Vector2? klick = null)
    {
        Time.time += Time.deltaTime;
        Keyboard.current?.Bild();
        Gamepad.current?.Bild();
        Ruf("Update");
        for (int i = 0; i < laeufe.Count; i++) if (laden == null) Weiter(i);
        laeufe.RemoveAll(l => l.stapel.Count == 0);
        // Beim Fahren reicht jede halbe Sekunde ein gezeichnetes Bild: Die Anzeige rechnet dort nichts, was den Ablauf ändert
        bool malen = klick != null || nr++ % 30 == 0 || M.seite != Menue.Seite.Keine || laden != null;
        if (malen) Male(klick);
        if (laden != null) Szene(laden);
    }
    static int nr;
    static void Male(Vector2? klick)
    {
        Gui(EventType.Layout);
        if (klick is { } k)
        {
            Event.current.mousePosition = k;
            Gui(EventType.MouseDown);
            Gui(EventType.MouseUp);
        }
        schrift.Clear();
        Gui(EventType.Repaint);
    }
    static void Gui(EventType art) { Event.current.type = art; Ruf("OnGUI"); }
    /// Schrift, die genau jetzt im Bild steht
    public static void Jetzt() => Male(null);
    static void Weiter(int nr)
    {
        var (stapel, warten) = laeufe[nr];
        if ((warten -= Time.deltaTime) > 0) { laeufe[nr] = (stapel, warten); return; }
        warten = 0;
        while (stapel.Count > 0)
        {
            if (!stapel.Peek().MoveNext()) { stapel.Pop(); continue; }
            if (stapel.Peek().Current is IEnumerator unter) { stapel.Push(unter); continue; }
            if (stapel.Peek().Current is WaitForSeconds w) warten = w.sek;
            break;
        }
        laeufe[nr] = (stapel, warten);
    }
    public static bool Laeuft => laeufe.Count > 0;

    public static void Bilder(int n) { for (int i = 0; i < n; i++) Bild(); }
    public static void Sekunden(float s) => Bilder(Mathf.CeilToInt(s * 60));
    public static void Halte(params Key[] k) => Keyboard.current.unten = new HashSet<Key>(k);
    /// Taste antippen: ein Bild unten, dann los
    public static void Tipp(params Key[] tasten)
    {
        foreach (var t in tasten) { Halte(t); Bilder(2); Halte(); Bilder(2); }
    }
    public static bool Steht(string text) { Jetzt(); return Da(text); }
    static bool Da(string text) => schrift.Exists(s => s.Contains(text));
    /// Mitte einer Schrift, die gerade zu sehen ist
    public static readonly Dictionary<string, Vector2> orte = new();
    public static void Klick(string text) { Bild(orte[text]); Bild(); }
}

/// Steht im globalen Namensraum und verdeckt dort System.Environment: So bekommt Motocross.cs die Schalter der Prüfung
public static class Environment
{
    public static string[] schalter = Array.Empty<string>();
    public static string[] GetCommandLineArgs() => schalter;
}

// ---------- Hüllen für Bild und Ton ----------
public class Motorrad : MonoBehaviour { public Transform koerper; public void Zeige(Lage l, float dt) { } }
public class Fahrer : MonoBehaviour
{
    public bool ego;
    public void Zeige(Lage l, float dt) { }
    public void Aufprall(float a) { }
}
public class Motorklang : MonoBehaviour
{
    public float regler, drehzahl, gas, tempo, schlupf, laut, pegel = 1, spitze, innen, whip;
    public bool boden, schaltet;
    public void Sturz() { }
    public void Aufprall(float a) { }
}
public class Dreck : MonoBehaviour
{
    public object staub;
    public bool ego;
    public float visier;
    public void Zeige(Fahrwerk b, float dt) { }
    public void Aufprall(float a) { }
    public void Sturz() { }
}
public class Natur : MonoBehaviour
{
    public void Pflanze(Strecke T, List<Vector4> hindernisse) { hindernisse.Clear(); hindernisse.AddRange(new Bewuchs(T).Hindernisse()); }
}
public static class Zuschauer { public static void Jubel(Vector3 ort, float staerke) { } }
public class Umgebungsklang
{
    public float laut, innen, regler;
    public static Umgebungsklang Baue(Strecke T, Transform ohr) => new();
    public void Jubel(float s) { }
}
public class RennKlang
{
    public float laut, sturm, regler;
    public int ampel, los, ziel, klicks;
    public void Klick(bool gedrueckt) => klicks++;
    public static RennKlang Baue(Transform t) => new();
    public void Ampel() => ampel++;
    public void Los() => los++;
    public void Ziel(bool gut) => ziel++;
}
/// Ort und Haltung, wie in Laufzeit/Motorrad.cs
public struct Lage
{
    public Vector3 ort;
    public bool sturz;
    public static Lage Von(Fahrwerk b) => new() { ort = new(b.x, b.y, b.z), sturz = b.sturz > 0 };
    public static Lage Zwischen(Lage a, Lage b, float t) => b;
}
namespace Mx { public partial class Feld { public void Zeige(float t, float dt) { } public void Weg() { } } }

namespace Mx
{
    public class Helmsicht { public void Stoss(float a) { } }
    public class Kameramann
    {
        public readonly Helmsicht helm = new();
        public bool ego;
        public float wackel;
        public Kameramann(Camera k, Motorrad r, Strecke T, MotorradWerte w, Transform t) { }
        public void Springe(Lage l, float yaw) { }
        public void Zeige(Lage l, float dt, bool sofort) { }
        public void BlickZurueck(Lage l, float t) { }
        public void Menue(Lage l, float dt) { }
        public void Beruhige(float dt) { }
        public void Fest(Lage l, Vector3 ab, float winkel) { } public void Boden(Lage l) { }
    }
    public class Startgatter
    {
        public bool offen;
        public Startgatter(Strecke T, Material m, Transform t) { }
        public void Zu() => offen = false;
        public void Auf() => offen = true;
        public void Zeige(float dt) { }
        public void Weg() { }
    }
    public class FrontBild
    {
        public FrontBild(Strecke T, object staub, Transform t) { }
        public void Neustart() { }
        public void Zeige(Front f, Fahrwerk b, bool laeuft, float dt) { }
        public void Weg() { }
    }
    public class GeistFahrer
    {
        public GeistFahrer(Motorrad r, Material m) { }
        public void Zeige(Geist g, float t, float dt, Vector3 auge) { if (g.Da && !g.Vorbei(t)) g.Bei(t); }
        public void Weg() { }
    }
    public class StreckenBild
    {
        public bool Da => true;
        public float Laenge => 2000;
        public int Spruenge => 12;
        public static StreckenBild Setze(Strecke T) => new();
        public static StreckenBild Hol(string id) => new();
        public void Zeichne(Rect r, Color c) { }
        public void Fahrer(Rect r, float x, float z, float g, Color c) { }
    }
    public static class Zeichen
    {
        public static readonly Color ERDE = default, PAPIER = default, GELB = default, ROT = default, TINTE = default;
        public static Color Matt => PAPIER;
        public static void Form(string n, Rect r, Color c) { }
        public static void Kreis(float x, float y, float r, Color c) { }
        public static void Tafel(Rect r, string zahl, Color a, Color b) { }
        public static void Stern(Rect r, Color c) { }
        public static void Flaeche(Rect r, Color c, bool rand = true) { }
        public static void Schild(Rect r, Color c) { }
        public static void Verlauf(string seite, Rect r, float a) { }
        public static bool Foto(string id, Rect r, float a = 1) => true;
        public static void Schrift(float x, float y, string s, float g, Color c, Kampf.Rand rand = Kampf.Rand.Links, bool schatten = false, float platz = 0) => Kampf.Zeichner.Text(x, y, s, g, c);
        public static void Sterne(float x, float y, float g, int n, float dunkel = .16f) { }
    }
}
namespace Kampf
{
    public enum Schnitt { Normal, Halbfett, Fett }
    public enum Rand { Links, Mitte, Rechts }
    /// Merkt sich, welche Schrift gerade im Bild steht
    public static class Zeichner
    {
        public static float S => 1;
        public static float B => 1920;
        public static float H => 1080;
        public static Color Mit(this Color c, float a) => c;
        public static void Beginne() { }
        public static void Flaeche(Rect r, Color c, bool rand = true) { }
        public static void Echt(Rect r, Color c) { }
        public static void Form(string n, Rect r, Color c, float grad = 0) { }
        public static float Breite(string s, float g, Schnitt w = Schnitt.Normal) => (s?.Length ?? 0) * g * .5f;
        public static void Text(float x, float y, string s, float g, Color c, Schnitt w = Schnitt.Normal, Rand rand = Rand.Links, bool schatten = false, float platz = 0)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s)) return;
            Buehne.schrift.Add(s);
            Buehne.orte[s] = new Vector2(x, y);
        }
        public static float Absatz(float x, float y, float b, string s, float g, Color c, Schnitt w = Schnitt.Normal) { Text(x, y, s, g, c); return g * 3; }
    }
}
/// Schalter zum Messen (echt in MotocrossAbschalten.cs): ohne Bild gibt es nichts wegzulassen
public partial class Motocross { System.Action Weglassen(string was) => () => { }; }
/// Bildgüte (echt in Guete.cs): hier wird nichts gezeichnet
public static class Guete
{
    public enum Wahl { Schoen, Ausgewogen, Schnell }
    public static readonly string[] NAMEN = { "Schön", "Ausgewogen", "Schnell" };
    public static Wahl Gewaehlt;
    public static void Waehle(Wahl w) => Gewaehlt = w;
    public static bool faehrt, Voll = true;
    public static void Schnitt() { }
}
namespace Mx { public partial class Feld { public void Verstecke(bool weg) { } } }
public partial class Motocross { Linie AnLinie() => null; System.Collections.IEnumerator MessenAmSchirm(string datei) { yield break; } System.Collections.IEnumerator Fotopunkte(RenderTexture rt, string ordner, bool hand) { yield break; } }
/// Die Stile (Basis/Stil) ändern nur das Bild
namespace Stil { public class Schalter { public struct Eintrag { public string id, name; } public Eintrag[] stile = { new() { id = "realistisch", name = "Realistisch" }, new() { id = "retro", name = "Retro" } };
    public static Schalter Da = new(); public static string Aktuell = "realistisch"; public static void Setze(string id) => Aktuell = id; public static Material Original(Material m) => m; public static Material Stoff(Material m) => m; public static void Melde(GameObject o) { } } }
public class Handbild : MonoBehaviour { }
