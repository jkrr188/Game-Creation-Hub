using System.Collections.Generic;
using Spiele.Inselreiche.Regeln;
using UnityEngine;
using UnityEngine.UIElements;

namespace Spiele.Inselreiche
{
    /// <summary>Feldmarken: kleine Schilder über den Feldern mit Rittern und Ruhm. Dazu die Hilfe im ersten Zug.</summary>
    public sealed partial class Oberflaeche
    {
        sealed class Marke
        {
            public VisualElement anker, truppe, bau, bauIcon;
            public Label anzahl, ruhm;
            public int inhalt = -1;
            public Vector2 ort;
            public float mass;
            public bool an;
        }

        VisualElement markenGrund, hilfe;
        readonly List<Marke> marken = new List<Marke>();
        readonly bool[] hilfeGezeigt = new bool[2];
        int hilfeTeam = -1;

        void BaueMarken() { markenGrund = Kasten(wurzel, "marken"); }

        Marke NeueMarke()
        {
            var m = new Marke { anker = Kasten(markenGrund, "marke aus") };
            m.anker.usageHints = UsageHints.DynamicTransform;
            VisualElement z = Kasten(m.anker, "markenzeile");
            m.truppe = Kasten(z, "markenschild");
            Bild(m.truppe, "IconRitter", "markenicon");
            m.anzahl = Text(m.truppe, "", "fett markenzahl");
            m.bau = Kasten(z, "markenschild markenbau");
            m.bauIcon = Bild(m.bau, "IconDorf", "markenicon markenbauicon");
            m.ruhm = Text(m.bau, "", "fett markenzahl markenruhm");
            marken.Add(m);
            return m;
        }

        /// <summary>
        /// Jedes Bild aufrufen, solange die Spielansicht an ist: Ritter (Teamfarbe) und Ruhm der Bauten am vorderen Rand jedes Felds. s = null blendet aus.
        /// </summary>
        public void Feldmarken(Spielstand s, Camera kamera)
        {
            if (!Bereit()) return;
            float w = wurzel.resolvedStyle.width, h = wurzel.resolvedStyle.height;
            bool zeigen = s != null && kamera != null && Brett.Da != null && w > 100f;
            Zeige(markenGrund, zeigen);
            if (!zeigen) return;

            Transform k = kamera.transform;
            Vector3 vor = k.forward, hoch = k.up, rechts = k.right;
            // Zum Betrachter hin, flach auf dem Tisch. Bei der Seekarte zeigt "nach vorn" fast senkrecht, dann zählt "oben" der Kamera.
            Vector3 her = new Vector3(-vor.x - hoch.x, 0f, -vor.z - hoch.z).normalized * 0.60f;
            for (int i = 0; i < s.felder.Count; i++)
            {
                Feld f = s.felder[i];
                int ruhm = f.besitzer < 0 ? 0 : (int)f.bau + f.wunder + (f.land == Landschaft.Drache ? Zahlen.RuhmBerg : 0);
                int inhalt = f.besitzer < 0 || (f.ritter == 0 && ruhm == 0) ? 0 : 1 + f.besitzer + 2 * f.ritter + 32 * ruhm + 512 * (int)f.bau + 2048 * Mathf.Min(1, f.wunder);
                while (marken.Count <= i) NeueMarke();
                Marke m = marken[i];
                if (inhalt != m.inhalt) Beschrifte(m, f, ruhm, inhalt);
                bool an = inhalt > 0;
                if (an)
                {
                    Vector3 ort = Brett.Da.Ort(i) + her;
                    ort.y = Mass.Land + 0.12f;
                    Vector3 p = kamera.WorldToViewportPoint(ort), q = kamera.WorldToViewportPoint(ort + rechts);
                    an = p.z > 0f && p.x > -0.05f && p.x < 1.05f && p.y > -0.05f && p.y < 1.05f;
                    if (an)
                    {
                        // Größe folgt der Feldbreite auf dem Schirm, aber gedämpft: fern noch lesbar, nah nicht klobig.
                        float mass = Mathf.Clamp(Mathf.Pow(Mathf.Abs(q.x - p.x) * w / 68f, 0.6f), 0.75f, 1.35f);
                        var o = new Vector2(p.x * w, (1f - p.y) * h);
                        if (Mathf.Abs(o.x - m.ort.x) + Mathf.Abs(o.y - m.ort.y) > 0.15f) { m.ort = o; m.anker.style.translate = new Translate(o.x, o.y, 0f); }
                        if (Mathf.Abs(mass - m.mass) > 0.004f) { m.mass = mass; m.anker.style.scale = new Scale(new Vector3(mass, mass, 1f)); }
                    }
                }
                if (an != m.an) { m.an = an; Zeige(m.anker, an); }
            }
            for (int i = s.felder.Count; i < marken.Count; i++) if (marken[i].an) { marken[i].an = false; Zeige(marken[i].anker, false); }
        }

        static void Beschrifte(Marke m, Feld f, int ruhm, int inhalt)
        {
            m.inhalt = inhalt;
            if (inhalt == 0) return;
            Klasse(m.anker, "rot", f.besitzer == 0);
            Klasse(m.anker, "blau", f.besitzer == 1);
            Zeige(m.truppe, f.ritter > 0);
            Zeige(m.bau, ruhm > 0);
            Klasse(m.bau, "allein", f.ritter == 0);
            m.anzahl.text = f.ritter.ToString();
            m.ruhm.text = ruhm.ToString();
            SetzeBild(m.bauIcon, f.wunder > 0 ? "IconWunder" : f.bau == Bauwerk.Burg ? "IconBurg" : f.bau == Bauwerk.Dorf ? "IconDorf" : "IconDrache");
        }

        // ---------- Hilfe im ersten Zug ----------

        /// <summary>Einmal je Partie und Team, im ersten eigenen Zug. Geht mit dem Knopf oder dem Zugende weg.</summary>
        void PruefeHilfe()
        {
            if (stand == null) return;
            int t = stand.amZug;
            if (hilfeTeam >= 0 && hilfeTeam != t) SchliesseHilfe();
            if (Selbst || stand.Dran.computer || stand.Dran.zuege != 1 || hilfeGezeigt[t] || !Sichtbar(leiste)) return;
            hilfeGezeigt[t] = true;
            hilfeTeam = t;
            hilfe = Kasten(leiste, "pergament hilfe kommt", true);
            Text(hilfe, "Euer erster Zug", "titel tinte hilfetitel");
            Text(hilfe, "Klickt ein Feld an oder wählt unten eine Tat. Leuchtende Felder sind möglich.", "text tinte umbruch hilfetext");
            Knopf(hilfe, "Alles klar", "messing klein", SchliesseHilfe);
            VisualElement h = hilfe;
            Spaeter(h, 60, () => h.RemoveFromClassList("kommt"));
        }

        void SchliesseHilfe()
        {
            hilfe?.RemoveFromHierarchy();
            hilfe = null;
            hilfeTeam = -1;
        }

        void NeuePartie()
        {
            SchliesseHilfe();
            hilfeGezeigt[0] = hilfeGezeigt[1] = false;
        }
    }
}
