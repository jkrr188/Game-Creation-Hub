using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basis.Hub;
using Spiele.Inselreiche.Regeln;
using UnityEngine;

namespace Spiele.Inselreiche
{
    /// <summary>
    /// Bilderprobe des fertigen Programms: "-inselProbe &lt;Ordner&gt;" spielt feste Szenen ab, macht Bilder, misst die Bildrate und beendet sich.
    /// Mit "-inselNur kampf,titel" nur diese Teile.
    /// </summary>
    public sealed class InselProbe : MonoBehaviour
    {
        static string ordner;
        static bool gelesen;
        public static string Ordner { get { if (!gelesen) { gelesen = true; ordner = HubDatei.Argument("-inselProbe"); if (string.IsNullOrEmpty(ordner)) ordner = null; } return ordner; } }

        readonly List<string> bericht = new List<string>();
        string[] nur;

        IEnumerator Start()
        {
            Directory.CreateDirectory(Ordner);
            string n = HubDatei.Argument("-inselNur");
            nur = string.IsNullOrEmpty(n) ? null : n.Split(',');
            AudioListener.volume = 0f;
            QualitySettings.vSyncCount = 0;
            Application.logMessageReceived += (text, spur, art) => { if (art != LogType.Log && art != LogType.Warning) bericht.Add("FEHLER " + text + " | " + (spur ?? "").Split('\n').FirstOrDefault()); };
            yield return Warte(4f);
            Oberflaeche ui = Oberflaeche.Da;
            Spiel spiel = Spiel.Da;

            if (Will("titel")) yield return Bild("01-titel");
            if (Will("auftritt"))
            {
                spiel.Beginne(new Partie(), 11);
                yield return Warte(1.6f); yield return Bild("02-auftritt-a");
                yield return Warte(2f); yield return Bild("02-auftritt-b");
                yield return Warte(3.5f); yield return Bild("02-auftritt-c-drache");
                yield return Warte(6.5f); yield return Bild("03-uebergabe");
            }

            Spielstand s = Mitte(11, 13);
            if (Will("spiel"))
            {
                spiel.ProbeStand(s);
                yield return Warte(3f); yield return Bild("04-spiel-sued"); yield return Miss("Spielansicht");
                int f = s.felder.First(x => x.besitzer == s.amZug && x.heimat).nummer;
                ui.Feldmenue(s, f, new Vector2(Screen.width * 0.62f, Screen.height * 0.45f));
                yield return Warte(0.6f); yield return Bild("05-feldmenue");
                ui.Feldmenue(s, -1, Vector2.zero);
                spiel.Blick.Setze(1 - s.amZug, true);
                ui.Spielansicht(false);
                yield return Warte(1.5f); yield return Bild("06-andere-seite");
                spiel.Blick.vonOben = true;
                yield return Warte(2f); yield return Bild("07-von-oben");
                spiel.Blick.Setze(0, true);
            }
            if (Will("wetter"))
            {
                spiel.ProbeStand(s);
                ui.Spielansicht(false);
                for (int w = 0; w < 6; w++) { WetterBild.Da.Setze((Wetter)w); yield return Warte(2.5f); yield return Bild("08-wetter-" + w + "-" + (Wetter)w); }
                WetterBild.Da.Setze(Wetter.Sonne);
            }
            if (Will("nah"))
            {
                spiel.ProbeStand(s);
                ui.Spielansicht(false);
                Feld h = s.felder.First(x => x.besitzer == 0 && x.heimat);
                spiel.Blick.Blick(Brett.Da.Ort(h.nummer), 4.2f, 30f); yield return Warte(2.5f); yield return Bild("09-nah-heimat");
                Feld b = s.felder.FirstOrDefault(x => x.bau == Bauwerk.Burg) ?? h;
                spiel.Blick.Blick(Brett.Da.Ort(b.nummer), 4f, 28f); yield return Warte(2.5f); yield return Bild("09-nah-burg");
                spiel.Blick.Blick(new Vector3(0f, 0.9f, 0f), 5f, 22f); yield return Warte(2.5f); yield return Bild("09-nah-drache");
                Feld w = s.felder.First(x => x.land == Landschaft.Wald);
                spiel.Blick.Blick(Brett.Da.Ort(w.nummer), 4f, 28f); yield return Warte(2.5f); yield return Bild("09-nah-wald");
                Feld g = s.felder.First(x => x.land == Landschaft.Gold);
                spiel.Blick.Blick(Brett.Da.Ort(g.nummer), 4f, 28f); yield return Warte(2.5f); yield return Bild("09-nah-gold");
            }
            if (Will("bauen"))
            {
                spiel.ProbeStand(s);
                Feld b = s.felder.First(x => x.besitzer == s.amZug && x.bau == Bauwerk.Nichts && x.land != Landschaft.Drache);
                Brett.Da.Markiere(s.felder.Where(x => x.Fest && x.besitzer < 0).Select(x => x.nummer), Mass.Holo);
                Brett.Da.Vorschau(Tat.Dorf, b.nummer, s.amZug);
                yield return Warte(1f); yield return Bild("10-markierung");
                Brett.Da.Markiere(new int[0], Mass.Holo); Brett.Da.Vorschau(Tat.Dorf, -1, 0);
                spiel.Blick.Blick(Brett.Da.Ort(b.nummer), 6f, 35f); yield return Warte(1.5f);
                StartCoroutine(Brett.Da.Spiele(new Ereignis { was = Was.DorfGebaut, team = s.amZug, feld = b.nummer }, 0.6f));
                yield return Warte(0.7f); yield return Bild("11-bau-hologramm");
                yield return Warte(0.8f); yield return Bild("11-bau-waechst");
            }
            if (Will("kampf"))
            {
                spiel.ProbeStand(s);
                ui.Spielansicht(false);
                Feld ziel = s.felder.First(x => x.besitzer == 1 && !x.heimat && x.land != Landschaft.Drache), von = s.Nachbarn(ziel).First();
                Kampfbild.Da.Abwehr(2, Bauwerk.Dorf);
                var e = new Ereignis { was = Was.Kampf, team = 0, feld = ziel.nummer, von = von.nummer, anzahl = 3, wuerfelAngriff = new[] { 0, 2, 1 }, wuerfelAbwehr = new[] { 0, 1, 0 }, verluste = 0, verluste2 = 1 };
                StartCoroutine(spiel.ProbeZeige(e));
                for (int i = 0; i < 12; i++) { yield return Warte(1.05f); yield return Bild("12-kampf-" + i); if (i == 4) ui.ProbeKlick(); }
                yield return Miss("Kampf");
                yield return Warte(2f);
            }
            if (Will("drache"))
            {
                spiel.ProbeStand(s);
                ui.Spielansicht(false);
                Feld ziel = s.felder.First(x => x.besitzer == 0 && !x.heimat && x.land != Landschaft.Drache);
                StartCoroutine(Hinter(spiel.ProbeZeige(new Ereignis { was = Was.DracheErwacht, team = 0, text = "Er hat es auf die Führenden abgesehen" }), spiel.ProbeZeige(new Ereignis { was = Was.FeldVerbrannt, team = 0, feld = ziel.nummer, text = "" })));
                for (int i = 0; i < 9; i++) { yield return Warte(0.95f); yield return Bild("13-drache-" + i); }
                yield return Warte(4f); yield return Bild("13-drache-danach");
            }
            if (Will("ende"))
            {
                Spielstand z = Mitte(11, 999);
                spiel.ProbeStand(z);
                ui.Spielansicht(false);
                ui.Ende(z);
                yield return Warte(1.5f); yield return Bild("14-ende");
            }
            File.WriteAllLines(Path.Combine(Ordner, "bericht.txt"), bericht.Distinct());
            Application.Quit();
        }

        static IEnumerator Hinter(IEnumerator a, IEnumerator b) { yield return a; yield return b; }

        bool Will(string teil) => nur == null || nur.Contains(teil);

        /// <summary>Partie, die der Computer so viele Züge weit gespielt hat.</summary>
        static Spielstand Mitte(uint keim, int zuege)
        {
            Spielstand s = Spielstand.Neu(keim, "Team Rot", "Team Blau", out _);
            var z = new Zufall(4);
            int n = 0;
            while (s.sieger < 0 && n < zuege) { Aktion a = Regeln.Bot.Naechste(s, z); s.Tue(a); if (a.tat == Tat.ZugEnde) n++; }
            return s;
        }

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
