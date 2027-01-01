using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basis.Hub;
using Kampf;
using UnityEditor;
using UnityEngine;

/// Macht aus der gebauten Straße das Spiel: Spieler, Ablauf mit Anzeige und Ton, Daten, Autos, die explodieren, Bildpunkte.
/// Aufgerufen von Strasse.Bauen; Waffen, Figuren und Wegenetz liefern die Bauer in Basis.
public static class SpielBau
{
    const string DATEN = "Assets/Daten/haeuserkampf/";

    /// Spielfigur: Laufkapsel, Waffen, Schritte und die Kamera als Kopf
    public static Kaempfer Spieler(Transform welt, Vector3 ort, float yaw)
    {
        var s = new GameObject("Spieler") { layer = Ebene.KOERPER };
        s.transform.SetParent(welt);
        s.transform.SetPositionAndRotation(ort + Vector3.up * .1f, Quaternion.Euler(0, yaw, 0));
        s.AddComponent<CharacterController>(); // Maße setzt Kaempfer
        var o = new GameObject("Kamera") { tag = "MainCamera" };
        o.transform.SetParent(s.transform, false);
        o.transform.localPosition = new Vector3(0, 1.68f, 0);
        var c = o.AddComponent<Camera>();
        c.fieldOfView = 60;
        c.nearClipPlane = .03f; // Hände und Schaft sind nah am Auge
        c.farClipPlane = 1200;
        o.AddComponent<AudioListener>();
        Stimmung.Kamera(o);
        var k = s.AddComponent<Kaempfer>();
        k.kamera = c;
        k.waffen = s.AddComponent<Bewaffnung>();
        k.schritte = s.AddComponent<Schrittklang>();
        return k;
    }

    /// Einsatz, Menü, Anzeige, Weltklang und die JSON-Werte. Alle Verweise stehen danach fest in der Szene
    /// id = Einsatz (strasse-<id>.json); Fahrten und Bildpunkte der anderen Schauplätze rechnet Schauplatz.cs aus
    public static void Ablauf(Transform welt, Kaempfer spieler, string id = "m1", List<Ansicht> fahrten = null, List<Ansicht> bilder = null)
    {
        var o = new GameObject("Ablauf");
        o.transform.SetParent(welt);
        var d = o.AddComponent<KampfDaten>();
        d.waffen = Text("waffen");
        d.aufsaetze = Text("aufsaetze");
        d.gegner = Text("gegner");
        d.spieler = Text("spieler");
        d.missionen = Text("missionen");
        d.strasse = Text("strasse-" + id);
        d.menschen = Text("menschen");
        var a = o.AddComponent<Haeuserkampf>();
        a.kamera = spieler.kamera;
        a.kaempfer = spieler;
        a.waffen = spieler.waffen;
        a.einsatz = o.AddComponent<Einsatz>();
        a.einsatz.ringStoff = Stoffe.Glatt("ring", "#20220a", .2f, 0, x => Stoffe.Leuchtet(x, new Color(.87f, .89f, .29f), 2600));
        StilBau.Baue(welt, spieler.kamera, "haeuserkampf", "realistisch", "retro", "neon", "comic");
        a.welt = o.AddComponent<Weltklang>();
        a.welt.feuer = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.name == "Feuerschein").Select(l => l.transform.position).ToArray();
        // Langsame Fahrten hinter der Missionswahl, je Anfang und Ende
        Transform Blick(string n, Vector3 p, float nick, float yaw)
        {
            var b = new GameObject(n).transform;
            b.SetParent(o.transform);
            b.SetPositionAndRotation(p, Quaternion.Euler(nick, yaw, 0));
            return b;
        }
        // Ansichten für die Bild-Prüfung im Hub (höchstens sechs)
        void Foto(string titel, Vector3 p, float nick, float yaw)
        {
            var f = Blick("Foto " + titel, p, nick, yaw).gameObject.AddComponent<FotoPunkt>();
            f.titel = titel;
            f.blickwinkel = 60;
        }
        if (fahrten != null)
        {
            a.menueblicke = fahrten.Select(f => Blick(f.name, f.ort, f.nick, f.yaw)).ToArray();
            foreach (var f in (bilder ?? new()).Take(6)) Foto(f.name, f.ort, f.nick, f.yaw);
            return;
        }
        a.menueblicke = new[]
        {
            Blick("Fahrt 1 von", new Vector3(26.4f, 1.35f, -80.5f), -2, -3), Blick("Fahrt 1 bis", new Vector3(25.4f, 1.6f, -77), -1, 3),
            Blick("Fahrt 2 von", new Vector3(24.9f, 2.6f, -9.5f), 2, 0), Blick("Fahrt 2 bis", new Vector3(25.8f, 2.1f, -6.5f), 0, 6),
            Blick("Fahrt 3 von", new Vector3(29.8f, 1.4f, 26.4f), 1, 22), Blick("Fahrt 3 bis", new Vector3(28.6f, 1.9f, 28.2f), 1, 34),
        };
        Foto("Start", new Vector3(25.8f, 1.7f, -81), 0, 0);
        Foto("Erster Abschnitt", new Vector3(25.8f, 1.7f, -68), 1, 2);
        Foto("Zweiter Abschnitt", new Vector3(25.2f, 1.7f, -14), 0, 3);
        Foto("Kreuzung", new Vector3(23.6f, 1.7f, 20.5f), 0, 20);
        Foto("Sammelpunkt", new Vector3(26.5f, 1.7f, 70), 2, 0);
    }
    public struct Ansicht { public string name; public Vector3 ort; public float nick, yaw; }
    static TextAsset Text(string n)
    {
        var t = AssetDatabase.LoadAssetAtPath<TextAsset>(DATEN + n + ".json");
        if (!t) Debug.LogError("STRASSE Daten fehlen: " + DATEN + n + ".json");
        return t;
    }

    /// Macht ein heiles Auto scharf. Wrack und Feuer kommen in Feuervorlagen dazu
    public static Fahrzeug Scharf(GameObject auto, float leben, Mesh wrack, Material[] stoffe)
    {
        var f = auto.AddComponent<Fahrzeug>();
        f.leben = leben;
        f.wrackNetz = wrack;
        f.wrackStoffe = stoffe;
        f.motor = new Vector3(0, .75f, 1.25f);
        return f;
    }
    public static void Feuervorlagen(IEnumerable<Fahrzeug> autos, GameObject qualm, GameObject feuer)
    {
        qualm.SetActive(false);
        feuer.SetActive(false);
        foreach (var a in autos) { a.qualmVorlage = qualm; a.feuerVorlage = feuer; }
    }

    /// Waffen- und Figuren-Vorlagen (eigene Bauer in Basis). Vor den Materialien der Straße: Beide benutzen dieselbe Stoff-Liste
    public static void Vorlagen()
    {
        WaffenBau.Baue();
        FigurenBau.Baue();
    }
    /// Wegenetz und Deckungspunkte, wenn alle Kollider stehen
    /// hoch = Oberkante (Häuser mit Obergeschoss brauchen mehr), aus = Ordner der Szene
    public static void Wege(Vector3 min, Vector3 max, float hoch = 5, string aus = Materialien.Aus)
    {
        var b = new Bounds();
        b.SetMinMax(new Vector3(min.x, -1, min.z), new Vector3(max.x, hoch, max.z));
        if (!NavBau.Baue(b, aus)) Debug.LogError("STRASSE ohne Wegenetz: Gegner laufen nur geradeaus");
    }
}
