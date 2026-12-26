using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spiele.Meridian.Regeln;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>Wie Ereignisse aussehen: Kamera, Figuren, Klänge, Banner. Dazu Siegerfeier und Zeitraffer.</summary>
    public sealed partial class Spiel
    {
        static IEnumerator Warte(float sek) { for (float t = 0f; t < sek; t += Time.deltaTime) yield return null; }

        static Color Licht(int spieler) => spieler < 0 ? Mass.Gold : Mass.Licht[spieler];
        string Wer(int spieler) => spieler < 0 ? "Freie Truppen" : Stand.spieler[spieler].name;

        IEnumerator Zeige(Ereignis e, float tempo)
        {
            bool computer = Stand.Dran.Computer;
            switch (e.was)
            {
                case Was.RundenStart:
                    Klang.Spiel(Ton.Glocke, 0.8f);
                    break;

                case Was.LageWechsel:
                    Blick.Loese();
                    erde.Wetter(Stand, false);
                    ui.Aktualisiere(Stand, false, false);
                    if (e.lage == Weltlage.Ruhig || e.lage == Weltlage.Vulkan) break;
                    Klang.Spiel(e.lage == Weltlage.Sturm ? Ton.Sturm : e.lage == Weltlage.Finsternis ? Ton.Finsternis : Ton.Aufschwung);
                    Blick.Zeige(erde.Platz(e.lage == Weltlage.Sturm ? WeltDaten.Seeweg[Stand.lageOrt[0] * 2] : e.lage == Weltlage.Aufschwung ? Welt.Gebiete[Stand.lageOrt[0]][0] : Stand.Dran.hauptstadt, 0));
                    yield return ui.Banner(Worte.Name(e.lage), Stand.LageText(false), e.lage == Weltlage.Finsternis ? Mass.Karte[4] : e.lage == Weltlage.Sturm ? Mass.Karte[1] : Mass.Gold, tempo * 0.8f);
                    break;

                case Was.Vulkanausbruch:
                    erde.Wetter(Stand, false);
                    Blick.Blick(erde.Platz(e.gebiet, 0), 0.62f);
                    StartCoroutine(ui.Banner("Vulkanausbruch", e.text, Mass.Gefahr, tempo * 0.6f));
                    Klang.Spiel(Ton.Vulkan);
                    yield return Warte(1.3f);
                    erde.Krater(e.gebiet, out Vector3 krater, out Vector3 hoch);
                    Effekt.Vulkan(krater, hoch, 3.2f);
                    erde.Blitz(e.gebiet, Mass.Gefahr);
                    Blick.Stoss(0.22f);
                    yield return Warte(0.5f);
                    armeen.Falle(e.gebiet, e.anzahl, Vector3.zero);
                    if (e.anzahl > 0) Klang.Spiel(Ton.Fallen);
                    yield return Warte(2.2f / tempo);
                    armeen.Setze(Stand, e.gebiet);
                    Blick.Loese();
                    break;

                case Was.ZugStart:
                    erde.Wetter(Stand, false);
                    ui.Aktualisiere(Stand, false, false);
                    if (computer && !autopilot) yield return Warte(0.35f / tempo);
                    break;

                case Was.Gesetzt:
                    if (computer) { Blick.Zeige(erde.Platz(e.gebiet, 0)); yield return Warte(0.28f / tempo); }
                    armeen.Setze(Stand, e.gebiet);
                    erde.Blitz(e.gebiet, Licht(e.spieler) * 0.35f);
                    Klang.Spiel(Ton.Truppe, 0.9f, erde.Ort(e.gebiet));
                    if (computer) yield return Warte(0.45f / tempo);
                    break;

                case Was.BunkerGebaut:
                    if (computer) { Blick.Zeige(erde.Platz(e.gebiet, 0)); yield return Warte(0.28f / tempo); }
                    armeen.Setze(Stand, e.gebiet);
                    Klang.Spiel(Ton.Bunker, 1f, erde.Ort(e.gebiet));
                    Effekt.Rauch(erde.Ort(e.gebiet), erde.Oben(e.gebiet), 0.3f * erde.Massstab, 1.2f);
                    yield return Warte(0.5f / tempo);
                    break;

                case Was.Kampf:
                    yield return Kampf(e, tempo);
                    break;

                case Was.Erobert:
                    letzter = letzter ?? new Aktion { tat = Tat.Angriff, von = e.von, nach = e.gebiet };
                    eingezogen = e.gebiet;
                    erde.Besitzer(e.gebiet, e.spieler, false);
                    armeen.Setze(Stand, e.gebiet);
                    armeen.Setze(Stand, e.von);
                    bool eigener = e.gegner >= 0 && computer && !Stand.spieler[e.gegner].Computer;
                    Klang.Spiel(eigener ? Ton.Verloren : Ton.Erobert);
                    Effekt.Funken(erde.Ort(e.gebiet, 0.1f), Licht(e.spieler), 30, 1.1f, 1f);
                    int stadt = Stand.gebiete[e.gebiet].hauptstadtVon;
                    if (stadt >= 0 && stadt != e.spieler)
                    {
                        Klang.Spiel(Ton.Hauptstadt);
                        Blick.Stoss(0.15f);
                        yield return ui.Banner("Hauptstadt gefallen", Wer(e.spieler) + " hält jetzt " + Welt.Name(e.gebiet) + ", die Hauptstadt von " + Wer(stadt), Mass.Karte[e.spieler], tempo * 0.8f);
                    }
                    else if (stadt == e.spieler)
                    {
                        Klang.Spiel(Ton.Hauptstadt);
                        yield return ui.Banner("Hauptstadt zurückerobert", Wer(e.spieler) + " ist wieder zu Hause", Mass.Karte[e.spieler], tempo * 0.8f);
                    }
                    else yield return Warte(0.35f / tempo);
                    break;

                case Was.Nachgerueckt:
                    eingezogen = e.gebiet;
                    erde.Pfeil(null, Color.white);
                    armeen.Setze(Stand, e.von);
                    yield return armeen.Marschiere(new[] { e.von, e.gebiet }, e.spieler, e.anzahl, tempo * 1.5f);
                    armeen.Setze(Stand, e.gebiet);
                    Klang.Spiel(Ton.Truppe, 0.7f, erde.Ort(e.gebiet));
                    yield return Warte(0.15f / tempo);
                    break;

                case Was.Verlegt:
                    int[] weg = e.weg ?? new[] { e.von, e.gebiet };
                    Blick.Blick(Mitte(e.von, e.gebiet), Naehe(e.von, e.gebiet) * 0.6f);
                    erde.Pfeil(weg, Licht(e.spieler));
                    armeen.Setze(Stand, e.von);
                    yield return armeen.Marschiere(weg, e.spieler, e.anzahl, tempo);
                    erde.Pfeil(null, Color.white);
                    armeen.Setze(Stand, e.gebiet);
                    Klang.Spiel(Ton.Truppe, 0.8f, erde.Ort(e.gebiet));
                    yield return Warte(0.3f / tempo);
                    Blick.Loese();
                    break;

                case Was.KarteGespielt:
                    yield return Befehl(e, tempo, computer);
                    break;

                case Was.KarteGezogen:
                    Klang.Spiel(Ton.Karte);
                    if (!computer) { ui.Hinweis("Neue Befehlskarte: " + Worte.Name(e.karte), false); yield return Warte(1.1f / tempo); }
                    break;

                case Was.ZielErfuellt:
                case Was.GeheimErfuellt:
                    ui.Aktualisiere(Stand, false, false);
                    Klang.Spiel(e.was == Was.GeheimErfuellt ? Ton.Geheim : Ton.Stern);
                    Klang.Spiel(Ton.Stern);
                    Blick.Loese();
                    int fest = Stand.spieler[e.spieler].hauptstadt;
                    Effekt.Feuerwerk(erde.Ort(fest, 0.3f), erde.Oben(fest), Licht(e.spieler));
                    yield return ui.Banner(e.was == Was.GeheimErfuellt ? "Geheimauftrag erfüllt" : "Stern: " + Worte.Name(e.ziel), e.text, Mass.Karte[e.spieler], tempo * 0.6f);
                    break;

                case Was.Ausgeschieden:
                    Klang.Spiel(Ton.Verloren);
                    yield return ui.Banner(Wer(e.spieler) + " hat alles verloren", e.text, Mass.Karte[e.spieler], tempo * 0.7f);
                    break;

                case Was.Aufstand:
                    Blick.Blick(erde.Platz(e.gebiet, 0), 0.5f);
                    Klang.Spiel(Ton.Aufstand);
                    yield return Warte(0.7f / tempo);
                    erde.Besitzer(e.gebiet, e.spieler, false);
                    armeen.Setze(Stand, e.gebiet);
                    Effekt.Rauch(erde.Ort(e.gebiet), erde.Oben(e.gebiet), 0.4f * erde.Massstab, 1.5f);
                    yield return ui.Banner("Aufstand", e.text, Mass.Karte[e.spieler], tempo * 0.7f);
                    Blick.Loese();
                    break;

                case Was.ZugEnde:
                    Blick.Loese();
                    break;
            }
        }

        /// <summary>Blickpunkt zwischen zwei Gebieten, etwas näher am Ziel.</summary>
        Vector2 Mitte(int a, int b)
        {
            Vector2 p = erde.Platz(a, 0), q = erde.Platz(b, 0);
            return Blick.Karte && Mathf.Abs(p.x - q.x) > 180f ? q : Blick.Karte ? Vector2.Lerp(p, q, 0.55f) : Gestalt.Zwischen(p, q, 0.55f);
        }

        /// <summary>So nah kann die Kamera heran, dass beide Gebiete im Bild sind.</summary>
        static float Naehe(int a, int b) => Mathf.Clamp(1.05f - Welt.Winkel(a, b) / 62f, 0f, 0.78f);

        IEnumerator Kampf(Ereignis e, float tempo)
        {
            letzter = new Aktion { tat = Tat.Angriff, von = e.von, nach = e.gebiet };
            Klang.Musik(2);
            Blick.Blick(Mitte(e.von, e.gebiet), e.luft ? 0.25f : Naehe(e.von, e.gebiet));
            erde.Pfeil(new[] { e.von, e.gebiet }, Licht(e.spieler));
            yield return Warte(0.55f / tempo);
            erde.Pfeil(null, Color.white);
            erde.Blitz(e.gebiet, Mass.Gefahr * 0.5f);
            // Das Flugzeug kommt von weit her: Die Kamera dreht mit zum Ziel und ist vor den Fallschirmen da
            if (e.luft) Blick.Blick(erde.Platz(e.gebiet, 0), 0.5f);
            yield return schlacht.Spiele(e, Stand, tempo);
            if (!e.gewonnen)
            {
                gezeigt = null;
                armeen.Setze(Stand, e.von);
                armeen.Setze(Stand, e.gebiet);
                yield return Warte(0.15f / tempo);
            }
            gezeigt = null;
            ui.Aktualisiere(Stand, false, false);
            Klang.Musik(1);
        }

        IEnumerator Befehl(Ereignis e, float tempo, bool computer)
        {
            Klang.Spiel(Ton.KarteSpielen);
            if (e.gebiet >= 0) { Blick.Blick(erde.Platz(e.gebiet, 0), 0.4f); }
            if (computer || e.karte == Karte.Waffenruhe) StartCoroutine(ui.Banner(Worte.Name(e.karte), e.text, Mass.Karte[e.spieler], tempo * 0.85f));
            yield return Warte((computer ? 0.9f : 0.45f) / tempo);
            switch (e.karte)
            {
                case Karte.Nachschub:
                    armeen.Setze(Stand, e.gebiet);
                    erde.Blitz(e.gebiet, Licht(e.spieler));
                    Klang.Spiel(Ton.Truppe);
                    break;
                case Karte.Sabotage:
                    Klang.Spiel(Ton.Sabotage);
                    yield return Warte(0.25f);
                    Effekt.Explosion(erde.Ort(e.gebiet, 0.08f), erde.Oben(e.gebiet), 1.4f * erde.Massstab);
                    Klang.Spiel(Ton.Explosion);
                    Blick.Stoss(0.12f);
                    if (e.anzahl > 0) armeen.Falle(e.gebiet, e.anzahl, Vector3.zero);
                    yield return Warte(0.8f / tempo);
                    armeen.Setze(Stand, e.gebiet);
                    break;
                case Karte.Verdunkelung:
                    Klang.Spiel(Ton.Finsternis, 0.6f);
                    erde.Wetter(Stand, false);
                    erde.Blitz(e.gebiet, Mass.Licht[4]);
                    break;
                case Karte.Luftlandung:
                    Klang.Spiel(Ton.Flugzeug, 0.7f);
                    if (!computer) ui.Hinweis("Die Flugzeuge stehen bereit: Wähle dein Gebiet, dann ein Ziel irgendwo auf der Erde", false);
                    break;
            }
            yield return Warte(0.5f / tempo);
            Blick.Loese();
        }

        // ---------- Ende ----------

        IEnumerator Finale()
        {
            ui.Schliesse();
            Ansicht(false);
            gezeigt = null;
            Klang.Musik(1);
            Klang.Spiel(Ton.Sieg);
            int s = Stand.sieger;
            string wer = Stand.teams ? string.Join(" und ", Stand.spieler.Where(p => p.team == Stand.spieler[s].team).Select(p => p.name)) + " gewinnen!" : Stand.spieler[s].name + " gewinnt!";
            StartCoroutine(ui.Banner(wer, "Nach " + Stand.runde + " Runden", Mass.Karte[s], 0.42f));
            Blick.Loese();
            Blick.frei = false;
            if (Blick.Karte) { Blick.Rolle(false); ui.Flach(false); }
            Blick.Kreise(9f);
            List<int> ihre = Enumerable.Range(0, Welt.Zahl).Where(g => Stand.Unser(s, g)).ToList();
            for (int i = 0; i < 18 && ihre.Count > 0; i++)
            {
                List<int> vorn = ihre.Where(g => erde.Zugewandt(g) > 0.25f).ToList();
                if (vorn.Count > 0)
                {
                    int g = vorn[(i * 5) % vorn.Count];
                    Effekt.Feuerwerk(erde.Ort(g, 0.25f), erde.Oben(g), i % 2 == 0 ? Licht(s) : Mass.Gold);
                    erde.Blitz(g, Licht(s));
                }
                yield return new WaitForSeconds(0.24f);
            }
            try { File.Delete(Datei); } catch (Exception) { }
            ui.Ende(Stand);
        }

        /// <summary>Die ganze Partie als Film: Zug für Zug wechseln die Länder ihre Farbe, während sich die Welt dreht.</summary>
        IEnumerator Zeitraffer()
        {
            ui.Schliesse();
            Ansicht(false);
            armeen.Leere();
            Blick.frei = false;
            Blick.Zeige(new Vector2(10f, 24f));
            Blick.Kreise(16f);
            erde.sonneWie = () => Blick.Laenge - 20f; // immer Tag, wo man hinschaut
            List<Schnappschuss> v = Stand.verlauf;
            int[] alt = null;
            float je = Mathf.Clamp(22f / Mathf.Max(1, v.Count), 0.12f, 0.7f);
            for (int i = 0; i < v.Count; i++)
            {
                for (int g = 0; g < Welt.Zahl; g++) if (alt == null || alt[g] != v[i].besitzer[g]) erde.Besitzer(g, v[i].besitzer[g], i == 0);
                bool neu = alt != null && !alt.SequenceEqual(v[i].besitzer);
                alt = v[i].besitzer;
                ui.Zeitraffer("Runde " + v[i].runde + " · " + v[i].text, (i + 1f) / v.Count);
                if (neu) Klang.Spiel(Ton.Erobert, 0.25f);
                for (float t = 0f; t < je; t += Time.deltaTime)
                {
                    if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape)) { i = v.Count; break; }
                    yield return null;
                }
            }
            yield return Warte(1.2f);
            ui.Zeitraffer(null, 0f);
            erde.sonneWie = null;
            erde.Zeige(Stand, false);
            armeen.Stelle(Stand);
            Blick.Kreise(6f);
            ui.Ende(Stand);
        }
    }
}
