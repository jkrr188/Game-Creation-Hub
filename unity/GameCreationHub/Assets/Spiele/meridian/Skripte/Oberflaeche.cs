using System;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Meridian
{
    /// <summary>
    /// Alle Anzeigen (UI Toolkit), gestaltet wie die Legende eines alten Schulatlas. Kennt den Spielstand nur zum Zeigen, ändert ihn nie, sondern meldet Wünsche als Ereignis.
    /// Einzige Ausnahme: <see cref="Geheimrunde"/> setzt geheimGesehen. Aufgeteilt in Oberflaeche*.cs: Bauteile, Feld (Spielansicht), Karten (Gebiet, Angriff, Menge),
    /// Marken, Fenster (Menü, Regeln, Chronik), Titel (Titel, Aufbau, Ende), Ablauf (Banner, Übergabe). Aussehen: Resources/MeridianUI/Meridian.uss.
    /// </summary>
    public sealed partial class Oberflaeche : MonoBehaviour
    {
        public static Oberflaeche Da { get; private set; }

        /// <summary>Setzt der Bauplan (OberflaecheBau). Fehlt es, legt Awake selbst eins an.</summary>
        public UIDocument dokument;

        public event Action<Partie> NeuesSpiel;
        public event Action Fortsetzen, ZumTitel, Beenden, Rueckgaengig, KarteUmschalten, ZeitrafferGewuenscht;
        /// <summary>Fertige Tat: Weiter, Angriff und Sturmangriff, Nachrücken, Verlegen, Karten ohne Ziel oder mit Spielerwahl.</summary>
        public event Action<Aktion> Gewollt;
        /// <summary>Karte, die noch ein Gebiet braucht (Nachschub, Sabotage, Verdunkelung). null = abgewählt.</summary>
        public event Action<Karte?> KarteGewaehlt;
        /// <summary>Beim Verstärken: Der nächste Klick auf ein Gebiet baut einen Bunker.</summary>
        public event Action<bool> BunkerModus;
        /// <summary>Klick auf Ziel, Chronik oder Weltlage: Globus dorthin drehen.</summary>
        public event Action<int> ZeigeGebiet;
        /// <summary>Angriffs- oder Mengenkarte mit Esc, Kreuz oder „Abbrechen“ geschlossen: Auswahl auf dem Globus aufheben.</summary>
        public event Action Abgebrochen;

        /// <summary>Liegt die Maus über einer Anzeige? Dann ignoriert der Globus Klicks.</summary>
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

        /// <summary>Titel, Fenster, Übergabe oder Siegerseite offen.</summary>
        public bool Gesperrt => fenster != null || Sichtbar(titel) || Sichtbar(uebergabe) || Sichtbar(ende);

        /// <summary>Automatische Probepartien: Übergabe, Geheimrunde und Mengenkarte bestätigen sich nach 0,3 s von selbst.</summary>
        public static bool Selbst;
        const float SelbstNach = 0.3f;

        /// <summary>Truppen je Klick beim Verstärken: 1, 5 oder 999 (alle).</summary>
        public int Schritt { get; private set; } = 1;

        VisualElement wurzel;
        Spielstand stand;
        Partie partie = new Partie();
        /// <summary>Bis dahin zählen Leertaste und Enter nicht, damit ein Tastendruck nicht zwei Schritte auslöst.</summary>
        float tastenAb;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Zuruecksetzen() { Da = null; Selbst = false; bilder.Clear(); }

        void Awake()
        {
            Da = this;
            LadeLautstaerke();
            SichereEingabe();
        }

        void OnDestroy() { if (Da == this) Da = null; }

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
                p.themeStyleSheet = Resources.Load<ThemeStyleSheet>("MeridianUI/Thema");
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
            wurzel = Kasten(grund, "meridian");
            BaueMarken();
            BaueFeld();
            BaueKarten();
            BaueChronik();
            BaueAblauf();
            BaueTitel();
            fensterGrund = Kasten(wurzel, "fenstergrund aus", true);
            hinweis = Text(wurzel, "", "hinweis aus");
            BaueBanner();
        }

        void Update()
        {
            if (wurzel == null) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { Zurueck(); return; }
            if (stand == null || !Sichtbar(feld) || Gesperrt) return;
            if (Input.GetKeyDown(KeyCode.M)) { KarteUmschalten?.Invoke(); return; }
            if (Input.GetKeyDown(KeyCode.C)) { Klang.Spiel(Ton.Papier); ZeigeChronik(!chronikOffen); return; }
            bool leer = Input.GetKeyDown(KeyCode.Space), enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if ((leer || enter) && Time.unscaledTime < tastenAb) return;
            if (Sichtbar(angriffskarte)) { AngriffTasten(leer, enter); return; }
            if (Sichtbar(mengenkarte)) { MengeTasten(leer || enter); return; }
            if (!darfHandeln) return;
            for (int i = 0; i < 3; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) { Klang.Spiel(Ton.Klick); SetzeSchritt(i); return; }
            if (leer || enter) GehWeiter();
            else if (Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.Backspace)) NimmZurueck();
        }

        /// <summary>Esc: schließt das Oberste, hebt sonst die Auswahl auf und öffnet zuletzt das Menü.</summary>
        void Zurueck()
        {
            if (Sichtbar(uebergabe)) return;
            if (fenster != null) { Klang.Spiel(Ton.Papier, 0.7f); if (fensterZurueck != null) fensterZurueck(); else SchliesseFenster(); return; }
            if (Sichtbar(titel)) { if (aufbauOffen) MaleTitel(); return; }
            if (Sichtbar(ende)) return;
            if (chronikOffen) { ZeigeChronik(false); return; }
            if (Sichtbar(angriffskarte) || (Sichtbar(mengenkarte) && !mengeNachruecken)) { BrichAb(); return; }
            if (kartenWahl != null) { WaehleKarte(null); return; }
            if (bunkerModus) { SetzeBunkerModus(false); return; }
            if (stand != null && Sichtbar(feld)) OeffneMenue();
        }

        /// <summary>Alles schließen (Fenster, Karten, Titel, Übergabe).</summary>
        public void Schliesse()
        {
            if (!Bereit()) return;
            SchliesseFenster();
            Zeige(gebietskarte, false);
            gebietGezeigt = -1;
            ZeigeTat(angriffskarte, false);
            ZeigeTat(mengenkarte, false);
            ZeigeChronik(false);
            Zeige(ende, false);
            Zeige(uebergabe, false);
            Zeige(kampfstand, false);
            Zeige(hinweis, false);
            SchliesseTitel();
        }

        /// <summary>Klicks und Textfelder laufen über das alte Input: Ein EventSystem mit StandaloneInputModule leitet beides an die Anzeigen weiter.</summary>
        void SichereEingabe()
        {
            if (FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() != null) return;
            var go = new GameObject("Eingabe");
            go.AddComponent<UnityEngine.EventSystems.EventSystem>();
            go.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }
    }
}
