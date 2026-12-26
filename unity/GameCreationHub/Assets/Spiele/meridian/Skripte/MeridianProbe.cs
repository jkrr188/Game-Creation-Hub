using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basis.Hub;
using Spiele.Meridian.Regeln;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>
    /// Bilderprobe des fertigen Programms: "-meridianProbe &lt;Ordner&gt;" spielt feste Szenen ab, macht Bilder, misst die Bildrate, spielt ganze Partien durch und beendet sich.
    /// Mit "-meridianNur kampf,titel" nur diese Teile. Ergebnis: bericht.txt, Zeilen mit FEHLER sind zu beheben.
    /// </summary>
    public sealed class MeridianProbe : MonoBehaviour
    {
        static string ordner;
        static bool gelesen;
        /// <summary>Anhang an die Speicherdatei, damit zwei Proben zugleich laufen können.</summary>
        public static string Anhang => "-probe-" + (HubDatei.Argument("-meridianNur") ?? "alles").Split(',')[0];
        public static string Ordner { get { if (!gelesen) { gelesen = true; ordner = HubDatei.Argument("-meridianProbe"); if (string.IsNullOrEmpty(ordner)) ordner = null; } return ordner; } }

        readonly List<string> bericht = new List<string>();
        string[] nur;
        Oberflaeche ui;
        Spiel spiel;

        IEnumerator Start()
        {
            Directory.CreateDirectory(Ordner);
            string n = HubDatei.Argument("-meridianNur");
            nur = string.IsNullOrEmpty(n) ? null : n.Split(',');
            AudioListener.volume = 0f;
            QualitySettings.vSyncCount = 0;
            Application.logMessageReceived += (text, spur, art) => { if (art != LogType.Log && art != LogType.Warning) bericht.Add("FEHLER " + text + " | " + (spur ?? "").Split('\n').FirstOrDefault()); };
            yield return Warte(4f);
            ui = Oberflaeche.Da; spiel = Spiel.Da;
            Spielstand s = Spiel.Schauwelt(2, 16);
            // Die Anzeigen sollen einen Menschen am Zug zeigen
            foreach (Regeln.Spieler p in s.spieler) p.wer = 0;
            s.sterneZumSieg = 3;

            if (Will("titel")) { yield return Bild("01-titel"); yield return Miss("Titel"); }
            if (Will("auftritt"))
            {
                spiel.Beginne(new Partie(), 11);
                for (int i = 0; i < 6; i++) { yield return Warte(0.55f); yield return Bild("02-auftritt-" + i); }
                yield return Warte(2.5f); yield return Bild("03-geheim-a"); ui.ProbeKlick();
                yield return Warte(1.2f); yield return Bild("03-geheim-b");
                spiel.ProbeStand(s);
            }
            if (Will("spiel"))
            {
                spiel.ProbeStand(s);
                yield return Warte(2.5f); yield return Bild("04-spiel"); yield return Miss("Spielansicht");
                spiel.ProbeAnsicht(false);
                foreach (var (l, b, name) in new[] { (15f, 25f, "afrika-europa"), (-95f, 25f, "amerika"), (105f, 25f, "asien"), (150f, -25f, "ozeanien"), (0f, 75f, "nordpol"), (0f, -72f, "suedpol") })
                {
                    spiel.Blick.Setze(new Vector2(l, b), false); yield return Warte(1.2f); yield return Bild("05-globus-" + name);
                }
            }
            if (Will("nah"))
            {
                spiel.ProbeStand(s);
                spiel.ProbeAnsicht(false);
                foreach (int g in new[] { s.spieler[0].hauptstadt, s.spieler[1].hauptstadt, Welt.Finde("japan"), Welt.Finde("mittelmeer") })
                {
                    if (g < 0) continue;
                    spiel.Blick.Blick(Erde.Da.Platz(g, 0), 1f); yield return Warte(2.6f); yield return Bild("06-nah-" + WeltDaten.Kuerzel[g]);
                }
                yield return Miss("Nah");
                spiel.Blick.Loese();
            }
            if (Will("karte"))
            {
                spiel.ProbeStand(s);
                yield return Warte(0.5f);
                spiel.Blick.Rolle(true); ui.Flach(true);
                for (int i = 0; i < 6; i++) { yield return Warte(0.28f); yield return Bild("07-rollt-" + i); }
                yield return Warte(1.5f); yield return Bild("08-karte"); yield return Miss("Karte");
                spiel.ProbeAnsicht(false); yield return Warte(0.4f); yield return Bild("08-karte-frei");
                spiel.Blick.Blick(Erde.Da.Platz(s.spieler[0].hauptstadt, 0), 0.9f); yield return Warte(2.4f); yield return Bild("08-karte-nah");
                float t = Time.realtimeSinceStartup; int b = 0; float max = 0f;
                yield return Warte(0.6f); // das Bild davor zählt nicht mit
                t = Time.realtimeSinceStartup;
                spiel.Blick.Rolle(false);
                yield return null;
                while (spiel.Blick.Rollt) { b++; max = Mathf.Max(max, Time.unscaledDeltaTime); yield return null; }
                bericht.Add("Einrollen: " + (b / Mathf.Max(0.01f, Time.realtimeSinceStartup - t)).ToString("0") + " Bilder/s, längstes Bild " + (max * 1000f).ToString("0") + " ms");
            }
            if (Will("angriff"))
            {
                Spielstand a = Angriffslage(s, out int von, out int nach);
                spiel.ProbeStand(a);
                yield return Warte(1f);
                spiel.Blick.Zeige(Erde.Da.Platz(von, 0)); yield return Warte(1.5f);
                spiel.ProbeKlick(von); yield return Warte(0.6f); yield return Bild("09-auswahl");
                spiel.ProbeKlick(nach); yield return Warte(0.8f); yield return Bild("10-angriffskarte");
                ui.Gebietskarte(a, nach, new Vector2(Screen.width * 0.45f, Screen.height * 0.6f)); yield return Warte(0.4f); yield return Bild("10-gebietskarte");
            }
            if (Will("kampf"))
            {
                Spielstand a = Angriffslage(s, out int von, out int nach);
                spiel.ProbeStand(a);
                yield return Warte(1f);
                spiel.ProbeTat(Aktion.Stuerme(von, nach));
                for (int i = 0; i < 14; i++) { yield return Warte(0.5f); yield return Bild("11-kampf-" + i.ToString("00")); }
                yield return Warte(2f); yield return Bild("11-kampf-danach");
                // Luftlandung quer über die Erde
                a = Angriffslage(s, out von, out nach);
                a.luft = 1;
                int v = von, fern = Enumerable.Range(0, Welt.Zahl).Where(g => !a.Unser(a.amZug, g)).OrderBy(g => Mathf.Abs(Welt.Winkel(v, g) - 60f)).First();
                spiel.ProbeStand(a);
                yield return Warte(0.8f);
                spiel.ProbeTat(Aktion.Stuerme(von, fern));
                for (int i = 0; i < 9; i++) { yield return Warte(0.45f); yield return Bild("12-luft-" + i); }
                yield return Miss("Kampf");
            }
            if (Will("welt"))
            {
                Spielstand w = Kopie(s);
                foreach (Weltlage l in new[] { Weltlage.Sturm, Weltlage.Vulkan, Weltlage.Aufschwung, Weltlage.Finsternis })
                {
                    w.lage = l;
                    w.lageOrt = l == Weltlage.Sturm ? new[] { 7, 8 } : l == Weltlage.Vulkan ? new[] { Welt.Finde("mittelmeer") } : l == Weltlage.Aufschwung ? new[] { 4 } : new int[0];
                    spiel.ProbeStand(w);
                    spiel.ProbeAnsicht(false);
                    StartCoroutine(spiel.ProbeZeige(l == Weltlage.Vulkan ? new Ereignis { was = Was.Vulkanausbruch, gebiet = w.lageOrt[0], anzahl = 1, text = "Vulkanausbruch: Mittelmeer verliert 1 Truppe" } : new Ereignis { was = Was.LageWechsel, lage = l }));
                    yield return Warte(1.3f); yield return Bild("13-welt-" + l + "-a");
                    yield return Warte(1.4f); yield return Bild("13-welt-" + l + "-b");
                    if (l == Weltlage.Sturm) spiel.Blick.Setze(new Vector2(-38f, 38f), false);
                    yield return Warte(2.5f); yield return Bild("13-welt-" + l + "-c");
                }
                // Die Nacht wandert einmal um die Erde
                w = Kopie(s); w.lage = Weltlage.Ruhig; w.lageOrt = new int[0];
                for (int i = 0; i < 4; i++) { w.sonne = 100f - i * 60f; spiel.ProbeStand(w); spiel.ProbeAnsicht(false); spiel.Blick.Setze(new Vector2(15f, 22f), false); yield return Warte(1f); yield return Bild("14-nacht-" + i); }
            }
            if (Will("ende"))
            {
                Spielstand z = Spiel.Schauwelt(11, 40);
                z.sieger = 0; z.phase = Phase.Vorbei;
                spiel.ProbeStand(z);
                StartCoroutine(spiel.ProbeZeitraffer());
                yield return Warte(5f); yield return Bild("15-zeitraffer");
                spiel.ProbeStand(z);
                spiel.ProbeAnsicht(false);
                ui.Ende(z);
                yield return Warte(1.5f); yield return Bild("16-ende");
            }
            if (Will("partie1")) yield return Partie("vier Menschen", new Partie(), 21, true);
            if (Will("partie2")) yield return Partie("zwei gegen zwei mit Computern", new Partie { teams = true, wer = new[] { 0, 2, 0, 3 } }, 22, false);
            if (Will("partie3")) yield return Partie("sechs Spieler", new Partie { name = new string[6], wer = new[] { 0, 1, 2, 3, 0, 2 } }, 23, false);
            Time.timeScale = 1f;
            File.WriteAllLines(Path.Combine(Ordner, "bericht.txt"), bericht.Distinct());
            Application.Quit();
        }

        static Spielstand Kopie(Spielstand s) => JsonUtility.FromJson<Spielstand>(JsonUtility.ToJson(s));

        /// <summary>Derselbe Stand, aber mitten im Angreifen mit einem schönen Kampf vor der Tür.</summary>
        static Spielstand Angriffslage(Spielstand s, out int von, out int nach)
        {
            Spielstand a = Kopie(s);
            a.phase = Phase.Angreifen; a.vorrat = 0; a.lage = Weltlage.Ruhig; a.lageOrt = new int[0];
            von = nach = -1;
            float best = -1f;
            foreach (int g in a.Eigene(a.amZug).ToList())
                foreach (int x in Welt.Nachbarn[g])
                {
                    if (a.Unser(a.amZug, x)) continue;
                    float w = (a.gebiete[x].besitzer >= 0 ? 10f : 0f) + (Welt.Weg(g, x) == -1 ? 3f : 0f) - Welt.Winkel(g, x) * 0.1f;
                    if (w > best) { best = w; von = g; nach = x; }
                }
            a.gebiete[von].truppen = 14; a.gebiete[nach].truppen = 8;
            return a;
        }

        /// <summary>
        /// Spielt eine ganze Partie durch den echten Ablauf: Übergabe, Kampf, Nachrücken, Zurücknehmen, Speichern und Laden, Ende. Achtfaches Tempo.
        /// Bleibt der Ablauf 40 s stehen, steht das als Fehler im Bericht.
        /// </summary>
        IEnumerator Partie(string name, Partie p, uint keim, bool bilder)
        {
            Oberflaeche.Selbst = true;
            spiel.Beginne(p, keim);
            Time.timeScale = 8f;
            var z = new Zufall(keim);
            int taten = 0, zurueck = 0, geladen = 0, altLaenge = -1, altZug = -1, wechsel = 0;
            float ruhe = Time.realtimeSinceStartup, anfang = ruhe;
            while (spiel.Stand != null && spiel.Stand.sieger < 0)
            {
                Spielstand s = spiel.Stand;
                int marke = s.verlauf.Count * 1000 + s.gebiete.Sum(g => g.truppen) + s.vorrat * 7 + (int)s.phase * 333;
                if (marke != altLaenge) { altLaenge = marke; ruhe = Time.realtimeSinceStartup; }
                if (Time.realtimeSinceStartup - ruhe > 40f || Time.realtimeSinceStartup - anfang > 600f)
                {
                    bericht.Add("FEHLER Partie " + name + " bleibt stehen: Runde " + s.runde + ", am Zug " + s.amZug + ", Phase " + s.phase + ", beschäftigt " + spiel.Beschaeftigt + ", zuletzt: " + s.chronik.LastOrDefault());
                    yield return Bild("20-haenger-" + keim);
                    break;
                }
                if (s.amZug != altZug)
                {
                    altZug = s.amZug; wechsel++;
                    if (bilder && wechsel == 14) { Time.timeScale = 1f; Oberflaeche.Selbst = false; yield return Warte(1.6f); yield return Bild("17-uebergabe"); Oberflaeche.Selbst = true; ui.ProbeKlick(); yield return Warte(2.5f); yield return Bild("17-mitten-im-spiel"); Time.timeScale = 8f; }
                }
                if (!spiel.Beschaeftigt && !s.Dran.Computer)
                {
                    if (taten > 0 && taten % 11 == 0 && zurueck <= taten / 11) { if (spiel.ProbeZurueck()) zurueck++; taten++; yield return null; continue; }
                    if (s.runde == 3 && geladen == 0)
                    {
                        geladen++;
                        string vorher = JsonUtility.ToJson(s);
                        spiel.ProbeFort();
                        Time.timeScale = 8f;
                        if (JsonUtility.ToJson(spiel.Stand) != vorher) bericht.Add("FEHLER Partie " + name + ": Laden ergibt einen anderen Stand");
                        yield return null; continue;
                    }
                    taten++;
                    spiel.ProbeTat(Regeln.Bot.Naechste(s, z));
                }
                yield return null;
            }
            Time.timeScale = 1f;
            Oberflaeche.Selbst = false;
            if (spiel.Stand != null) bericht.Add("Partie " + name + ": Sieger " + spiel.Stand.sieger + " nach Runde " + spiel.Stand.runde + ", " + taten + " Taten, " + wechsel + " Wechsel, " + zurueck + "x zurückgenommen, " + geladen + "x geladen, " + (Time.realtimeSinceStartup - anfang).ToString("0") + " s");
            yield return Warte(2f);
            if (bilder) yield return Bild("18-sieg");
            yield return Warte(6f);
            if (bilder) yield return Bild("19-partie-ende");
        }

        bool Will(string teil) => nur == null || nur.Contains(teil);

        static IEnumerator Warte(float sek) { float ende = Time.realtimeSinceStartup + sek; while (Time.realtimeSinceStartup < ende) yield return null; }

        IEnumerator Bild(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D b = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(Ordner, name + ".jpg"), b.EncodeToJPG(88));
            Destroy(b);
        }

        IEnumerator Miss(string name)
        {
            yield return Warte(0.5f);
            int n = 0; float t0 = Time.realtimeSinceStartup, max = 0f;
            while (Time.realtimeSinceStartup < t0 + 3f) { n++; max = Mathf.Max(max, Time.unscaledDeltaTime); yield return null; }
            bericht.Add(name + ": " + (n / 3f).ToString("0") + " Bilder/s, längstes Bild " + (max * 1000f).ToString("0") + " ms, " + Screen.width + "x" + Screen.height + ", " + SystemInfo.graphicsDeviceName);
        }
    }
}
