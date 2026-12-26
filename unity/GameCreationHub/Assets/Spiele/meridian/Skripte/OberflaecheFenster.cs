using System;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Meridian
{
    /// <summary>Fenster in der Mitte (Menü, Einstellungen, Regeln, Waffenruhe) und die Chronik am rechten Rand.</summary>
    public sealed partial class Oberflaeche
    {
        VisualElement fensterGrund, fenster, chronik;
        /// <summary>Was Esc im offenen Fenster tut; null = schließen.</summary>
        Action fensterZurueck;
        ScrollView chronikListe;
        bool chronikOffen;
        int chronikStand = -1;
        string chronikLetzte;

        /// <summary>Öffnet ein Blatt mit Kartenrand in der Mitte und liefert seinen Inhalt.</summary>
        VisualElement OeffneFenster(string klassen, Action zurueck = null)
        {
            Zeige(gebietskarte, false);
            gebietGezeigt = -1;
            ZeigeGeheim(false);
            fensterGrund.Clear();
            VisualElement inhalt = Bogen(fensterGrund, "fenster " + klassen);
            fenster = inhalt.parent;
            fensterZurueck = zurueck;
            Zeige(fensterGrund, true);
            fensterGrund.BringToFront();
            fenster.AddToClassList("kommt");
            VisualElement f = fenster;
            Spaeter(f, 20, () => f.RemoveFromClassList("kommt"));
            return inhalt;
        }

        void SchliesseFenster()
        {
            fenster = null;
            fensterZurueck = null;
            fensterGrund.Clear();
            Zeige(fensterGrund, false);
            tastenAb = Time.unscaledTime + 0.25f;
        }

        // ---------- Menü und Einstellungen ----------

        void OeffneMenue()
        {
            Klang.Spiel(Ton.Papier, 0.7f);
            VisualElement f = OeffneFenster("menue");
            Kopfzeile(f, "Pause", SchliesseFenster);
            Knopf(f, "Weiterspielen", "haupt", SchliesseFenster);
            Knopf(f, "Regeln", "", () => OeffneRegeln(0, OeffneMenue));
            Knopf(f, "Einstellungen", "", () => OeffneEinstellungen(OeffneMenue));
            Knopf(f, "Zum Titelbild", "", () => { SchliesseFenster(); ZumTitel?.Invoke(); });
            Knopf(f, "Spiel beenden", "", () => Beenden?.Invoke());
        }

        void OeffneEinstellungen(Action zurueck)
        {
            Action schluss = zurueck ?? SchliesseFenster;
            VisualElement f = OeffneFenster("einstellungen", zurueck);
            Kopfzeile(f, "Einstellungen", schluss);
            Lautstaerke(f, "Musik", Klang.LautMusik, x => { Klang.LautMusik = x; Merke("meridian-musik", x); });
            Lautstaerke(f, "Klänge", Klang.LautTon, x => { Klang.LautTon = x; Merke("meridian-ton", x); Klang.Spiel(Ton.WuerfelLiegt); });
            VisualElement t = Kasten(f, "tastenliste");
            Text(t, "Tasten", "fett tastentitel");
            string[] n = { "Leertaste oder Enter", "Weiter", "1, 2, 3", "Truppen je Klick", "Z", "Rückgängig", "M", "Globus oder Karte", "C", "Chronik", "T", "Nächster Stil", "Esc", "Zurück oder Menü" };
            for (int i = 0; i < n.Length; i += 2)
            {
                VisualElement z = Kasten(t, "zeile zwischen tastenzeile");
                Text(z, n[i], "fett");
                Text(z, n[i + 1], "text");
            }
            Knopf(f, "Fertig", "haupt", schluss);
        }

        static void Lautstaerke(VisualElement f, string name, float wert, Action<float> setze)
        {
            VisualElement z = Kasten(f, "zeile zwischen lautkopf");
            Text(z, name, "fett");
            Label l = Text(z, "", "fett");
            void Male(int n) { l.text = n == 0 ? "aus" : n * 5 + " %"; }
            int start = Mathf.RoundToInt(Mathf.Clamp01(wert) * 20f);
            Male(start);
            new Regler(f, 0, 20, start, n => { Male(n); setze(n / 20f); });
        }

        static void Merke(string schluessel, float wert) { try { PlayerPrefs.SetFloat(schluessel, wert); PlayerPrefs.Save(); } catch (Exception) { } }

        static void LadeLautstaerke()
        {
            try
            {
                Klang.LautMusik = PlayerPrefs.GetFloat("meridian-musik", Klang.LautMusik);
                Klang.LautTon = PlayerPrefs.GetFloat("meridian-ton", Klang.LautTon);
            }
            catch (Exception) { }
        }

        // ---------- Waffenruhe ----------

        void OeffneWaffenruhe()
        {
            VisualElement f = OeffneFenster("waffenruhe");
            Kopfzeile(f, "Waffenruhe", SchliesseFenster);
            Text(f, "Mit wem? Ihr greift euch bis zu deinem nächsten Zug nicht an.", "text umbruch absatz");
            for (int i = 0; i < stand.spieler.Count; i++)
            {
                Aktion a = Aktion.Spiele(Karte.Waffenruhe, -1, i);
                if (stand.Grund(a) != null) continue;
                VisualElement z = Kasten(f, "zeile gegner " + F(i), true);
                Text(z, stand.spieler[i].name, "fett dehn kurz gegnername ton");
                Text(z, stand.Anzahl(i) + (stand.Anzahl(i) == 1 ? " Gebiet" : " Gebiete"), "text ton");
                z.RegisterCallback<ClickEvent>(e => { Klang.Spiel(Ton.KarteSpielen); SchliesseFenster(); Gewollt?.Invoke(a); });
            }
        }

        // ---------- Regeln ----------

        static readonly string[] RegelTitel = { "So gewinnst du", "Dein Zug", "Kampf", "Nacht und Weltlage", "Befehlskarten" };

        void OeffneRegeln(int seite, Action zurueck)
        {
            Action schluss = zurueck ?? SchliesseFenster;
            VisualElement f = OeffneFenster("regeln", zurueck);
            Male();
            void Male()
            {
                f.Clear();
                Kopfzeile(f, RegelTitel[seite], schluss);
                VisualElement m = Kasten(f, "zeile regelmitte");
                Bild(m, "Tafel" + (seite + 1), "regelbild");
                VisualElement t = Kasten(m, "spalte dehn regeltext");
                if (seite == 0) RegelnZiel(t); else if (seite == 1) RegelnZug(t); else if (seite == 2) RegelnKampf(t); else if (seite == 3) RegelnNacht(t); else RegelnKarten(t);
                VisualElement u = Kasten(f, "zeile zwischen regelfuss");
                Knopf(u, "Zurück", seite == 0 ? "gesperrt" : "", () => Blaettere(-1), null, Ton.Papier);
                VisualElement p = Kasten(u, "zeile");
                for (int i = 0; i < RegelTitel.Length; i++)
                {
                    int n = i;
                    VisualElement q = Kasten(p, "seitenpunkt" + (i == seite ? " an" : ""), true);
                    Text(q, (i + 1).ToString(), "fett seitennummer");
                    q.RegisterCallback<ClickEvent>(e => { Klang.Spiel(Ton.Papier); seite = n; Male(); });
                }
                if (seite < RegelTitel.Length - 1) Knopf(u, "Weiter", "haupt", () => Blaettere(1), null, Ton.Papier);
                else Knopf(u, "Fertig", "haupt", schluss);
            }
            void Blaettere(int n) { int neu = Mathf.Clamp(seite + n, 0, RegelTitel.Length - 1); if (neu != seite) { seite = neu; Male(); } }
        }

        static void Absatz(VisualElement e, string text) => Text(e, text, "text umbruch absatz");

        static void Regelzeile(VisualElement e, string icon, string name, string text)
        {
            VisualElement z = Kasten(e, "zeile regelzeile");
            Bild(z, "Icon" + icon, "regelicon", Tinte);
            VisualElement t = Kasten(z, "spalte dehn");
            Text(t, name, "fett regelname");
            Text(t, text, "text umbruch regelsatz");
        }

        void RegelnZiel(VisualElement e)
        {
            int n = partie.sterne > 0 ? partie.sterne : 3;
            Absatz(e, "Wer zuerst " + Sterne(n) + " hat, gewinnt sofort. Oder wer allein übrig bleibt.");
            Regelzeile(e, "Stern", "Sechs offene Ziele", "Jedes bringt einen Stern, aber nur dem Ersten, der es schafft.");
            Regelzeile(e, "Geheim", "Dein Geheimauftrag", "Bringt auch einen Stern. Nur du kennst ihn. Geprüft wird am Ende deines Zugs.");
            Regelzeile(e, "Nachschub", "Prämie", "Jeder Stern bringt dir im nächsten Zug " + Zahlen.SternPraemie + " Truppen. Mehr als einen Stern je Zug gibt es nicht.");
            Regelzeile(e, "Kompass", "Teams", "Im Team zählen eure Sterne zusammen. Ihr braucht einen mehr.");
            if (Zahlen.RundenMax > 0) Regelzeile(e, "Globus", "Nach " + Zahlen.RundenMax + " Runden", "Dann gewinnt, wer die meisten Sterne hat.");
        }

        static void RegelnZug(VisualElement e)
        {
            Regelzeile(e, "Nachschub", "1. Verstärken", "Je " + Zahlen.GebieteJeTruppe + " Gebiete bringen eine Truppe, mindestens " + Zahlen.MindestTruppen + ". Dazu kommen ganze Regionen und deine Hauptstadt.");
            Regelzeile(e, "Bunker", "Bunker", "Kostet beim Verstärken " + Zahlen.BunkerKosten + " Truppen und schützt ein Gebiet.");
            Regelzeile(e, "Angriff", "2. Angreifen", "So oft du willst, über Grenzen und Seewege. Eine Truppe bleibt immer stehen.");
            Regelzeile(e, "Marsch", "3. Verlegen", "Einmal Truppen durch dein eigenes Land verschieben.");
            Regelzeile(e, "Luftlandung", "Befehlskarte", "Hast du etwas erobert, ziehst du am Ende deines Zugs eine Karte.");
            Regelzeile(e, "Hauptstadt", "Alles verloren?", "Du kommst einmal mit einem Aufstand in einem fremden Gebiet zurück.");
        }

        static void RegelnKampf(VisualElement e)
        {
            Absatz(e, "Der Angriff würfelt mit bis zu 3 Würfeln, die Abwehr mit bis zu 2. Der höchste kämpft gegen den höchsten, der zweite gegen den zweiten. Wer verliert, verliert eine Truppe.");
            Regelzeile(e, "Sonne", "Gleichstand bei Tag", "Die Abwehr gewinnt.");
            Regelzeile(e, "Mond", "Gleichstand bei Nacht", "Beim höchsten Würfel gewinnt der Angriff.");
            Regelzeile(e, "Bunker", "Bunker und Hauptstadt", "Der höchste Würfel der Abwehr zählt 1 mehr.");
            Regelzeile(e, "Wuerfel", "Bis zum Ende", "Lange Schlachten würfelt der Laptop für dich durch. Die Siegchance siehst du vorher.");
        }

        static void RegelnNacht(VisualElement e)
        {
            Absatz(e, "Die Nacht wandert mit jedem Zug nach Westen. Dazu hat jede Runde ihre Weltlage. Du siehst immer schon die nächste.");
            Regelzeile(e, "Sturm", "Sturm", "Zwei Seewege sind gesperrt.");
            Regelzeile(e, "Vulkan", "Vulkan", "Ein Gebiet verliert die Hälfte seiner Truppen.");
            Regelzeile(e, "Aufschwung", "Aufschwung", "Eine Region bringt doppelt so viele Truppen.");
            Regelzeile(e, "Finsternis", "Sonnenfinsternis", "Eine Runde lang ist überall Nacht.");
        }

        static void RegelnKarten(VisualElement e)
        {
            Absatz(e, "Spiele eine Karte je Zug. Höchstens " + Zahlen.KartenMax + " passen auf die Hand.");
            foreach (Karte k in new[] { Karte.Nachschub, Karte.Luftlandung, Karte.Sabotage, Karte.Waffenruhe, Karte.Eilmarsch, Karte.Verdunkelung })
                Regelzeile(e, k.ToString(), Worte.Name(k), Worte.Wirkung(k) + ".");
        }

        // ---------- Chronik ----------

        void BaueChronik()
        {
            chronik = Kasten(wurzel, "blatt chronik zu", true);
            Kopfzeile(chronik, "Chronik", () => ZeigeChronik(false));
            chronikListe = Dazu(chronik, new ScrollView(ScrollViewMode.Vertical), "chronikliste", true);
            chronikListe.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            // Eigenes Mausrad: Die Schrittweite von ScrollView hängt vom Eingabesystem ab.
            chronikListe.RegisterCallback<WheelEvent>(e =>
            {
                chronikListe.verticalScroller.value += Mathf.Sign(e.delta.y) * 96f;
                e.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
        }

        void ZeigeChronik(bool an)
        {
            if (chronikOffen == an) return;
            chronikOffen = an;
            Klasse(chronik, "zu", !an);
            if (an) { chronikStand = -1; FuelleChronik(); chronik.BringToFront(); }
        }

        /// <summary>Neuestes oben, damit niemand scrollen muss.</summary>
        void FuelleChronik()
        {
            if (stand == null) return;
            int n = stand.chronik.Count;
            string letzte = n > 0 ? stand.chronik[n - 1] : "";
            if (chronikStand == n && chronikLetzte == letzte) return;
            chronikStand = n;
            chronikLetzte = letzte;
            chronikListe.Clear();
            for (int i = n - 1; i >= 0 && i >= n - 120; i--)
            {
                string t = stand.chronik[i];
                int ort = OrtIn(t), wer = WerIn(t);
                VisualElement z = Kasten(chronikListe, "zeile chronikzeile" + (ort >= 0 ? " frei" : ""), true);
                Kasten(z, "farbfleck " + (wer >= 0 ? F(wer) : "fwelt"));
                Text(z, t, "text umbruch dehn");
                if (ort >= 0) z.RegisterCallback<ClickEvent>(e => { Klang.Spiel(Ton.Klick); ZeigeGebiet?.Invoke(ort); });
            }
        }

        /// <summary>Spieler, mit dessen Namen der Satz beginnt. -1 = keiner.</summary>
        int WerIn(string t)
        {
            int best = -1;
            for (int i = 0; i < stand.spieler.Count; i++)
            {
                string n = stand.spieler[i].name;
                if (t.StartsWith(n + " ", StringComparison.Ordinal) && (best < 0 || n.Length > stand.spieler[best].name.Length)) best = i;
            }
            return best;
        }

        /// <summary>Zuletzt genanntes Gebiet im Satz. -1 = keins.</summary>
        static int OrtIn(string t)
        {
            int best = -1, wo = -1;
            for (int g = 0; g < Welt.Zahl; g++)
            {
                int p = t.LastIndexOf(Welt.Name(g), StringComparison.Ordinal);
                if (p > wo) { wo = p; best = g; }
            }
            return best;
        }
    }
}
