using System;
using System.Collections;
using Spiele.Inselreiche.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Inselreiche
{
    /// <summary>
    /// Alle Anzeigen (UI Toolkit). Kennt nur den Spielstand zum Zeigen, ändert ihn nie, sondern meldet Wünsche als Ereignis.
    /// Aufgeteilt in Oberflaeche*.cs: Bauteile, Leiste (Spielansicht), Fenster, Feld, Titel, Ablauf. Aussehen: Resources/InselUI/Inselreiche.uss.
    /// </summary>
    public sealed partial class Oberflaeche : MonoBehaviour
    {
        public static Oberflaeche Da { get; private set; }

        /// <summary>Setzt der Bauplan (OberflaecheBau). Fehlt es, legt Awake selbst eins an.</summary>
        public UIDocument dokument;

        public event Action<Partie> NeuesSpiel;
        public event Action Fortsetzen, ZumTitel, Beenden;
        /// <summary>Tat in der Leiste gewählt, die noch ein Feld braucht. null = Auswahl aufheben.</summary>
        public event Action<Tat?> TatGewaehlt;
        /// <summary>Fertige Tat ohne Feldwahl (Markt, Handel nach Zustimmung, Wetterzauber, Drachenhorn, Zug beenden) oder aus Feldmenü und Kampfkarte.</summary>
        public event Action<Aktion> Gewollt;
        public event Action Weiter;
        public event Action Rueckgaengig;

        /// <summary>Liegt die Maus über einer Anzeige? Dann ignoriert das Brett Klicks.</summary>
        public bool MausDrauf
        {
            get
            {
                if (Gesperrt) return true;
                IPanel p = wurzel?.panel;
                if (p == null) return false;
                VisualElement v = p.Pick(Punkt(Input.mousePosition));
                return v != null && v != p.visualTree && v != wurzel && v != dokument.rootVisualElement;
            }
        }

        /// <summary>Ist ein Fenster offen (Markt, Regeln, Menü, Übergabe), das das Brett sperrt?</summary>
        public bool Gesperrt => fenster != null || Sichtbar(titel) || Sichtbar(uebergabe) || Sichtbar(abwehr) || Sichtbar(ende);

        /// <summary>Feld, zu dem das Feldmenü zuletzt offen war: Ausgangsfeld, wenn danach TatGewaehlt(Ziehen) kommt. -1 = keins.</summary>
        public int MenueFeld { get; private set; } = -1;
        /// <summary>So viele Ritter sollen vom <see cref="MenueFeld"/> aus ziehen.</summary>
        public int MenueAnzahl { get; private set; } = 1;

        /// <summary>Automatische Probepartien: Übergabe, Abwehrruf und Handelsfrage bestätigen sich nach 0,3 s von selbst.</summary>
        public static bool Selbst;
        const float SelbstNach = 0.3f;

        VisualElement wurzel;
        Spielstand stand;
        Partie partie = new Partie();

        void Awake()
        {
            Da = this;
            LadeLautstaerke();
            SichereEingabe();
        }

        void Start() { Bereit(); }

        /// <summary>Baut alle Anzeigen beim ersten Gebrauch auf.</summary>
        bool Bereit()
        {
            if (wurzel != null) return true;
            if (dokument == null) dokument = GetComponent<UIDocument>();
            if (dokument == null) dokument = gameObject.AddComponent<UIDocument>();
            if (dokument.panelSettings == null)
            {
                var p = ScriptableObject.CreateInstance<PanelSettings>();
                p.themeStyleSheet = Resources.Load<ThemeStyleSheet>("InselUI/Thema");
                p.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                p.referenceResolution = new Vector2Int(1920, 1080);
                p.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                p.match = 0.5f;
                dokument.panelSettings = p;
            }
            VisualElement grund = dokument.rootVisualElement;
            if (grund == null) return false;
            BaueAlles(grund);
            return true;
        }

        void BaueAlles(VisualElement grund)
        {
            grund.Clear();
            grund.pickingMode = PickingMode.Ignore;
            wurzel = Kasten(grund, "insel");
            BaueMarken();
            BaueLeiste();
            BaueFeld();
            BaueChronik();
            BaueAblauf();
            BaueTitel();
            fensterGrund = Kasten(wurzel, "fenstergrund aus", true);
            BaueBanner();
        }

        void Update()
        {
            if (wurzel == null) return;
            ZaehleWaren(Time.unscaledDeltaTime);
            if (Input.GetKeyDown(KeyCode.Escape)) { Zurueck(); return; }
            if (Sichtbar(rueckblick) && Input.GetKeyDown(KeyCode.Space)) { RueckblickAbgebrochen = true; return; }
            if (stand == null || !Sichtbar(leiste) || Gesperrt) return;
            if (Input.GetKeyDown(KeyCode.C)) { ZeigeChronik(!chronikOffen); return; }
            if (Sichtbar(kampfkarte)) { KampfTasten(); return; }
            if (!darfHandeln) return;
            for (int i = 0; i < karten.Count; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) { KarteGeklickt(karten[i]); return; }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) BeendeZug();
            else if (Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.Backspace)) NimmZurueck();
        }

        /// <summary>Esc: schließt das Oberste, hebt sonst die Auswahl auf und öffnet zuletzt das Menü.</summary>
        void Zurueck()
        {
            if (Sichtbar(uebergabe) || Sichtbar(abwehr)) return;
            if (fenster != null) { Klang.Spiel(Ton.HoloZu, 0.6f); if (fensterZurueck != null) fensterZurueck(); else SchliesseFenster(); return; }
            if (Sichtbar(titel) || Sichtbar(ende)) return;
            if (Sichtbar(rueckblick)) { RueckblickAbgebrochen = true; return; }
            if (Sichtbar(kampfkarte)) { BrichKampfAb(); return; }
            if (Sichtbar(feldmenue)) { Zeige(feldmenue, false); return; }
            if (auswahl != null) { Auswahl(null); TatGewaehlt?.Invoke(null); return; }
            if (chronikOffen) { ZeigeChronik(false); return; }
            if (stand != null) OeffneMenue();
        }

        /// <summary>Alles schließen (Fenster, Menüs, Karten).</summary>
        public void Schliesse()
        {
            if (!Bereit()) return;
            SchliesseFenster();
            Zeige(feldkarte, false);
            Zeige(feldmenue, false);
            Zeige(kampfkarte, false);
            ZeigeChronik(false);
            Zeige(ende, false);
            Zeige(uebergabe, false);
            Zeige(abwehr, false);
            SchliesseTitel();
        }

        /// <summary>
        /// Klicks und Textfelder laufen über das alte Input: Ein EventSystem mit StandaloneInputModule leitet beides an die Anzeigen weiter.
        /// </summary>
        void SichereEingabe()
        {
            if (FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() != null) return;
            var go = new GameObject("Eingabe");
            go.AddComponent<UnityEngine.EventSystems.EventSystem>();
            go.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }
    }
}
