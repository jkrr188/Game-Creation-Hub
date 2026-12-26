using System;
using System.Collections.Generic;
using Spiele.Meridian.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Meridian
{
    /// <summary>Kleine Bauteile, aus denen alle Anzeigen bestehen.</summary>
    public sealed partial class Oberflaeche
    {
        static readonly Dictionary<string, Texture2D> bilder = new Dictionary<string, Texture2D>();
        static readonly Color Tinte = Von(27, 41, 51), Matt = Von(75, 88, 96), Papier = Von(242, 234, 215), Ocker = Von(174, 108, 18), Siegel = Von(168, 50, 31), Nachtblau = Von(34, 48, 90);
        /// <summary>Zeichen der beiden Teams.</summary>
        static readonly string[] TeamIcon = { "Kompass", "Anker" }, TeamName = { "Team Kompass", "Team Anker" };
        static readonly string[] LageIcon = { "Ruhig", "Sturm", "Vulkan", "Aufschwung", "Finsternis" };
        static readonly string[] ZielIcon = { "Regionen", "Globus", "Blitz", "Hauptstadt", "Pole", "Kompass", "Bunker", "Mond", "Anker", "Truppe", "Vulkan", "Riese" };

        static Color Von(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        static Texture2D Tex(string name)
        {
            if (!bilder.TryGetValue(name, out Texture2D t) || t == null) bilder[name] = t = Resources.Load<Texture2D>("MeridianUI/" + name);
            return t;
        }

        static T Dazu<T>(VisualElement eltern, T v, string klassen, bool faengt = false) where T : VisualElement
        {
            foreach (string k in klassen.Split(' ')) if (k.Length > 0) v.AddToClassList(k);
            v.pickingMode = faengt ? PickingMode.Position : PickingMode.Ignore;
            eltern?.Add(v);
            return v;
        }

        /// <summary>Leerer Kasten. faengt = nimmt Mausklicks an, sonst gehen sie zum Globus durch.</summary>
        static VisualElement Kasten(VisualElement eltern, string klassen, bool faengt = false) => Dazu(eltern, new VisualElement(), klassen, faengt);
        static Label Text(VisualElement eltern, string text, string klassen) => Dazu(eltern, new Label(text), klassen);
        static string Versal(string s) => (s ?? "").ToUpperInvariant();

        static VisualElement Bild(VisualElement eltern, string name, string klassen, Color? farbe = null)
        {
            VisualElement v = Kasten(eltern, "bild " + klassen);
            SetzeBild(v, name, farbe);
            return v;
        }

        static void SetzeBild(VisualElement v, string name, Color? farbe = null)
        {
            v.style.backgroundImage = new StyleBackground(Tex(name));
            if (farbe != null) v.style.unityBackgroundImageTintColor = farbe.Value;
        }

        static Button Knopf(VisualElement eltern, string text, string klassen, Action klick, string icon = null, Ton ton = Ton.Klick)
        {
            var b = new Button(() => { Klang.Spiel(ton); klick?.Invoke(); });
            b.ClearClassList();
            b.focusable = false; // sonst löst die Leertaste den zuletzt geklickten Knopf noch einmal aus
            Dazu(eltern, b, "knopf " + klassen, true);
            if (icon != null) Bild(b, "Icon" + icon, "knopficon");
            if (text != null) Text(b, text, "knopftext");
            return b;
        }

        static void Zeige(VisualElement v, bool an) { if (v != null) v.EnableInClassList("aus", !an); }
        static bool Sichtbar(VisualElement v) => v != null && !v.ClassListContains("aus");
        static void Klasse(VisualElement v, string k, bool an) => v.EnableInClassList(k, an);
        static void Spaeter(VisualElement v, long ms, Action a) => v.schedule.Execute(a).StartingIn(ms);
        /// <summary>Text nur setzen, wenn er sich ändert: Jede Änderung baut die Schrift neu.</summary>
        static void Schreibe(Label l, string text) { if (l.text != text) l.text = text; }

        /// <summary>Klasse der Druckfarbe eines Spielers, -1 = frei.</summary>
        static string F(int spieler) => spieler < 0 ? "ffrei" : "f" + spieler;
        /// <summary>Färbt den Kasten in der Druckfarbe des Spielers. -1 = frei, -2 = keine Farbe.</summary>
        static void Faerbe(VisualElement v, int spieler)
        {
            for (int i = -1; i < 6; i++) v.EnableInClassList(F(i), i == spieler);
        }

        static string Wer(Spielstand s, int spieler) => spieler < 0 ? "Frei" : s.spieler[spieler].name;
        static string Truppen(int n) => n == 1 ? "1 Truppe" : n + " Truppen";
        static string Sterne(int n) => n == 1 ? "1 Stern" : n + " Sterne";
        static string Prozent(double x) => x > 0.995 && x < 1 ? "99 %" : x > 0 && x < 0.005 ? "1 %" : Mathf.RoundToInt((float)x * 100f) + " %";
        static string Komma(double x) => x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        /// <summary>Kartenrand mit Gradstrichen rings um ein großes Blatt (Bild „Bogen“).</summary>
        static VisualElement Bogen(VisualElement eltern, string klassen)
        {
            VisualElement b = Kasten(eltern, "bogen " + klassen, true);
            Kasten(b, "rand randoben");
            Kasten(b, "rand randunten");
            Kasten(b, "rand randlinks");
            Kasten(b, "rand randrechts");
            return Kasten(b, "bogeninhalt");
        }

        static void Kopfzeile(VisualElement f, string text, Action zu)
        {
            VisualElement k = Kasten(f, "zeile zwischen fensterkopf");
            Text(k, Versal(text), "titel fenstertitel");
            if (zu != null) Knopf(k, null, "nackt", zu, "Kreuz");
        }

        /// <summary>Knöpfe nebeneinander, einer ist gewählt.</summary>
        static void Wahl(VisualElement eltern, string klassen, string[] namen, Func<int> ist, Action<int> setze)
        {
            VisualElement z = Kasten(eltern, "zeile wahl " + klassen);
            var k = new VisualElement[namen.Length];
            void Male() { int n = ist(); for (int i = 0; i < k.Length; i++) Klasse(k[i], "an", i == n); }
            for (int i = 0; i < namen.Length; i++)
            {
                int n = i;
                k[i] = Kasten(z, "wahlfeld" + (i == 0 ? " erstes" : ""), true);
                Text(k[i], namen[i], "fett wahltext");
                k[i].RegisterCallback<ClickEvent>(e => { Klang.Spiel(Ton.Klick); setze(n); Male(); });
            }
            Male();
        }

        static VisualElement Schalter(VisualElement eltern, string name, string dazu, Func<bool> ist, Action<bool> setze)
        {
            VisualElement z = Kasten(eltern, "zeile schalter", true);
            VisualElement s = Kasten(z, "schalterbahn");
            Kasten(s, "schalterknauf");
            VisualElement t = Kasten(z, "spalte dehn");
            Text(t, name, "fett schaltername");
            if (dazu != null) Text(t, dazu, "text matt umbruch schaltertext");
            bool an = ist();
            Klasse(z, "an", an);
            z.RegisterCallback<ClickEvent>(e => { an = !an; Klang.Spiel(Ton.Klick); Klasse(z, "an", an); setze(an); });
            return z;
        }

        /// <summary>Regler als Messlatte: ziehen, klicken oder − und +.</summary>
        sealed class Regler
        {
            public int wert, min, max;
            readonly VisualElement bahn, voll, zeiger;
            readonly Action<int> neu;

            public Regler(VisualElement eltern, int min, int max, int wert, Action<int> neu)
            {
                this.min = min; this.max = Mathf.Max(min, max); this.wert = Mathf.Clamp(wert, min, this.max); this.neu = neu;
                VisualElement z = Kasten(eltern, "zeile regler");
                Knopf(z, "−", "rund", () => Setze(this.wert - 1));
                bahn = Kasten(z, "reglerbahn dehn", true);
                VisualElement s = Kasten(bahn, "reglerstrich");
                voll = Kasten(s, "reglervoll");
                Bild(bahn, "Skala", "reglerskala", Tinte);
                VisualElement weg = Kasten(bahn, "reglerweg");
                zeiger = Bild(weg, "Zeiger", "reglerzeiger", Siegel);
                Knopf(z, "+", "rund", () => Setze(this.wert + 1));
                bahn.RegisterCallback<PointerDownEvent>(e => { bahn.CapturePointer(e.pointerId); Aus(e.localPosition.x); });
                bahn.RegisterCallback<PointerMoveEvent>(e => { if (bahn.HasPointerCapture(e.pointerId)) Aus(e.localPosition.x); });
                bahn.RegisterCallback<PointerUpEvent>(e => { if (bahn.HasPointerCapture(e.pointerId)) { bahn.ReleasePointer(e.pointerId); Klang.Spiel(Ton.Klick, 0.7f); } });
                Male();
            }

            void Aus(float x)
            {
                float b = bahn.resolvedStyle.width;
                if (b > 20f) Setze(min + Mathf.RoundToInt(Mathf.Clamp01((x - 10f) / (b - 20f)) * (max - min)));
            }

            public void Setze(int n)
            {
                n = Mathf.Clamp(n, min, max);
                if (n == wert) return;
                wert = n;
                Male();
                neu?.Invoke(n);
            }

            void Male()
            {
                float a = max > min ? (wert - min) / (float)(max - min) * 100f : 100f;
                voll.style.width = Length.Percent(a);
                zeiger.style.left = Length.Percent(a);
            }
        }

        /// <summary>Bildschirmpunkt (Input.mousePosition, Ursprung unten links) in Anzeigen-Einheiten.</summary>
        Vector2 Punkt(Vector2 bildschirm) => RuntimePanelUtils.ScreenToPanel(wurzel.panel, new Vector2(bildschirm.x, Screen.height - bildschirm.y));

        /// <summary>Legt eine Karte neben den Punkt und hält sie im Bild, frei von den Leisten oben und unten.</summary>
        void LegeAn(VisualElement v, Vector2 bildschirm, float breite, float hoehe)
        {
            Vector2 p = Punkt(bildschirm);
            float w = wurzel.resolvedStyle.width, h = wurzel.resolvedStyle.height;
            if (!(w > 100f)) { w = 1920f; h = 1080f; }
            if (v.resolvedStyle.width > 50f) { breite = v.resolvedStyle.width; hoehe = v.resolvedStyle.height; }
            float x = p.x + 40f + breite > w - 8f ? p.x - 40f - breite : p.x + 40f;
            v.style.left = Mathf.Clamp(x, 8f, Mathf.Max(8f, w - breite - 8f));
            v.style.top = Mathf.Clamp(p.y - hoehe * 0.3f, 96f, Mathf.Max(96f, h - 104f - hoehe));
        }
    }
}
