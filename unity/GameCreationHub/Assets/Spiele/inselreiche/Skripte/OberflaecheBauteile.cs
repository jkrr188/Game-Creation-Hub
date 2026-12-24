using System;
using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Inselreiche
{
    /// <summary>Kleine Bauteile, aus denen alle Anzeigen bestehen.</summary>
    public sealed partial class Oberflaeche
    {
        static readonly Dictionary<string, Texture2D> bilder = new Dictionary<string, Texture2D>();
        static readonly Color[] WarenFarbe = { new Color(0.87f, 0.60f, 0.36f), new Color(0.76f, 0.81f, 0.86f), new Color(0.80f, 0.85f, 0.38f), new Color(1f, 0.76f, 0.26f) };
        static readonly Color[] WetterFarbe = { new Color(1f, 0.80f, 0.34f), new Color(0.52f, 0.74f, 0.95f), new Color(0.82f, 0.94f, 1f), new Color(0.86f, 0.76f, 1f), new Color(0.62f, 0.80f, 0.78f), new Color(0.80f, 0.80f, 0.78f) };
        static readonly string[] WetterIcon = { "Sonne", "Regen", "Frost", "Sterne", "Sturm", "Nebel" };
        static readonly Color Tinte = new Color(0.24f, 0.14f, 0.06f), Messingtext = new Color(0.94f, 0.81f, 0.54f), Rot = new Color(1f, 0.45f, 0.36f);

        static Texture2D Tex(string name)
        {
            if (!bilder.TryGetValue(name, out Texture2D t) || t == null) bilder[name] = t = Resources.Load<Texture2D>("InselUI/" + name);
            return t;
        }

        static T Dazu<T>(VisualElement eltern, T v, string klassen, bool faengt = false) where T : VisualElement
        {
            foreach (string k in klassen.Split(' ')) if (k.Length > 0) v.AddToClassList(k);
            v.pickingMode = faengt ? PickingMode.Position : PickingMode.Ignore;
            eltern?.Add(v);
            return v;
        }

        /// <summary>Leerer Kasten. faengt = nimmt Mausklicks an, sonst gehen sie zum Brett durch.</summary>
        static VisualElement Kasten(VisualElement eltern, string klassen, bool faengt = false) => Dazu(eltern, new VisualElement(), klassen, faengt);
        static Label Text(VisualElement eltern, string text, string klassen) => Dazu(eltern, new Label(text), klassen);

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
        static string WareIcon(int w) => "Icon" + (Ware)w;
        static Color TeamHell(int t) => Color.Lerp(Mass.TeamLicht[t], Color.white, 0.30f);
        static string TatIcon(Tat t)
        {
            switch (t)
            {
                case Tat.Erschliessen: return "Feld";
                case Tat.Tausch: return "Markt";
                case Tat.Wetterzauber: return "Zauber";
                case Tat.Drachenhorn: return "Horn";
                case Tat.Angriff: return "Schwert";
                case Tat.Ziehen: return "Fahne";
                default: return t.ToString();
            }
        }

        /// <summary>Kosten als kleine Zeichen mit Zahl. Fehlt etwas, ist die Zahl rot. haben = null: ohne Vergleich.</summary>
        static void Kosten(VisualElement kasten, int[] kosten, int[] haben)
        {
            kasten.Clear();
            for (int i = 0; i < 4; i++)
            {
                if (kosten[i] <= 0) continue;
                VisualElement k = Kasten(kasten, "kosten");
                Bild(k, WareIcon(i), "kostenicon", WarenFarbe[i]);
                Label l = Text(k, kosten[i].ToString(), "kostenzahl");
                if (haben != null && haben[i] < kosten[i]) l.AddToClassList("fehlt");
            }
        }

        static string Fehlt(int[] kosten, int[] haben)
        {
            string s = "";
            for (int i = 0; i < 4; i++)
                if (haben[i] < kosten[i]) s += (s.Length > 0 ? ", " : "") + (kosten[i] - haben[i]) + " " + Worte.Name((Ware)i);
            return s;
        }

        /// <summary>Bildschirmpunkt (Input.mousePosition, Ursprung unten links) in Anzeigen-Einheiten.</summary>
        Vector2 Punkt(Vector2 bildschirm) => RuntimePanelUtils.ScreenToPanel(wurzel.panel, new Vector2(bildschirm.x, Screen.height - bildschirm.y));

        /// <summary>Legt eine Karte neben den Punkt und hält sie im Bild, frei von der Leiste unten.</summary>
        void LegeAn(VisualElement v, Vector2 bildschirm, float breite, float hoehe)
        {
            Vector2 p = Punkt(bildschirm);
            float w = wurzel.resolvedStyle.width, h = wurzel.resolvedStyle.height;
            if (!(w > 100f)) { w = 1920f; h = 1080f; }
            if (v.resolvedStyle.width > 50f) { breite = v.resolvedStyle.width; hoehe = v.resolvedStyle.height; }
            float x = p.x + 34f + breite > w - 12f ? p.x - 34f - breite : p.x + 34f;
            v.style.left = Mathf.Clamp(x, 12f, Mathf.Max(12f, w - breite - 12f));
            v.style.top = Mathf.Clamp(p.y - hoehe * 0.35f, 12f, Mathf.Max(12f, h - 214f - hoehe));
        }

        static int Zahl(int[] a) { int n = 0; foreach (int x in a) n += x; return n; }
        static string Prozent(float x) => Mathf.RoundToInt(x * 100f) + " %";
        static string Komma(float x) => x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
    }
}
