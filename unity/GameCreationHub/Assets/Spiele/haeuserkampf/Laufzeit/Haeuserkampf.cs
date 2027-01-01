using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basis.Hub;
using Kampf;
using Brett = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// Häuserkampf: Kampagne, Regler aus dem Hub, Bilder und Programm-Probe. Alles andere steckt in Basis/Kampf.
///   -probe <bild.png>             Testspieler spielt Mission 1 im Zeitraffer, Prüfzeilen „PROBE …“, Bilder daneben
///   -fotos <ordner> [-nur a,b]    Ego-Bilder (hüfte, visier, gegner, gefecht, ergebnis, menue, menschen) und danach die Straße
///   -messen / -vergleich <datei>  Bildzeiten (Fotograf)
///   -probe <bild.png> -mission 2  dasselbe mit einem anderen Einsatz: Ziele der Reihe nach, Zwischenstand, Tod
///   -mission <nr> [-stufe 0…2]    gleich in einen Einsatz springen
public class Haeuserkampf : Spielablauf
{
    static readonly string[] EGO = { "menue", "huefte", "visier", "gegner", "gefecht", "figuren", "ergebnis", "waffen", "fern", "nah", "menschen" };
    /// Zweiter Teil der Probe nach dem Neuladen der Szene
    static List<string> probeZeilen;
    /// Läuft die Probe nach dem Neuladen am Zwischenstand weiter? Sonst wurde nur die Szene der Mission geladen
    static bool probeWeiter;
    /// Einsatz der Probe, ab 0
    static int ProbeNr => Arg("-mission") is { Length: > 0 } m && int.TryParse(m, out int nr) ? Mathf.Max(0, nr - 1) : 0;

    static string Arg(string n)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, n);
        return i >= 0 ? i + 1 < a.Length ? a[i + 1] : "" : null;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Leeren() { probeZeilen = null; probeWeiter = false; }

    protected override bool Pruefung => HubPruefung.Aktiv || Arg("-probe") != null || Bilder;
    static bool Bilder => Arg("-fotos") != null || Arg("-messen") != null || Arg("-vergleich") != null;
    bool ohneAnzeige;
    protected override bool KartenrandNoetig => true;
    protected override bool OhneAnzeige => ohneAnzeige || HubPruefung.Aktiv && GameObject.Find("Hub Foto");

    protected override Kampagne Beschreibe() => new()
    {
        name = "haeuserkampf",
        titel = "Häuserkampf",
        startFrei = new[] { "waffe:gewehr", "waffe:pistole", "waffe:granate", "aufsatz:griff" },
        sterneFrei = new[] { (9, new[] { "aufsatz:schnellmagazin" }), (14, new[] { "aufsatz:panzermunition" }) },
        klassen = new()
        {
            ["m1"] = () => new Mission1(),
            ["m2"] = () => new Mission2(),
            ["m3"] = () => new Mission3(),
            ["m4"] = () => new Mission4(),
            ["m5"] = () => new Mission5(),
            ["m6"] = () => new Mission6(),
        },
    };

    // ---------- Regler (werte.json, in Anzeige-Einheiten) ----------
    protected override void Regler()
    {
        var s = KampfDaten.SpielerW;
        s.speed = HubWerte.Zahl("spieler.tempo", 15.84f) / 3.6f;
        s.sprint = HubWerte.Zahl("spieler.sprint", 160) / 100;
        s.stamina = HubWerte.Zahl("spieler.ausdauer", 6);
        s.jump = HubWerte.Zahl("spieler.sprung", 5.2f);
        s.hp = HubWerte.Zahl("spieler.leben", 100);
        s.regen = HubWerte.Zahl("spieler.erholung", 9);
        var g = KampfDaten.GegnerW.basis;
        g.accuracy = HubWerte.Zahl("gegner.treffsicherheit", 35) / 100;
        g.reaction = HubWerte.Zahl("gegner.reaktion", .6f);
        g.damage = HubWerte.Zahl("gegner.schaden", 8);
        g.hp = HubWerte.Zahl("gegner.leben", 100);
        einsatz.truppgroesse = HubWerte.Zahl("einsatz.truppgroesse", 5);
        float stoss = HubWerte.Zahl("waffe.rueckstoss", 100) / 100;
        foreach (var w in KampfDaten.Waffen.Values) w.recoil = stoss;
    }

    protected override void Start()
    {
        if (Arg("-stufe") is { Length: > 0 } st && int.TryParse(st, out int stufe)) Brett.stufe = stufe;
        WaffenwuchtSpiel.Baue(gameObject, kaempfer, kamera); // vor base.Start: Dort werden die Klänge der Waffen gerechnet
        base.Start();
        if (Application.isBatchMode && Pruefung)
        {   // Von Hand gerechnete Bilder kennen nur die Bewegung seit der letzten Aufnahme: ohne Unschärfe, sonst verwischt alles
            var v = new GameObject("Ohne Unschärfe").AddComponent<UnityEngine.Rendering.Volume>();
            (v.isGlobal, v.priority) = (true, 200);
            v.profile.Add<UnityEngine.Rendering.HighDefinition.MotionBlur>().intensity.Override(0);
        }
        if (Arg("-probe") is { Length: > 0 } bild) StartCoroutine(Probe(Path.GetFullPath(bild)));
        else if (Bilder) StartCoroutine(Fotos());
        else if (HubPruefung.Aktiv) HubLauf();
        else if (Arg("-mission") is { Length: > 0 } m && int.TryParse(m, out int nr) && !ImEinsatz && Stand.Spielbar(nr - 1)) Beginne(nr - 1, null);
    }

    /// Prüfung im Hub: Die Mission der gewünschten Szene (-hubSzene, sonst die erste) läuft sofort, nach dem ersten Bild übernimmt der Testspieler
    void HubLauf()
    {
        // Liegt der Einsatz auf einer anderen Straße, lädt Beginne sie, und Start läuft dort noch einmal: Dann ist er schon im Gang
        if (!ImEinsatz) Beginne(Mathf.Max(0, Array.FindIndex(Kampagne.missionen, m => m.id == HubPruefung.Szene)), null);
        if (!ImEinsatz) return;
        kaempfer.schadenFaktor = .2f; // er soll die Prüfzeit überleben
        kaempfer.ersatz = _ => default;
        var bot = new Testspieler(kaempfer, einsatz);
        void Los() => kaempfer.ersatz = bot.Denk;
        if (HubPruefung.Begonnen) Los();
        else HubPruefung.Beginn += Los;
    }

    // ---------- Bilder ----------
    IEnumerator Fotos()
    {
        string ordner = Arg("-fotos");
        var nur = Arg("-nur")?.Split(',');
        if (ordner != null) yield return Ego(ordner, EGO.Where(n => nur == null || nur.Contains(n)).ToList());
        if (ordner == null || nur == null || nur.Any(n => Fotograf.BLICKE.Any(b => b.name == n)))
        {   // Straße ohne Menschen: Der Fotograf übernimmt die Kamera und beendet am Schluss
            foreach (var g in Brett.gegner.ToArray()) if (g) Destroy(g.gameObject);
            ohneAnzeige = true;
            kaempfer.aktiv = false;
            kaempfer.Bildkamera = true;
            menueblicke = Array.Empty<Transform>();
            kamera.cullingMask &= ~(1 << Ebene.WAFFE);
            Time.captureDeltaTime = 0;
            new GameObject("Fotograf").AddComponent<Fotograf>();
            yield break;
        }
        Ende();
    }

    /// Ohne Fenster (-batchmode) zeichnet Unity nicht von selbst: Dann wird von Hand in ein Bild gerechnet, ohne Anzeige
    IEnumerator Ego(string ordner, List<string> namen)
    {
        if (namen.Count == 0) yield break;
        Directory.CreateDirectory(ordner);
        bool hand = Application.isBatchMode;
        RenderTexture rt = null;
        if (hand)
        {
            rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            kamera.targetTexture = rt;
            kamera.enabled = false;
        }
        AudioListener.volume = 0;
        Time.captureDeltaTime = Kaempfer.DT;
        IEnumerator Warte(int bilder) { for (int i = 0; i < bilder; i++) { yield return null; if (hand) kamera.Render(); } }
        IEnumerator Knips(string name)
        {
            if (!hand) yield return new WaitForEndOfFrame();
            Speichere(rt, Path.Combine(ordner, name + ".png"));
            Debug.Log("BILD " + name);
        }
        yield return Warte(90);
        if (namen.Contains("menue")) yield return Knips("menue");
        Beginne(0, null);
        kaempfer.schadenFaktor = 0;
        var ein = new SpielerEingabe();
        kaempfer.ersatz = _ => ein;
        foreach (var g in Brett.gegner.ToArray()) if (g) Destroy(g.gameObject);
        kaempfer.Stelle(Einsatz.Boden(new Vector3(24.2f, 0, -72)), 4);
        yield return Warte(80);
        if (namen.Contains("huefte")) yield return Knips("huefte");
        ein.waffe.zielen = true;
        yield return Warte(50);
        if (namen.Contains("visier")) yield return Knips("visier");
        ein.waffe.zielen = false;
        // Ein Gegner 8 m voraus, frei auf der Straße
        var wo = kaempfer.transform.position + Quaternion.Euler(0, 4, 0) * new Vector3(-1.2f, 0, 8);
        Gegner einer = Gegner.Stelle?.Invoke(new Aufstellung { typ = "soldat", ort = Einsatz.Boden(wo), yaw = 184, halten = true, trupp = "bild" });
        yield return Warte(45);
        if (namen.Contains("gegner")) yield return Knips("gegner");
        if (namen.Contains("gefecht"))
        {
            for (int i = 0; i < 3; i++)
                Gegner.Stelle?.Invoke(new Aufstellung { typ = new[] { "sturm", "schwer", "schild" }[i], ort = Einsatz.Boden(wo + new Vector3(i * 2.4f - 3.2f, 0, 5 + i * 3)), yaw = 184, alarm = true, trupp = "bild" });
            var bot = new Testspieler(kaempfer, einsatz);
            kaempfer.ersatz = bot.Denk;
            yield return Warte(100);
            // auf den nächsten Schuss warten, damit Mündungsfeuer im Bild ist
            int m = waffen.Magazin;
            for (int i = 0; i < 90 && waffen.Magazin >= m; i++) { m = waffen.Magazin; yield return Warte(1); }
            yield return Knips("gefecht");
        }
        if (namen.Contains("fern"))
        {   // Heben sich Uniformen auf 30 m ab? Der Schütze steht im Schatten der Häuser
            kaempfer.ersatz = _ => ein;
            foreach (var g in Brett.gegner.ToArray()) if (g) Destroy(g.gameObject);
            kaempfer.Stelle(Einsatz.Boden(new Vector3(24.2f, 0, -72)), 4);
            int nr = 0;
            foreach (string typ in new[] { "soldat", "sturm", "schwer" })
                Gegner.Stelle?.Invoke(new Aufstellung { typ = typ, ort = Einsatz.Boden(kaempfer.transform.position + Quaternion.Euler(0, 4, 0) * new Vector3(nr++ * 1.3f - 2.4f, 0, 30)), yaw = 184, halten = true, trupp = "bild" });
            yield return Warte(60);
            yield return Knips("fern");
        }
        if (namen.Contains("nah"))
        {   // Autos und Schutt aus drei Metern: Lack, Räder, Scheinwerfer, Brocken
            kaempfer.ersatz = _ => ein;
            foreach (var g in Brett.gegner.ToArray()) if (g) Destroy(g.gameObject);
            var ziele = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("Auto ") || t.name == "Schutt" || t.name == "Streifenwagen").OrderBy(t => (t.position - new Vector3(24, 0, -60)).sqrMagnitude).ToArray();
            int nr = 0;
            foreach (var t in ziele.Where(t => t.name != "Schutt").Take(5).Concat(ziele.Where(t => t.name == "Schutt").Take(3)))
            {
                var seite = t.position.x > 24 ? -1 : 1;
                var steh = Einsatz.Boden(t.position + new Vector3(seite * 3.1f, 0, -2.6f));
                var hin = t.position - steh;
                kaempfer.Stelle(steh, Mathf.Atan2(hin.x, hin.z) * Mathf.Rad2Deg);
                yield return Warte(50);
                yield return Knips("nah" + ++nr);
            }
        }
        if (namen.Contains("waffen"))
        {   // jede Waffe in der Hüfte und im Visier
            kaempfer.ersatz = _ => ein;
            foreach (var g in Brett.gegner.ToArray()) if (g) Destroy(g.gameObject);
            kaempfer.Stelle(Einsatz.Boden(new Vector3(24.2f, 0, -72)), 4);
            foreach (string id in KampfDaten.Waffen.Keys.ToArray())
            {
                waffen.Tausche(new[] { id });
                if (id == "scharfschuetze") waffen.Aufsatz(id, "zielfernrohr", true);
                ein.waffe.zielen = false;
                yield return Warte(90);
                yield return Knips("waffe-" + id);
                ein.waffe.zielen = true;
                yield return Warte(60);
                yield return Knips("waffe-" + id + "-visier");
            }
            ein.waffe.zielen = false;
        }
        if (namen.Contains("figuren")) yield return FigurenBilder(Warte, Knips);
        if (namen.Contains("menschen"))
        {
            kaempfer.ersatz = _ => ein;
            ein.waffe.zielen = false;
            yield return MenschenBilder(Warte, Knips, () => { ein.waffe.feuer = true; }, () => { ein.waffe.feuer = false; });
        }
        if (namen.Contains("ergebnis"))
        {
            einsatz.Zaehler.schuesse = 140;
            einsatz.Zaehler.treffer = 61;
            einsatz.Zaehler.kopf = 7;
            einsatz.Zaehler.erlitten = 90;
            foreach (var z in Kampagne.missionen[0].ziele) einsatz.Erfuelle(z.id);
            yield return Warte(260);
            yield return Knips("ergebnis");
        }
        if (einer) Destroy(einer.gameObject);
        if (hand) { kamera.targetTexture = null; kamera.enabled = true; } // der Fotograf sucht die eingeschaltete Hauptkamera
    }
    /// Aufgeben, Kopfschuss aus der Nähe, Blutlache, Verwundeter mit „Verbinden“, Name am Toten
    IEnumerator MenschenBilder(Func<int, IEnumerator> warte, Func<string, IEnumerator> knips, Action feuer, Action halt)
    {
        void Raeume() { foreach (var g in Brett.gegner.ToArray()) if (g) Destroy(g.gameObject); }
        var steh = Einsatz.Boden(new Vector3(24.2f, 0, -72));
        Polizist Vor(float weit, float seite = 0) =>
            Gegner.Stelle?.Invoke(new Aufstellung { typ = "soldat", ort = Einsatz.Boden(steh + Quaternion.Euler(0, 4, 0) * new Vector3(seite, 0, weit)), yaw = 184, halten = true, trupp = "bild" }) as Polizist;
        void Blick(Vector3 ziel)
        {
            var d = ziel - kaempfer.Auge;
            kaempfer.Schaue(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg);
        }
        Treffer Schuss(Polizist p, Zone zone) => new() { schaden = 400, ort = p.koerper.Kopf.position, richtung = (p.koerper.Kopf.position - kaempfer.Auge).normalized, zone = zone, von = Seite.Spieler, waffe = "gewehr", wucht = 20 };
        Raeume();
        kaempfer.Stelle(steh, 4);
        var p = Vor(3);
        yield return warte(30);
        p.hirn.GibSofortAuf();
        yield return warte(150);
        Blick(p.koerper.Kopf.position);
        yield return warte(20);
        Pruef("Aufgeben: kniet, kämpft nicht mehr, hat einen Namen", p.Ergeben && !p.Kaempft && p.person != null, p.person?.Name ?? "niemand");
        yield return knips("menschen-ergeben");
        feuer();
        yield return warte(3);
        halt();
        if (p.Lebt) p.Treffe(Schuss(p, Zone.Kopf));
        yield return warte(5);
        yield return knips("menschen-kopfschuss");
        yield return warte(100);
        yield return knips("menschen-danach");
        yield return warte(400);
        if (p) Blick(p.koerper.Brust.position);
        yield return warte(60);
        yield return knips("menschen-lache");
        Raeume();
        kaempfer.Stelle(steh, 4);
        p = Vor(2.2f, .3f);
        yield return warte(30);
        p.Treffe(Schuss(p, Zone.Rumpf));
        p.RingtBis = Time.time + 30;
        p.koerper.Ringe(30);
        yield return warte(200);
        var b = p.koerper.Brust.position;
        kaempfer.Stelle(Einsatz.Boden(b + new Vector3(.3f, 0, -1.2f)), 0);
        Blick(b);
        yield return warte(60);
        yield return knips("menschen-verwundet");
        p.RingtBis = 0;
        p.koerper.Still();
        yield return warte(130);
        yield return knips("menschen-nachruf");
        Pruef("Tote stehen mit Namen in der Liste", einsatz.Zaehler.tote.Count >= 2 && einsatz.Zaehler.tote.All(t => t.name.Trim() != "" && t.satz != ""), string.Join(", ", einsatz.Zaehler.tote.Select(t => t.name)));
    }
    /// Alle Gegnertypen nebeneinander (zielen, laufen, hocken), danach fallen sie als Ragdoll. Ins Protokoll kommt, ob sie zur Ruhe kommen
    IEnumerator FigurenBilder(Func<int, IEnumerator> warte, Func<string, IEnumerator> knips)
    {
        foreach (var g in Brett.gegner.ToArray()) if (g) Destroy(g.gameObject);
        ohneAnzeige = true;
        kaempfer.aktiv = false;
        kaempfer.Bildkamera = true;
        int maske = kamera.cullingMask;
        kamera.cullingMask &= ~(1 << Ebene.WAFFE);
        var mitte = Einsatz.Boden(new Vector3(25.8f, 0, -70f));
        var typen = new[] { "soldat", "sturm", "schwer", "schild", "schuetze" };
        var figuren = typen.Select((t, i) => Kampf.Figuren.Stelle(t, Einsatz.Boden(mitte + new Vector3(i * 1.25f - 2.5f, 0, 0)), 205)).ToArray();
        kamera.transform.SetPositionAndRotation(mitte + new Vector3(0, 1.45f, -4.6f), Quaternion.Euler(4, 0, 0));
        kamera.fieldOfView = 50;
        IEnumerator Spiele(int bilder, Vector3 tempo, float hocke, bool zielt)
        {
            for (int b = 0; b < bilder; b++)
            {
                foreach (var f in figuren) f.transform.position = Einsatz.Boden(f.transform.position + f.transform.rotation * tempo * Kaempfer.DT); // Schritte passen nur zu echtem Weg
                foreach (var f in figuren) f.Bewege(f.transform.rotation * tempo, zielt ? f.transform.position + f.transform.forward * 12 + Vector3.up * 1.4f : null, hocke, 0);
                yield return warte(1);
            }
        }
        yield return Spiele(70, default, 0, true);
        yield return knips("figuren-zielen");
        foreach (var f in figuren) f.transform.position -= f.transform.forward * 3;
        yield return Spiele(47, new Vector3(0, 0, 3.7f), 0, false);
        yield return knips("figuren-laufen");
        yield return Spiele(60, default, 1, true);
        yield return knips("figuren-hocken");
        yield return Spiele(40, default, 0, true);
        for (int i = 0; i < figuren.Length; i++)
            figuren[i].Stirb(new Treffer { schaden = 100, ort = figuren[i].transform.position + Vector3.up * 1.25f, richtung = new Vector3(i % 2 * .4f - .2f, 0, 1).normalized, zone = i == 1 ? Zone.Kopf : Zone.Rumpf, wucht = 60, explosion = i == 2 });
        kamera.transform.SetPositionAndRotation(mitte + new Vector3(0, 2.3f, -4.4f), Quaternion.Euler(22, 0, 0));
        foreach (int bild in new[] { 20, 100, 180 })
        {
            yield return warte(bild == 20 ? 20 : 80);
            foreach (var f in figuren)
            {
                var r = f.GetComponentsInChildren<Rigidbody>().Where(x => !x.isKinematic).ToArray();
                string z = r.Length == 0 ? "liegt fest" : FormattableString.Invariant($"schnellstes Teil {r.Max(x => x.linearVelocity.magnitude):0.00} m/s, tiefstes {r.Min(x => x.position.y):0.00} m, weitestes {r.Max(x => (x.position - f.transform.position).magnitude):0.0} m");
                Debug.Log($"BILD Ragdoll {f.typ} nach {bild / 60f:0.0} s: {z}");
            }
            yield return knips("figuren-fallen" + bild);
        }
        foreach (var f in figuren) Destroy(f.gameObject);
        ohneAnzeige = false;
        kaempfer.aktiv = true;
        kaempfer.Bildkamera = false;
        kamera.cullingMask = maske;
    }
    [DefaultExecutionOrder(30000)]
    class Ausloeser : MonoBehaviour
    {
        public Action tu;
        public int bilder;
        void LateUpdate() { if (bilder++ < 2) tu(); }
    }
    /// Ein Bild der Probe. Ohne Fenster (-batchmode) rechnet die Kamera es von Hand, dann fehlt die Anzeige darin
    IEnumerator Aufnahme(Action<Texture2D> fertig)
    {
        if (!Application.isBatchMode)
        {
            yield return new WaitForEndOfFrame();
            fertig(ScreenCapture.CaptureScreenshotAsTexture());
            yield break;
        }
        var rt = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        // Erst nach allen LateUpdate: Vorher stehen Arme und Waffe noch in verschiedenen Haltungen
        var ausloeser = new GameObject("Auslöser").AddComponent<Ausloeser>();
        ausloeser.tu = () => { kamera.targetTexture = rt; kamera.Render(); kamera.targetTexture = null; };
        while (ausloeser.bilder < 2) yield return null;
        Destroy(ausloeser.gameObject);
        fertig(Lies(rt));
        RenderTexture.ReleaseTemporary(rt);
    }
    static void Speichere(RenderTexture rt, string datei) => Sichere(rt ? Lies(rt) : ScreenCapture.CaptureScreenshotAsTexture(), datei);
    static Texture2D Lies(RenderTexture rt)
    {
        var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        var alt = RenderTexture.active;
        RenderTexture.active = rt;
        t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        t.Apply();
        RenderTexture.active = alt;
        return t;
    }
    static void Sichere(Texture2D t, string datei)
    {
        File.WriteAllBytes(datei, t.EncodeToPNG());
        Destroy(t);
    }

    // ---------- Programm-Probe ----------
    void Pruef(string name, bool ok, object wert)
    {
        string z = FormattableString.Invariant($"PROBE {(ok ? "ok" : "FEHLER")} {name}: {wert}");
        probeZeilen?.Add(z); // Bilder prüfen ohne Datei, nur im Protokoll
        Debug.Log(z);
    }
    IEnumerator Probe(string bild)
    {
        Application.runInBackground = true;
        AudioListener.volume = 0;
        // Höchstens 5 Minuten echte Zeit, dann bricht die Probe mit einer Meldung ab
        StartCoroutine(Wachhund(bild));
        if (probeWeiter) { yield return ProbeNr == 0 ? ProbeFortsetzen(bild) : ProbeAb(bild); yield break; }
        if (ProbeNr > 0 || Arg("-tempo") != null) { yield return ProbeEinsatz(bild, ProbeNr); yield break; }
        probeZeilen = new List<string>();
        IEnumerator Foto(string name)
        {
            yield return Aufnahme(t => Sichere(t, bild.Replace(".png", "-" + name + ".png")));
        }

        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        var k = InputSystem.AddDevice<Keyboard>();
        var maus = InputSystem.AddDevice<Mouse>();
        k.MakeCurrent();
        maus.MakeCurrent();
        void Druck(params Key[] t) => InputSystem.QueueStateEvent(k, new KeyboardState(t));
        void Knopf(MouseButton? b)
        {
            var s = new MouseState();
            InputSystem.QueueStateEvent(maus, b is { } x ? s.WithButton(x) : s);
        }

        yield return new WaitForSeconds(2.5f);
        Pruef("Daten geladen (Waffen)", KampfDaten.Waffen.Count >= 9, KampfDaten.Waffen.Count);
        Pruef("Kampagne (Missionen)", Kampagne.missionen.Length == 6, Kampagne.missionen.Length);
        Pruef("Gegner-KI angemeldet", Gegner.Stelle != null, Gegner.Stelle != null);
        Pruef("Schüsse angemeldet", Schuss.Feuere != null && Schuss.Explodiere != null, Schuss.Feuere != null);
        yield return Foto("menue");
        Menue.Oeffne(Menue.Seite.Schrank);
        yield return null;
        yield return Foto("schrank");
        Menue.Oeffne(Menue.Seite.Einstellungen);
        yield return null;
        yield return Foto("einstellungen");

        // Hand an der Tastatur: erst die Steuerung, ohne Gegnerfeuer
        Beginne(0, null);
        kaempfer.schadenFaktor = 0;
        yield return new WaitForSeconds(1.2f);
        Pruef("Gegner stehen (a1 + a2)", einsatz.Lebend("a1") + einsatz.Lebend("a2") >= 8, einsatz.Lebend("a1") + einsatz.Lebend("a2"));
        Pruef("Spieler steht am Boden", kaempfer.AmBoden, kaempfer.transform.position.y.ToString("0.00"));
        kaempfer.Stelle(Einsatz.Boden(new Vector3(24.2f, 0, -73.5f)), 0);
        yield return new WaitForSeconds(.2f);
        var o = kaempfer.transform.position;
        Druck(Key.W);
        yield return new WaitForSeconds(.8f);
        float gegangen = kaempfer.transform.position.z - o.z;
        Pruef("Taste W läuft (m)", gegangen > 2, gegangen.ToString("0.0"));
        Druck(Key.S, Key.A);
        yield return new WaitForSeconds(.8f);
        Pruef("Tasten S und A laufen zurück und nach links", kaempfer.transform.position.x < o.x - .8f, (kaempfer.transform.position - o).ToString("0.0"));
        kaempfer.Stelle(o, 0);
        Druck(Key.W, Key.LeftShift);
        yield return new WaitForSeconds(.7f);
        float v = new Vector2(kaempfer.Tempo.x, kaempfer.Tempo.z).magnitude;
        Pruef("Umschalt sprintet (m/s)", kaempfer.Rennt && v > KampfDaten.SpielerW.speed * 1.15f, v.ToString("0.0"));
        Druck(Key.W, Key.LeftShift, Key.C);
        yield return new WaitForSeconds(.12f);
        Pruef("C im Sprint rutscht", kaempfer.Rutscht, kaempfer.Rutscht);
        Druck();
        yield return new WaitForSeconds(1);
        Druck(Key.Space);
        yield return new WaitForSeconds(.2f);
        Pruef("Leertaste springt", !kaempfer.AmBoden, kaempfer.Tempo.y.ToString("0.0"));
        Druck();
        yield return new WaitForSeconds(1);
        yield return Uebersteigen(Druck);
        Knopf(MouseButton.Right);
        yield return new WaitForSeconds(.6f);
        Pruef("Rechte Maus zielt", waffen.Zielen01 > .8f, waffen.Zielen01.ToString("0.00"));
        int mag = waffen.Magazin;
        Knopf(MouseButton.Left);
        yield return new WaitForSeconds(.5f);
        Knopf(null);
        yield return null;
        Pruef("Linke Maus schießt (Patronen)", waffen.Magazin < mag, mag - waffen.Magazin);
        yield return new WaitForSeconds(.4f);
        Druck(Key.R);
        yield return new WaitForSeconds(3.2f);
        Druck();
        Pruef("R lädt nach", waffen.Magazin == mag || waffen.Magazin > mag, waffen.Magazin);
        Druck(Key.Escape);
        yield return null;
        yield return null;
        Druck();
        yield return new WaitForSecondsRealtime(.3f);
        Pruef("Esc hält an", InPause && Time.timeScale == 0, InPause);
        yield return Foto("pause");
        Druck(Key.Escape);
        yield return null;
        yield return null;
        Druck();
        yield return new WaitForSecondsRealtime(.2f);
        Pruef("Esc geht weiter", ImEinsatz, ImEinsatz);
        Nachpruefung.Ton((n, gut, wert) => Pruef(n, gut, wert));
        yield return Nachpruefung.Rand(kaempfer, new Karte(KampfDaten.eins.strasse.text).grenze, 3.6f, (n, gut, wert) => Pruef(n, gut, wert));
        yield return Nachpruefung.Waffen(kaempfer, waffen, (n, gut, wert) => Pruef(n, gut, wert));

        yield return Durchspielen(Foto);
        yield return new WaitForSecondsRealtime(4);
        yield return Foto("ergebnis");
        if (Ergebnis is { } e)
        {
            Pruef("Einsatz geschafft", e.geschafft, e.geschafft ? e.punkte + " Punkte, " + e.sterne + " Sterne" : e.text);
            Pruef("Freischaltung (mp, rotpunkt)", Stand.Frei("waffe:mp") && Stand.Frei("aufsatz:rotpunkt"), string.Join(" ", e.neu));
        }
        else Pruef("Einsatz geschafft", false, "kein Ergebnis");
        // Zwischenstand: Szene neu laden und dort weitermachen
        if (einsatz.Merkpunkt == null) { Pruef("Zwischenstand gemerkt", false, 0); Schreibe(bild); Ende(); yield break; }
        probeWeiter = true;
        Menue.Starten(0, true);
    }

    // ---------- Probe eines anderen Einsatzes (-probe … -mission n) ----------
    /// Steuerung und Menü prüft die Probe von Mission 1. Hier: richtige Straße, Orte am Boden, alle Ziele, Bilder, Zwischenstand
    IEnumerator ProbeEinsatz(string bild, int nr)
    {
        IEnumerator Foto(string name)
        {
            yield return Aufnahme(t => Sichere(t, bild.Replace(".png", "-" + name + ".png")));
        }
        if (nr >= Kampagne.missionen.Length || !Kampagne.klassen.ContainsKey(Kampagne.missionen[nr].id))
        {
            probeZeilen = new List<string>();
            Pruef($"Einsatz {nr + 1} vorhanden", false, "nicht in der Kampagne");
            Schreibe(bild);
            Ende();
            yield break;
        }
        bool erster = probeZeilen == null;
        probeZeilen ??= new List<string>();
        yield return new WaitForSeconds(1);
        if (!ImEinsatz)
        {
            if (!erster) { Pruef("Einsatz startet nach dem Laden der Szene", false, "steht im Menü"); Schreibe(bild); Ende(); yield break; }
            Beginne(nr, null); // lädt die eigene Straße, wenn sie im Programm steckt; danach geht es oben weiter
        }
        yield return new WaitForSeconds(1.5f);
        var w = Kampagne.missionen[nr];
        kaempfer.schadenFaktor = 0;
        Pruef($"Einsatz {w.id} läuft", ImEinsatz && einsatz.Werte.id == w.id, einsatz.Werte?.id ?? "nichts");
        Pruef("Szene", true, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        Pruef("Spieler steht am Boden", kaempfer.AmBoden, kaempfer.transform.position.ToString("0.0"));
        foreach (string ort in w.ziele.Select(z => z.ort).Where(o => !string.IsNullOrEmpty(o)).Distinct())
        {
            var p = einsatz.OrtVon(ort);
            // Ein großer Ring darf um eine Barrikade liegen (Mission 4): Dann reicht ein Platz im Ring
            float ring = Mathf.Max(2.5f, w.ziele.Where(z => z.ort == ort).Max(z => z.r) * .5f);
            var weg = new UnityEngine.AI.NavMeshPath();
            bool da = p != null && UnityEngine.AI.NavMesh.SamplePosition(kaempfer.transform.position, out var a, 3, -1) && UnityEngine.AI.NavMesh.SamplePosition(p.Value, out var b, ring, -1)
                && UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, -1, weg) && weg.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
            Pruef($"Weg zum Ort {ort}", da, p?.ToString("0.0") ?? "fehlt");
        }
        yield return Foto("start");
        if (Arg("-tempo") is { Length: > 0 } wohin) { yield return Tempo(wohin, w.id); Ende(); yield break; }
        yield return Orte(Foto);
        yield return Wandfeuer(Foto);
        yield return Durchspielen(Foto, nr);
        yield return new WaitForSecondsRealtime(4);
        yield return Foto("ergebnis");
        Pruef("Einsatz geschafft", Ergebnis is { geschafft: true }, Ergebnis is { } e ? e.geschafft ? e.punkte + " Punkte, " + e.sterne + " Sterne" : e.text : "kein Ergebnis");
        if (w.ziele.Any(z => z.checkpoint)) Pruef("Zwischenstand gemerkt", einsatz.Merkpunkt != null, einsatz.Merkpunkt != null);
        if (einsatz.Merkpunkt == null) { Schreibe(bild); Ende(); yield break; }
        probeWeiter = true;
        Menue.Starten(nr, true);
    }
    /// Nach dem Zwischenstand: Einsatz läuft weiter, der Spieler steht am Boden, der Tod beendet ihn
    IEnumerator ProbeAb(string bild)
    {
        yield return new WaitForSeconds(1.5f);
        Pruef("Ab Zwischenstand: Einsatz läuft weiter", ImEinsatz && einsatz.Fortgesetzt, einsatz.Kette?.Aktuell?.werte.id ?? "nichts");
        Pruef("Ab Zwischenstand: Spieler steht am Boden", kaempfer.AmBoden, kaempfer.transform.position.ToString("0.0"));
        var beg = FindFirstObjectByType<Begleiter>();
        if (beg) Pruef("Ab Zwischenstand: Begleiter ist da", beg.Lebt, beg.transform.position.ToString("0.0"));
        kaempfer.schadenFaktor = 1;
        kaempfer.Treffe(new Treffer { schaden = 999, richtung = Vector3.back, von = Seite.Gegner });
        yield return new WaitForSecondsRealtime(4);
        Pruef("Tod beendet den Einsatz", Ergebnis is { geschafft: false, grund: "tod" }, Ergebnis?.text ?? "nichts");
        Schreibe(bild);
        Ende();
    }

    /// Dicht an einer Hauswand schießen, einmal daran entlang, einmal mit dem Lauf fast in der Wand: Das Bild darf nicht weiß werden
    IEnumerator Wandfeuer(Func<string, IEnumerator> foto)
    {
        var zurueck = kaempfer.transform.position;
        float yaw = kaempfer.Yaw;
        var ein = new SpielerEingabe();
        kaempfer.ersatz = _ => ein;
        RaycastHit wand = default;
        bool da = false;
        for (int i = 0; i < 12 && !da; i++) da = Physics.Raycast(zurueck + Vector3.up * 1.5f + Vector3.forward * i, Vector3.left, out wand, 14, Ebene.WELT, QueryTriggerInteraction.Ignore) && wand.normal.x > .9f && wand.distance > 1.5f;
        if (!da) { Pruef("Mündungsfeuer an der Wand: Wand gefunden", false, zurueck.ToString("0.0")); yield break; }
        foreach (float dreh in new[] { -20f, -55f })
        {
            kaempfer.Stelle(Einsatz.Boden(wand.point + new Vector3(.75f, -1.5f, 0)), dreh);
            ein.waffe.zielen = true;
            yield return new WaitForSeconds(1.2f);
            int m = waffen.Magazin;
            ein.waffe.feuer = ein.waffe.feuerNeu = true;
            for (int i = 0; i < 30 && waffen.Magazin >= m; i++) yield return null;
            Texture2D t = null;
            yield return Aufnahme(x => t = x);
            var pixel = t.GetPixels32();
            Destroy(t);
            int weiss = 0;
            for (int i = 0; i < pixel.Length; i += 7) if (pixel[i].r > 245 && pixel[i].g > 235 && pixel[i].b > 200) weiss++;
            float anteil = weiss * 700f / pixel.Length;
            Pruef($"Mündungsfeuer an der Wand, {-dreh:0} Grad (weiße Fläche in %)", anteil < 12, anteil.ToString("0.0"));
            yield return foto($"wand{-dreh:0}");
            ein.waffe = default;
            yield return new WaitForSeconds(.4f);
        }
        kaempfer.Stelle(zurueck, yaw);
        kaempfer.Munition(1);
    }

    /// Die Ansichten der Bild-Prüfung (Räume, Schauplätze), ohne Waffe und Anzeige
    IEnumerator Orte(Func<string, IEnumerator> foto)
    {
        var punkte = FindObjectsByType<FotoPunkt>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int maske = kamera.cullingMask;
        ohneAnzeige = true;
        kaempfer.aktiv = false;
        kaempfer.Bildkamera = true;
        kamera.cullingMask &= ~(1 << Ebene.WAFFE);
        foreach (var p in punkte.OrderBy(p => p.titel))
        {
            kamera.transform.SetPositionAndRotation(p.transform.position, p.transform.rotation);
            kamera.fieldOfView = p.blickwinkel;
            yield return new WaitForSeconds(1.2f); // Belichtung und TAA beruhigen sich
            yield return foto("ort-" + p.titel.ToLowerInvariant().Replace(' ', '-'));
        }
        kamera.cullingMask = maske;
        kaempfer.Bildkamera = false;
        kaempfer.aktiv = true;
        ohneAnzeige = false;
    }
    /// -probe x.png -mission N -tempo <datei>: Der Testspieler spielt 45 s in echter Zeit, gemessen wird jedes Bild
    IEnumerator Tempo(string datei, string id)
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        kaempfer.schadenFaktor = .05f;
        var bot = new Testspieler(kaempfer, einsatz);
        kaempfer.ersatz = bot.Denk;
        yield return new WaitForSeconds(3);
        var zeiten = new List<float>();
        int meist = 0;
        // Was lief in den längsten Bildern? Ohne das rät man nur
        var haenger = new List<(float ms, string was)>();
        int gc = GC.CollectionCount(0), tote = einsatz.Zaehler.tote.Count;
        float tod = -1;
        void Merke(float t)
        {
            float ms = Time.unscaledDeltaTime * 1000;
            int g = GC.CollectionCount(0), n = einsatz.Zaehler.tote.Count;
            if (n != tote) { tote = n; tod = t; }
            string seit = tod < 0 ? "noch kein Toter" : FormattableString.Invariant($"{t - tod:0.00} s nach Tod {tote}");
            if (ms > 35) haenger.Add((ms, FormattableString.Invariant($"{ms:0} ms bei {t:0.0} s, {seit}{(g != gc ? ", Speicher aufgeräumt" : "")}, {Brett.gegner.Count} Gegner, KI {Regie.Hol().Millisekunden:0.0} ms")));
            gc = g;
        }
        for (float t = 0; t < 45 && ImEinsatz; t += Time.unscaledDeltaTime) { yield return null; zeiten.Add(Time.unscaledDeltaTime * 1000); meist = Mathf.Max(meist, Brett.gegner.Count); Merke(t); }
        zeiten.Sort();
        string z = FormattableString.Invariant($"TEMPO {id}: {1000 / zeiten.Average():0.0} Bilder/s, langsamstes 1 % {1000 / zeiten[(int)(zeiten.Count * .99f)]:0.0}, längstes Bild {zeiten[^1]:0} ms, bis {meist} Gegner, {Screen.width}×{Screen.height}");
        Debug.Log(z);
        File.WriteAllText(datei, z + "\n" + string.Join("\n", haenger.OrderByDescending(h => h.ms).Take(15).Select(h => h.was)) + "\n");
    }

    IEnumerator Uebersteigen(Action<Key[]> druck)
    {
        // Sandsäcke bei (27,3 | −50,3): von Süden anlaufen und drüber
        kaempfer.Stelle(Einsatz.Boden(new Vector3(27.1f, 0, -52.6f)), 0);
        yield return new WaitForSeconds(.2f);
        druck(new[] { Key.W });
        yield return new WaitForSeconds(.35f);
        druck(new[] { Key.W, Key.Space });
        bool stieg = false;
        for (float t = 0; t < 1.2f; t += Time.deltaTime) { stieg |= kaempfer.Steigt; yield return null; }
        druck(Array.Empty<Key>());
        Pruef("Über Deckung steigen (z)", stieg && kaempfer.transform.position.z > -49.9f, kaempfer.transform.position.z.ToString("0.0"));
        yield return new WaitForSeconds(.4f);
    }

    IEnumerator Durchspielen(Func<string, IEnumerator> foto, int nr = 0)
    {
        kaempfer.schadenFaktor = .12f; // Der Bot weicht nicht aus: Er soll den Ablauf prüfen, nicht die Schwierigkeit
        float erlitten = einsatz.Zaehler.erlitten;
        var bot = new Testspieler(kaempfer, einsatz);
        kaempfer.ersatz = bot.Denk;
        string altes = null;
        int bilder = 0;
        float anfang = einsatz.Kette.Zeit, weit = 0;
        Begleiter beg = null;
        Time.timeScale = 2.5f;
        while (ImEinsatz && einsatz.Kette.Zeit - anfang < 420)
        {
            if (beg == null) beg = FindFirstObjectByType<Begleiter>();
            else if (beg.folgt) weit = Mathf.Max(weit, Vector3.Distance(beg.transform.position, kaempfer.transform.position));
            string ziel = einsatz.Kette.Aktuell?.werte.id;
            if (ziel != altes)
            {
                if (altes != null) Pruef($"Ziel {altes} geschafft (Sekunde)", true, einsatz.Kette.Zeit.ToString("0"));
                altes = ziel;
            }
            if (waffen.Reserve < 30) kaempfer.Munition(1);
            // Bilder vom Gefecht: sobald ein Gegner nah und im Bild ist
            if (bilder < 4 && bot.Ziel && Vector3.Distance(bot.Ziel.transform.position, kaempfer.transform.position) < 22 && einsatz.Kette.Zeit - anfang > bilder * 18)
                yield return foto("gefecht" + ++bilder);
            yield return null;
        }
        if (ImEinsatz) Pruef($"Ziel {altes} geschafft", false, $"nach 420 s noch offen, Spieler bei {kaempfer.transform.position}, lebend {string.Join("/", Kampagne.missionen[nr].ziele.Where(z => z.tag != null).Select(z => einsatz.Lebend(z.tag)))}");
        Time.timeScale = 1;
        if (weit > 0) Pruef("Begleiter hält mit (größter Abstand, m)", weit < 25, weit.ToString("0.0"));
        Pruef("Schüsse, Treffer, Abschüsse", einsatz.Zaehler.abschuesse >= (nr == 0 ? 10 : 5), $"{einsatz.Zaehler.schuesse}, {einsatz.Zaehler.treffer}, {einsatz.Zaehler.abschuesse}");
        var tote = einsatz.Zaehler.tote;
        Pruef("Jeder Tote hat einen eigenen Namen", tote.Count == einsatz.Zaehler.abschuesse - einsatz.Zaehler.gerettet && tote.All(t => t.name.Trim() != "") && tote.Select(t => t.name).Distinct().Count() == tote.Count,
            $"{tote.Count} Namen, {tote.Count(t => t.ergeben || t.wehrlos)} wehrlos, {einsatz.Zaehler.verschont} verschont");
        Pruef("Gegner treffen den Spieler (Schaden)", einsatz.Zaehler.erlitten > erlitten, einsatz.Zaehler.erlitten.ToString("0"));
    }

    IEnumerator ProbeFortsetzen(string bild)
    {
        yield return new WaitForSeconds(1.5f);
        Pruef("Ab Zwischenstand: Einsatz läuft weiter", ImEinsatz && einsatz.Fortgesetzt, einsatz.Kette?.Aktuell?.werte.id ?? "nichts");
        Pruef("Ab Zwischenstand: Gegenangriff steht", einsatz.Lebend("konter") >= 4, einsatz.Lebend("konter"));
        // Genau dort, wo der Zwischenstand liegt. Wo der Testspieler ihn auslöst, ist jedes Mal anders
        var merk = new Vector2(einsatz.Merkpunkt?.x ?? 999, einsatz.Merkpunkt?.z ?? 999);
        float versatz = Vector2.Distance(merk, new Vector2(kaempfer.transform.position.x, kaempfer.transform.position.z));
        Pruef("Ab Zwischenstand: Spieler am alten Ort", versatz < 1, FormattableString.Invariant($"{versatz:0.0} m daneben, {kaempfer.transform.position:0}"));
        // Tod: Ergebnis mit „Ab Zwischenstand weiter“
        kaempfer.schadenFaktor = 1;
        kaempfer.Treffe(new Treffer { schaden = 999, richtung = Vector3.back, von = Seite.Gegner });
        yield return new WaitForSecondsRealtime(4);
        Pruef("Tod beendet den Einsatz", Ergebnis is { geschafft: false, grund: "tod" }, Ergebnis?.text ?? "nichts");
        yield return Aufnahme(t => Sichere(t, bild.Replace(".png", "-tod.png")));
        Schreibe(bild);
        Ende();
    }
    IEnumerator Wachhund(string bild)
    {
        yield return new WaitForSecondsRealtime(300);
        Pruef("Probe in der Zeit fertig", false, "nach 300 s abgebrochen");
        Schreibe(bild);
        Ende();
    }
    static void Schreibe(string bild) => File.WriteAllLines(Path.ChangeExtension(bild, ".txt"), probeZeilen);
    static void Ende()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }
}
