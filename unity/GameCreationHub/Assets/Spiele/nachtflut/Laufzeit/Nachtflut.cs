using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Basis.Hub;
using Kampf;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Nachtflut
{
    using Lage = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

    /// Nachtflut: Kampagne mit drei Einsätzen auf der Funkinsel, Regler aus dem Hub, Bilder, Messung und Programm-Probe.
    ///   -probe <bild.png>             Bot spielt alle drei Einsätze im Zeitraffer, Zeilen „PROBE …“ in <bild>.txt, Bilder daneben
    ///   -fotos <ordner> [-nur a,b]    abend, lampe, horde, nebel, steg, menue (1920 × 1080)
    ///   -messen <datei>               Bildzeiten: leere Insel, Nacht, 40 Infizierte, Nebel
    ///   -mission <1…3> [-stufe 0…2]   gleich in einen Einsatz springen
    public class Nachtflut : Spielablauf
    {
        public Buehne buehne;
        Kuestenton kueste;
        static readonly string[] BILDER = { "menue", "abend", "lampe", "horde", "nebel", "steg", "feuer" };
        /// Die Probe läuft über drei Szenen-Ladungen: Zeilen und nächster Einsatz überleben das Laden
        static List<string> probeZeilen;
        static int probeNr;

        static string Arg(string n)
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, n);
            return i >= 0 ? i + 1 < a.Length ? a[i + 1] : "" : null;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Leeren() { probeZeilen = null; probeNr = 0; }

        protected override bool Pruefung => HubPruefung.Aktiv || Arg("-probe") != null || Bilder;
        static bool Bilder => Arg("-fotos") != null || Arg("-messen") != null;
        protected override bool OhneAnzeige => HubPruefung.Aktiv && GameObject.Find("Hub Foto");

        protected override Kampagne Beschreibe() => new()
        {
            name = "nachtflut",
            titel = "Nachtflut",
            startFrei = new[] { "waffe:gewehr", "waffe:pistole", "waffe:schrotflinte", "waffe:granate", "aufsatz:griff", "aufsatz:zielfernrohr", "aufsatz:schalldaempfer" },
            klassen = new()
            {
                ["n1"] = () => new Batterien(),
                ["n2"] = () => new Funkmast(),
                ["n3"] = () => new Flucht(),
            },
        };

        // ---------- Regler (werte.json) ----------
        protected override void Regler()
        {
            if (KampfDaten.Waffen.TryGetValue("gewehr", out var w))
            {
                w.dmg = HubWerte.Zahl("waffe.schaden", 23);
                w.rpm = HubWerte.Zahl("waffe.feuerrate", 680);
                w.mag = HubWerte.Ganz("waffe.magazin", 30);
                w.reload = HubWerte.Zahl("waffe.nachladen", 2.1f);
            }
            float stoss = HubWerte.Zahl("waffe.rueckstoss", 100) / 100;
            foreach (var x in KampfDaten.Waffen.Values) x.recoil = stoss;
            var g = KampfDaten.GegnerW.basis;
            g.speed = HubWerte.Zahl("infizierte.tempo", 2.45f);
            g.damage = HubWerte.Zahl("infizierte.schaden", 14);
            KampfDaten.SpielerW.hp = HubWerte.Zahl("spieler.leben", 140);
        }

        protected override void Start()
        {
            if (Arg("-stufe") is { Length: > 0 } st && int.TryParse(st, out int stufe)) Lage.stufe = stufe;
            einsatz.FunkSpruch += (_, text) => buehne.klang.Funkspruch(text);
            kueste = FindFirstObjectByType<Kuestenton>();
            base.Start();
            if (Arg("-probe") is { Length: > 0 } bild) StartCoroutine(Probe(Path.GetFullPath(bild)));
            else if (Bilder) StartCoroutine(Aufnahmen());
            else if (HubPruefung.Aktiv) HubLauf();
            else if (Arg("-mission") is { Length: > 0 } m && int.TryParse(m, out int nr) && nr is > 0 and < 4 && !ImEinsatz) Beginne(nr - 1, null);
        }
        protected override void Update()
        {
            base.Update();
            buehne.klang.gedaempft = Mathf.MoveTowards(buehne.klang.gedaempft, ImEinsatz ? 0 : 1, Time.unscaledDeltaTime * 2);
            if (kueste) kueste.laut = 1 - buehne.klang.gedaempft * .7f;
        }

        /// Prüfung im Hub: Einsatz 2 (Nacht, Wellen, Lampe) läuft sofort, nach dem ersten Bild übernimmt der Bot
        void HubLauf()
        {
            Beginne(1, null);
            kaempfer.schadenFaktor = .2f;
            kaempfer.ersatz = _ => default;
            var bot = new Inselbot(kaempfer, einsatz);
            void Los() => kaempfer.ersatz = bot.Denk;
            if (HubPruefung.Begonnen) Los();
            else HubPruefung.Beginn += Los;
        }

        // ---------- Bilder und Messung ----------
        /// Ohne Fenster (-batchmode) zeichnet Unity nicht von selbst: Dann wird von Hand in ein Bild gerechnet, ohne Anzeige
        IEnumerator Aufnahmen()
        {
            string ordner = Arg("-fotos"), mess = Arg("-messen");
            var nur = Arg("-nur")?.Split(',');
            var namen = BILDER.Where(n => nur == null || nur.Contains(n)).ToList();
            bool hand = Application.isBatchMode;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            AudioListener.volume = 0;
            if (hand || mess != null) kamera.targetTexture = rt;
            if (hand) kamera.enabled = false;
            if (mess == null) Time.captureDeltaTime = Kaempfer.DT;
            var zeilen = new List<string> { $"Karte: {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, 1920×1080" };
            IEnumerator Warte(int bilder) { for (int i = 0; i < bilder; i++) { yield return null; if (hand) kamera.Render(); } }
            IEnumerator Nimm(string name)
            {
                if (ordner != null && namen.Contains(name))
                {
                    Directory.CreateDirectory(ordner);
                    if (!hand) yield return new WaitForEndOfFrame();
                    Speichere(kamera.targetTexture, Path.Combine(ordner, name + ".png"));
                    Debug.Log("BILD " + name);
                }
                if (mess != null) yield return Miss(name, zeilen);
            }

            yield return Warte(90);
            yield return Nimm("menue");
            Beginne(0, null);
            kaempfer.schadenFaktor = 0;
            kaempfer.ersatz = _ => default;
            Leere();
            kaempfer.Stelle(Einsatz.Boden(new Vector3(4.5f, 0, -14)), 12);
            yield return Warte(80);
            yield return Nimm("abend");

            Inselwetter.Stelle(true, .15f);
            buehne.lampe.Schalte(true);
            yield return Warte(80);
            Stellen("infiziert", 3, 9, 14);
            yield return Warte(50);
            yield return Nimm("lampe");
            Leere();
            Stellen("infiziert", 34, 11, 60);
            Stellen("infiziert_laeufer", 4, 14, 40);
            Stellen("infiziert_brocken", 2, 13, 26);
            yield return Warte(75);
            yield return Nimm("horde");
            if (mess != null) zeilen.Add(string.Format(CultureInfo.InvariantCulture, "Horde: {0} Infizierte, {1:0.00} ms Rechenzeit je Bild", Hordenregie.eins.Horde.Lebende, Hordenregie.eins.Millisekunden));
            Leere();
            Inselwetter.Stelle(true, .8f);
            kaempfer.Stelle(Einsatz.Boden(new Vector3(1, 0, -17)), 184);
            yield return Warte(80);
            yield return Nimm("nebel");
            kaempfer.Stelle(Einsatz.Boden(new Vector3(-1.9f, 0, -31.5f)), 8);
            Inselwetter.Stelle(false);
            buehne.lampe.Schalte(false);
            yield return Warte(80);
            yield return Nimm("steg");
            // Mündungsfeuer dicht neben dem hellen Betonsockel des Masts: darf das Bild nicht weiß brennen
            Inselwetter.Stelle(true, .15f);
            for (int i = 0; i < 24; i++)
            {
                var d = Quaternion.Euler(0, i * 15, 0) * Vector3.forward;
                var ort = Einsatz.Boden(d * 7);
                if (!Physics.Raycast(ort + Vector3.up * .8f, -d, out var t, 7, Ebene.WELT) || new Vector2(t.point.x, t.point.z).magnitude > 2) continue;
                var quer = Vector3.Cross(Vector3.up, d);
                kaempfer.Stelle(Einsatz.Boden(t.point + d * 1.1f - quer * .6f), Quaternion.LookRotation(quer).eulerAngles.y);
                break;
            }
            yield return Warte(80);
            Wirkung.Eins.Leuchte(kamera.transform.position + kamera.transform.forward * .7f + kamera.transform.right * .12f, 60000, .06f, 15);
            yield return Warte(1);
            yield return Nimm("feuer");
            if (!string.IsNullOrEmpty(mess)) File.WriteAllLines(mess, zeilen);
            Ende();
        }
        void Leere() { foreach (var g in Lage.gegner.ToArray()) if (g) Destroy(g.gameObject); }
        /// n Infizierte im Fächer vor dem Spieler
        void Stellen(string typ, int n, float weit, float breit)
        {
            for (int i = 0; i < n; i++)
            {
                float w = (kaempfer.Yaw + (n > 1 ? (i / (n - 1f) - .5f) * breit : 0)) * Mathf.Deg2Rad, r = weit + i % 4 * 2.2f;
                var p = kaempfer.transform.position + new Vector3(Mathf.Sin(w), 0, Mathf.Cos(w)) * r;
                Gegner.Stelle?.Invoke(new Aufstellung { typ = typ, ort = Einsatz.Boden(p), yaw = w * Mathf.Rad2Deg + 180, jagt = true, tag = "bild" });
            }
        }
        static IEnumerator Miss(string name, List<string> zeilen)
        {
            var dt = new List<float>();
            var gpu = new List<double>();
            var ft = new FrameTiming[1];
            for (float ende = Time.realtimeSinceStartup + 4; Time.realtimeSinceStartup < ende;)
            {
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                dt.Add(Time.unscaledDeltaTime * 1000);
                if (FrameTimingManager.GetLatestTimings(1, ft) > 0 && ft[0].gpuFrameTime > 0) gpu.Add(ft[0].gpuFrameTime);
            }
            dt.Sort();
            float mittel = dt.Average();
            string z = string.Format(CultureInfo.InvariantCulture, "MESSUNG {0}: {1:0.0} Bilder/s, Mittel {2:0.00} ms, langsamstes 1 % {3:0.00} ms, GPU {4:0.00} ms, {5} Bilder",
                name, 1000 / mittel, mittel, dt[(int)(dt.Count * .99f)], gpu.Count > 0 ? gpu.Average() : 0, dt.Count);
            zeilen.Add(z);
            Debug.Log(z);
        }
        static void Speichere(RenderTexture rt, string datei)
        {
            Texture2D t;
            if (rt)
            {
                t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                var alt = RenderTexture.active;
                RenderTexture.active = rt;
                t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                RenderTexture.active = alt;
            }
            else t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(datei, t.EncodeToPNG());
            Destroy(t);
        }

        // ---------- Programm-Probe ----------
        void Pruef(string name, bool ok, object wert)
        {
            string z = FormattableString.Invariant($"PROBE {(ok ? "ok" : "FEHLER")} {name}: {wert}");
            probeZeilen.Add(z);
            Debug.Log(z);
        }
        IEnumerator Probe(string bild)
        {
            Application.runInBackground = true;
            AudioListener.volume = 0;
            StartCoroutine(Wachhund(bild));
            IEnumerator Foto(string name)
            {
                yield return new WaitForEndOfFrame();
                Speichere(null, bild.Replace(".png", "-" + name + ".png"));
            }
            yield return new WaitForSeconds(1.5f);
            if (probeZeilen == null)
            {
                probeZeilen = new List<string>();
                Pruef("Daten geladen (Waffen)", KampfDaten.Waffen.Count >= 4, KampfDaten.Waffen.Count);
                Pruef("Kampagne (Einsätze)", Kampagne.missionen.Length == 3, Kampagne.missionen.Length);
                int frei = Hordenregie.eins.Horde.jagd.boden.frei.Count(f => f);
                Pruef("Lauffeld der Horde (freie Zellen)", frei > 8000, frei);
                foreach (string t in new[] { "infiziert", "infiziert_laeufer", "infiziert_brocken" })
                    Pruef("Körper " + t, Resources.Load<GameObject>("Figuren/" + t), Resources.Load<GameObject>("Figuren/" + t) ? "da" : "fehlt, nimmt den gewöhnlichen");
                Pruef("Bühne (Batterien, Boot, Mast)", buehne.batterien.Length == 3 && buehne.batterien.All(b => b) && buehne.boot && buehne.relais.Count(x => x) == 3, buehne.batterien.Length);
                yield return Foto("menue");
            }
            string n = "n" + (probeNr + 1);
            Beginne(probeNr, null);
            if (probeNr == 0) yield return Tasten();
            yield return Durchspielen(n, Foto);
            yield return new WaitForSecondsRealtime(3);
            yield return Foto(n + "-ergebnis");
            if (++probeNr < 3) { Menue.Starten(probeNr, false); yield break; }
            // Erst ganz zum Schluss: Der Lärm weckt die halbe Insel
            Beginne(0, null);
            kaempfer.schadenFaktor = 0;
            yield return new WaitForSeconds(1);
            yield return Ufer();
            yield return Nachpruefung.Waffen(kaempfer, waffen, (was, gut, wert) => Pruef(was, gut, wert));
            File.WriteAllLines(Path.ChangeExtension(bild, ".txt"), probeZeilen);
            Ende();
        }
        IEnumerator Tasten()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var k = InputSystem.AddDevice<Keyboard>();
            k.MakeCurrent();
            void Druck(params Key[] t) => InputSystem.QueueStateEvent(k, new KeyboardState(t));
            kaempfer.schadenFaktor = 0;
            yield return new WaitForSeconds(1);
            Pruef("Spieler steht am Boden", kaempfer.AmBoden, kaempfer.transform.position.ToString("0.0"));
            Pruef("Lauernde hinter den Schuppen", Hordenregie.eins.Horde.Lebende == 4, Hordenregie.eins.Horde.Lebende);
            float z = kaempfer.transform.position.z;
            Druck(Key.S);
            yield return new WaitForSeconds(.8f);
            Druck();
            Pruef("Taste S läuft rückwärts (m)", z - kaempfer.transform.position.z > 1.5f, (z - kaempfer.transform.position.z).ToString("0.0"));
            bool vorher = buehne.lampe.An;
            Druck(Key.F);
            yield return new WaitForSeconds(.2f);
            Druck();
            Pruef("Taste F schaltet die Lampe", buehne.lampe.An != vorher, buehne.lampe.An);
        }
        /// Rundum ans Ufer rennen und springen: Der Ring im knietiefen Wasser muss halten
        IEnumerator Ufer()
        {
            var ein = new SpielerEingabe { laufen = Vector2.up, sprinten = true };
            kaempfer.ersatz = _ => ein;
            var zurueck = kaempfer.transform.position;
            float yaw = kaempfer.Yaw, weit = -99, tief = 99, hoch = -99;
            Vector3 wo = zurueck;
            Time.timeScale = 2.5f;
            for (float w = 0; w < 360; w += 18)
            {
                if (Mathf.Abs(w - 180) < 12) continue; // Steg
                var d = Quaternion.Euler(0, w, 0) * Vector3.forward;
                // Nicht Einsatz.Boden: Das sucht nur bis 3 m Höhe, der Felskopf im Norden ist höher
                var ab = d * (InselForm.Grenze(w) - 6);
                kaempfer.Stelle(new Vector3(ab.x, InselForm.Hoehe(ab.x, ab.z) + .1f, ab.z), w);
                var ring = d * InselForm.Grenze(w);
                hoch = Mathf.Max(hoch, InselForm.Hoehe(ring.x, ring.z));
                for (float t = 0; t < 2.6f; t += Time.deltaTime)
                {
                    ein.springen = t % .3f < .1f;
                    var p = kaempfer.transform.position;
                    float raus = new Vector2(p.x, p.z).magnitude - InselForm.Grenze(Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg);
                    if (raus > weit) { weit = raus; wo = p; }
                    tief = Mathf.Min(tief, p.y);
                    yield return null;
                }
            }
            Time.timeScale = 1;
            Pruef("Ufer hält rundum (weitester Schritt über den Ring, tiefster Punkt, höchster Boden am Ring in m)", weit < .6f && tief > InselForm.MEER - 1.2f, $"{weit:0.0} bei {wo:0}, {tief:0.0}, {hoch:0.0}");
            kaempfer.Stelle(zurueck, yaw);
        }
        IEnumerator Durchspielen(string n, Func<string, IEnumerator> foto)
        {
            kaempfer.schadenFaktor = .35f; // prüft den Ablauf; wie schwer es ist, rechnet unity/werkzeuge/nachttest
            var bot = new Inselbot(kaempfer, einsatz);
            kaempfer.ersatz = bot.Denk;
            string altes = null;
            int bilder = 0, meiste = 0;
            float ms = 0;
            Time.timeScale = 2.5f;
            while (ImEinsatz && einsatz.Kette.Zeit < 420)
            {
                string ziel = einsatz.Kette.Aktuell?.werte.id;
                if (ziel != altes) { if (altes != null) Pruef($"{n} Ziel {altes} erledigt (Sekunde)", true, einsatz.Kette.Zeit.ToString("0")); altes = ziel; }
                meiste = Mathf.Max(meiste, Hordenregie.eins.Horde.Lebende);
                ms = Mathf.Max(ms, Hordenregie.eins.Millisekunden);
                if (waffen.Reserve < 30) kaempfer.Munition(1);
                if (bilder < 3 && bot.Ziel && Vector3.Distance(bot.Ziel.transform.position, kaempfer.transform.position) < 9 && einsatz.Kette.Zeit > 12 + bilder * 25)
                    yield return foto(n + "-" + ++bilder);
                yield return null;
            }
            Time.timeScale = 1;
            if (ImEinsatz) { Pruef($"{n} geschafft", false, $"nach 420 s offen: {altes}, Spieler bei {kaempfer.transform.position}"); yield break; }
            Pruef($"{n} geschafft", Ergebnis is { geschafft: true }, Ergebnis == null ? "kein Ergebnis" : Ergebnis.geschafft ? $"{Ergebnis.punkte} Punkte, {einsatz.Zaehler.abschuesse} erledigt" : Ergebnis.text);
            Pruef($"{n} Horde (meiste gleichzeitig, längstes Bild in ms)", meiste >= 4, $"{meiste}, {ms:0.00}");
        }
        IEnumerator Wachhund(string bild)
        {
            yield return new WaitForSecondsRealtime(300);
            Pruef("Probe in der Zeit fertig", false, $"Einsatz {probeNr + 1} nach 300 s abgebrochen");
            File.WriteAllLines(Path.ChangeExtension(bild, ".txt"), probeZeilen);
            Ende();
        }
        static void Ende()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
