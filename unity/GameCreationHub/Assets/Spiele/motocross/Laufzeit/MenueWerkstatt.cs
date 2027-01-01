using System;
using System.Collections.Generic;
using Kampf;
using UnityEngine;

namespace Mx
{
    /// Wohin die Kamera in der Werkstatt schaut (Kameramann.Garage)
    public enum Blick { Bike, Motor, Auspuff, Kette, Fahrwerk, Reifen, Bremse, Lenker, Schutz, Fahrer }

    /// Die Werkstatt: Bike, Tuning, Outfit. Was unter Maus oder Tasten liegt, ist sofort am Bike zu sehen, Enter baut es ein.
    /// Links liegt die Tafel, rechts steht das Bike. Was eingebaut ist, steht im Spielstand
    public partial class Menue
    {
        public enum Reiter { Bike, Tuning, Outfit }
        static readonly string[] REITER = { "Bike", "Tuning", "Outfit" };
        static readonly string[] ENTER = { "nehmen", "einbauen", "anziehen" };
        static readonly string[] BALKEN = { "Durchzug", "Spitze", "Wendigkeit", "Beherrschbar", "Gelände" };
        static readonly Color GRUEN = new(.42f, .83f, .48f), WENIGER = new(.97f, .42f, .34f);
        /// Tafel: Breite, linke und rechte Kante des Inhalts · so lange ruht die Auswahl, bis Kamera und Bike folgen (Sekunden)
        const float TAFEL = 900, L = X - 24, R = 870, RUHE = .12f;

        // ---------- Was Motocross.cs wissen muss ----------
        public Reiter reiter;
        /// Etwas wurde eingebaut · anderes Outfit angezogen
        public Action Eingebaut;
        public Action<Outfit> NimmOutfit;
        /// So sieht das Bike gerade aus, auch wenn das Teil nur angesehen wird
        public Aufbau Gezeigt => reiter == Reiter.Tuning && zeigt != null ? zeigt : stand.AufbauVon(vorschau);
        public Outfit GezeigtesOutfit => reiter == Reiter.Outfit && outfit != null ? outfit : Outfits.Finde(stand.outfit);
        public Blick Blickt => reiter switch { Reiter.Outfit => Blick.Fahrer, Reiter.Tuning => blick, _ => Blick.Bike };
        /// Mit der Maus gezogen, in Grad. Wer es liest, setzt es auf 0
        public float gezogen;
        /// Mitte des freien Platzes neben der Tafel, als Anteil der Bildbreite, und seine Breite
        public static float FreiMitte => (TAFEL + Zeichner.B) / 2 / Zeichner.B;
        public static float FreiBreite => 1 - TAFEL / Zeichner.B;

        Aufbau zeigt, will;
        Outfit outfit, willOutfit;
        Blick blick, willBlick;
        string willName = "";
        float ruht;
        /// Gewählte Zeile der Teile: Rechts vom letzten und links vom ersten Teil geht es nicht in eine andere Zeile
        bool zeileLinks, zeileRechts;
        bool zieht;
        float zugX;
        readonly float[] balkenVor = new float[5], balkenNach = new float[5];

        /// da = false: Die Werkstatt ist zu, es wird nur vergessen, was man zuletzt angesehen hat
        void OeffneReiter(Reiter r, bool da = true)
        {
            reiter = r;
            zeigt = will = null;
            outfit = willOutfit = null;
            blick = willBlick = Blick.Bike;
            willName = "";
            ruht = 0;
            zeileLinks = zeileRechts = false;
            vorschau = bike;
            if (!da) return;
            frisch = true;
            vorwahlX = 0;
            vorwahl = r switch { Reiter.Bike => Array.IndexOf(Bikes.Alle, bike), Reiter.Outfit => OutfitNr / 2, _ => 0 };
            if (r == Reiter.Outfit) vorwahlX = OutfitNr % 2;
            if (r == Reiter.Tuning) VorwahlTuning();
            Bedienung.Leere();
        }
        int OutfitNr => Array.IndexOf(Outfits.Alle, Outfits.Finde(stand.outfit));
        /// Auf dem eingebauten Paket anfangen, bei eigenem Aufbau auf dem eingebauten Motor: So ändert das bloße Öffnen nichts am Bild
        void VorwahlTuning()
        {
            var a = stand.AufbauVon(bike);
            int p = Array.IndexOf(Tuning.Pakete, a.Paket());
            vorwahl = p < 0 ? (Tuning.Pakete.Length + 2) / 3 : p / 3;
            vorwahlX = p < 0 ? Array.IndexOf(Tuning.Fuer(Steck.Motor, bike), a.Hol(Steck.Motor)) : p % 3;
        }
        /// Nächster oder voriger Reiter
        public void Blaettere(int d)
        {
            if (seite == Seite.Garage && d != 0) OeffneReiter((Reiter)(((int)reiter + d + REITER.Length) % REITER.Length));
        }

        // ---------- Die Seite ----------
        void Garage(float dt)
        {
            Grund(TAFEL);
            Zeichen.Schrift(X - 4, 86, "Werkstatt", 72, Zeichen.PAPIER.Mit(auf));
            Zeichen.Schrift(R, 70, bike.name, 30, Zeichen.PAPIER.Mit(auf), Rand.Rechts);
            Zeichner.Text(R, 104, reiter == Reiter.Outfit ? Outfits.Finde(stand.outfit).name : AufbauName(bike), 23, Zeichen.Matt.Mit(auf), Schnitt.Normal, Rand.Rechts);
            ruht += dt;
            switch (reiter)
            {
                case Reiter.Bike: BikeSeite(dt); break;
                case Reiter.Tuning: TuningSeite(dt); break;
                default: OutfitSeite(); break;
            }
            if (Reiterleiste() is { } neu) { OeffneReiter(neu); return; }
            if (Punkt(X, 966, "Zurück", 220, 36, "")) { Oeffne(garageVon); return; }
            Tastenzeile($"[Enter|A] {ENTER[(int)reiter]} [Q|LB][E|RB] Reiter [Esc|B] zurück [Maus|RS] drehen");
            Ziehen();
        }
        /// „Tempo“, „Serie“ oder „Eigener Aufbau“
        string AufbauName(Bike b) => stand.AufbauVon(b).Paket()?.name ?? "Eigener Aufbau";

        Reiter? Reiterleiste()
        {
            Reiter? neu = null;
            float x = L;
            for (int i = 0; i < REITER.Length; i++) if (Reiterschild(ref x, REITER[i], (int)reiter == i, out _)) neu = (Reiter)i;
            return neu;
        }
        /// Maus neben der Tafel gedrückt halten und ziehen dreht die Ansicht
        void Ziehen()
        {
            var e = Event.current;
            float x = Bedienung.Zeiger.x / Zeichner.S;
            if (e.type == EventType.MouseDown && e.button == 0) { zieht = x > TAFEL; zugX = x; }
            else if (e.type == EventType.MouseUp) zieht = false;
            else if (e.type == EventType.MouseDrag && zieht) { gezogen += (x - zugX) * .28f; zugX = x; }
        }
        /// Nebensache: auf Dunkel etwas zurückgenommen, auf Hell voll, weil dunkle Schrift durchscheinend sofort grau wird
        static Color Zart(Color c, bool aufHell) => aufHell ? c : c.Mit(.82f);
        /// Haken vor dem, was eingebaut ist
        static void Haken(float x, float y, float g, Color c) => Zeichner.Form("haken", new Rect(x - g / 2, y - g / 2, g, g), c);

        // ---------- Reiter Bike ----------
        /// Texturen/Resources/werkstatt_<bike>.png und outfit_<id>.png, gebaut von unity/werkzeuge/werkstatt-bilder.py und outfit-bilder.py
        static readonly Dictionary<string, Texture2D> kartenbilder = new();
        static Texture2D Kartenbild(string name)
        {
            if (!kartenbilder.TryGetValue(name, out var t) || !t) kartenbilder[name] = t = Resources.Load<Texture2D>(name);
            return t;
        }
        void BikeSeite(float dt)
        {
            const float HOCH = 102, BILD = 2 * HOCH;
            float y = 216;
            Bike nimm = null;
            foreach (var x in Bikes.Alle)
            {
                var r = new Rect(L, y, R - L, HOCH);
                bool los = Bedienung.Knopf(r, out bool hell), dein = x == bike;
                if (hell) vorschau = x;
                Feldgrund(r, hell, dein);
                var schrift = (hell ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
                // Das Bild steht immer auf demselben Grund: Auf Gelb ginge die Wespe unter, auf Schwarz der Volt
                Zeichen.Schild(new Rect(r.x + 10, r.y + 4, BILD - 8, HOCH - 8), GRUND.Mit(auf));
                Zeichen.Aufnahme(new Rect(r.x + 8, r.y + 4, BILD - 8, HOCH - 8), Kartenbild("werkstatt_" + x.id), auf);
                float tx = r.x + BILD + 28;
                Zeichen.Schrift(tx, r.center.y - 17, x.name, 36, schrift);
                Zeichner.Text(tx, r.center.y + 22, x.art, 22, Zart(schrift, hell));
                Zeichner.Text(r.xMax - 24, r.center.y + (dein || x.Standard ? 22 : 0), AufbauName(x), 22, Zart(schrift, hell), Schnitt.Normal, Rand.Rechts);
                if (dein)
                {
                    float w = Zeichner.Breite("Dein Bike", 24, Schnitt.Halbfett);
                    Zeichner.Text(r.xMax - 24, r.center.y - 16, "Dein Bike", 24, schrift, Schnitt.Halbfett, Rand.Rechts);
                    Haken(r.xMax - 24 - w - 22, r.center.y - 16, 22, schrift);
                }
                else if (x.Standard) Zeichner.Text(r.xMax - 24, r.center.y - 22, "Empfohlen", 24, hell ? schrift : Zeichen.GELB.Mit(auf), Schnitt.Halbfett, Rand.Rechts);
                if (los) nimm = x;
                y += HOCH + 6;
            }
            y += 26;
            Zeichen.Schrift(X, y, vorschau.name, 30, Zeichen.PAPIER.Mit(auf));
            Zeichner.Absatz(X, y + 26, TEXT, vorschau.text, 22, Zeichen.PAPIER.Mit(.88f * auf));
            Vergleich(WERTE, y, stand.AufbauVon(vorschau), vorschau == bike ? null : stand.AufbauVon(bike), "Gegenüber deinem Bike", dt);
            if (nimm != null && nimm != bike) NimmBike(nimm);
        }

        // ---------- Reiter Tuning ----------
        void TuningSeite(float dt)
        {
            var hat = stand.AufbauVon(bike);
            var paketHat = hat.Paket();
            Paket paket = null;
            Teil teil = null;
            bool bauEin = false;
            int tauscht = 0;
            string name = "";
            var ziel = Blick.Bike;
            bool erstes = false, letztes = false;

            // Pakete, groß und zuerst
            const float LUECKE = 8;
            float y = 214, w = (R - L - 2 * LUECKE) / 3;
            for (int i = 0; i < Tuning.Pakete.Length; i++)
            {
                var p = Tuning.Pakete[i];
                var r = new Rect(L + i % 3 * (w + LUECKE), y + i / 3 * (62 + LUECKE), w, 62);
                bool los = Bedienung.Knopf(r, out bool hell), an = p == paketHat;
                Feldgrund(r, hell, an);
                var schrift = (hell ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
                Zeichen.Schrift(r.x + 24, r.center.y, p.name, 30, schrift, Rand.Links, false, w - 80);
                if (an) Haken(r.xMax - 32, r.center.y, 26, schrift);
                if (hell) { paket = p; name = p.id; }
                bauEin |= los;
                if (los) paket = p;
            }

            // Acht Steckplätze, je Zeile ihre Teile
            y += 2 * (62 + LUECKE) + 8;
            const float ZEILE = 46, TEILE = 250;
            float tw = (R - TEILE - 3 * LUECKE) / 4;
            foreach (Steck s in Plaetze)
            {
                var alle = Fuer(s);
                float m = y + ZEILE / 2;
                bool dieseZeile = false;
                for (int i = 0; i < alle.Length && alle.Length > 1; i++)
                {
                    var t = alle[i];
                    var r = new Rect(TEILE + i * (tw + LUECKE), y + 3, tw, ZEILE - 6);
                    bool los = Bedienung.Knopf(r, out bool hell), an = hat.Hol(s) == t;
                    Feldgrund(r, hell, an);
                    // Das Paket unter der Auswahl würde dieses Teil einbauen
                    if (paket != null && !an && Tuning.Finde(s, paket.teile[(int)s]) == t) { Rahmenschild(r, Zeichen.GELB); tauscht++; }
                    var schrift = (hell ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
                    Zeichner.Text(r.x + 13, r.center.y, t.name, 18, schrift, an ? Schnitt.Fett : Schnitt.Halbfett, Rand.Links, false, tw - (an ? 34 : 20));
                    if (an) Haken(r.xMax - 13, r.y + 11, 13, schrift);
                    if (hell || los) { teil = t; name = s + t.id; ziel = BlickAuf(s); }
                    if (hell) { dieseZeile = true; erstes = i == 0; letztes = i == alle.Length - 1; }
                    bauEin |= los;
                }
                if (alle.Length <= 1) Zeichner.Text(TEILE + 14, m, "Ein Elektromotor braucht keinen", 21, Zeichen.PAPIER.Mit(.62f * auf));
                Zeichner.Text(X, m, Tuning.STECK[(int)s], 22, (dieseZeile ? Zeichen.GELB : Zeichen.PAPIER).Mit(auf), Schnitt.Halbfett, Rand.Links, false, TEILE - X - 8);
                y += ZEILE;
            }

            if (Event.current.type == EventType.Repaint)
            {
                zeileLinks = erstes;
                zeileRechts = letztes;
            }
            if (name != willName) Will(name, hat, paket, teil, ziel);
            if (ruht > RUHE) { zeigt = will; blick = willBlick; }
            Einzelheiten(y + 10, hat, paketHat, paket, teil, tauscht, dt);
            if (!bauEin) return;
            if (teil != null) hat.Setze(teil); else hat.Nimm(paket);
            zeigt = will = null;
            blick = ziel;
            willName = "";
            Eingebaut();
        }
        static readonly Steck[] Plaetze = (Steck[])Enum.GetValues(typeof(Steck));
        /// Teile je Steckplatz für das gewählte Bike. Gemerkt, weil die Seite jedes Bild fragt
        readonly Dictionary<Steck, Teil[]> passend = new();
        Bike passendFuer;
        Teil[] Fuer(Steck s)
        {
            if (passendFuer != bike) { passendFuer = bike; passend.Clear(); }
            return passend.TryGetValue(s, out var t) ? t : passend[s] = Tuning.Fuer(s, bike);
        }
        /// Anderes Feld gewählt: So sähe das Bike damit aus
        void Will(string name, Aufbau hat, Paket paket, Teil teil, Blick ziel)
        {
            willName = name;
            ruht = 0;
            will = null;
            // Ist nichts gewählt (Maus daneben), bleibt die Kamera, wo sie ist
            willBlick = name == "" ? blick : ziel;
            if (paket == null && teil == null) return;
            will = hat.Kopie();
            if (teil != null) will.Setze(teil); else will.Nimm(paket);
        }
        static Blick BlickAuf(Steck s) => s switch
        {
            Steck.Motor => Blick.Motor,
            Steck.Auspuff => Blick.Auspuff,
            Steck.Uebersetzung => Blick.Kette,
            Steck.Fahrwerk => Blick.Fahrwerk,
            Steck.Reifen => Blick.Reifen,
            Steck.Bremsen => Blick.Bremse,
            Steck.Lenker => Blick.Lenker,
            _ => Blick.Schutz,
        };
        /// Nur die Auswahl ist gelb gefüllt. Was eingebaut ist, hat einen hellen Rahmen und einen Haken
        void Feldgrund(Rect r, bool hell, bool an)
        {
            if (hell) Zeichen.Schild(r, Zeichen.GELB.Mit(auf));
            else if (an) Rahmenschild(r, Zeichen.PAPIER);
            else Zeichen.Schild(r, Zeichen.PAPIER.Mit(.09f * auf));
        }
        static readonly Color GRUND = new(.27f, .26f, .25f);
        void Rahmenschild(Rect r, Color rand)
        {
            Zeichen.Schild(r, rand.Mit(auf));
            Zeichen.Schild(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), GRUND.Mit(auf));
        }

        /// Unten: was das Teil oder Paket ist und was es ändert
        void Einzelheiten(float y, Aufbau hat, Paket paketHat, Paket paket, Teil teil, int tauscht, float dt)
        {
            const float BREIT = TEXT;
            Zeichen.Flaeche(new Rect(L, y, R - L, 1), Zeichen.PAPIER.Mit(.22f * auf), false);
            y += 28;
            string name = teil != null ? Tuning.STECK[(int)teil.steck] + ": " + teil.name : paket != null ? "Paket " + paket.name : paketHat != null ? "Paket " + paketHat.name : "Eigener Aufbau";
            string text = teil?.text ?? (paket ?? paketHat)?.text ?? "Selbst zusammengestellt. Ein Paket ersetzt alle Teile auf einmal.";
            Zeichen.Schrift(X, y, name, 28, Zeichen.PAPIER.Mit(auf), Rand.Links, false, BREIT);
            float z = y + 26 + Zeichner.Absatz(X, y + 24, BREIT, text, 22, Zeichen.PAPIER.Mit(.88f * auf)) + 16;
            if (teil != null && teil.plus != "")
            {
                Zeichner.Text(X, z, "+", 26, GRUEN.Mit(auf), Schnitt.Fett);
                Zeichner.Text(X + 24, z, teil.plus, 21, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett, Rand.Links, false, BREIT - 24);
                Zeichner.Text(X, z + 30, "–", 26, WENIGER.Mit(auf), Schnitt.Fett);
                Zeichner.Text(X + 24, z + 30, teil.minus, 21, Zeichen.PAPIER.Mit(auf), Schnitt.Halbfett, Rand.Links, false, BREIT - 24);
            }
            else if (tauscht > 0) Zeichner.Text(X, z, tauscht == 1 ? "Tauscht ein Teil, gelb umrandet" : $"Tauscht {tauscht} Teile, gelb umrandet", 21, Zeichen.GELB.Mit(auf), Schnitt.Halbfett);
            bool neu = will != null && Array.Exists(Plaetze, s => will.Hol(s) != hat.Hol(s));
            Vergleich(WERTE, y, will ?? hat, neu ? hat : null, "Gegenüber jetzt", dt);
        }
        /// Unten: Breite des Texts links, linke Kante der Balken rechts
        const float TEXT = 380, WERTE = 520;
        /// Fünf Balken mit Unterschied. vorher = null: Es gibt nichts Neues zu vergleichen, dann zeigen sie, was der Aufbau gegenüber Serie bringt
        void Vergleich(float x, float y, Aufbau nachher, Aufbau vorher, string womit, float dt)
        {
            if (vorher == null) womit = nachher.Serie ? "Werte in Serie" : "Gegenüber Serie";
            Zeichner.Text(x, y, womit, 21, Zeichen.PAPIER.Mit(.70f * auf));
            Balkenblock(x, y + 34, (vorher ?? new Aufbau(nachher.bike)).Balken(), nachher.Balken(), dt);
        }
        /// Bisher in Papier, was dazukommt grün, was verloren geht rot, daneben die Differenz in Punkten
        void Balkenblock(float x, float y, float[] vorher, float[] nachher, float dt)
        {
            const float ZEILE = 30, BAHN = 134, BREIT = 154, HOCH = 12;
            float nah = dt > 0 ? 1 - Mathf.Exp(-dt * 14) : 0;
            for (int i = 0; i < BALKEN.Length; i++)
            {
                float m = y + i * ZEILE;
                balkenVor[i] += (vorher[i] - balkenVor[i]) * nah;
                balkenNach[i] += (nachher[i] - balkenNach[i]) * nah;
                float a = balkenVor[i], b = balkenNach[i], klein = Mathf.Min(a, b), gross = Mathf.Max(a, b);
                Zeichner.Text(x, m, BALKEN[i], 21, Zeichen.PAPIER.Mit(.88f * auf));
                var r = new Rect(x + BAHN, m - HOCH / 2, BREIT, HOCH);
                Zeichen.Flaeche(r, Zeichen.PAPIER.Mit(.16f * auf), false);
                Zeichen.Flaeche(new Rect(r.x, r.y, r.width * klein, HOCH), Zeichen.PAPIER.Mit(auf), false);
                int punkte = Mathf.RoundToInt(nachher[i] * 100) - Mathf.RoundToInt(vorher[i] * 100);
                if (punkte == 0) continue;
                var farbe = punkte > 0 ? GRUEN : WENIGER;
                Zeichen.Flaeche(new Rect(r.x + r.width * klein, r.y, r.width * (gross - klein), HOCH), farbe.Mit(auf), false);
                Zeichner.Text(R, m, (punkte > 0 ? "+" : "–") + Mathf.Abs(punkte), 22, farbe.Mit(auf), Schnitt.Fett, Rand.Rechts);
            }
        }

        // ---------- Reiter Outfit ----------
        /// Das Werksoutfit trägt die Farben des Bikes, davon gibt es für jedes ein Bild
        string Bildname(Outfit o) => o.trikot.haupt == null ? $"outfit_{o.id}_{bike.id}" : "outfit_" + o.id;
        void OutfitSeite()
        {
            const float LUECKE = 10, HOCH = 150;
            float w = (R - L - LUECKE) / 2;
            Outfit nimm = null, hellt = null;
            var hat = Outfits.Finde(stand.outfit);
            for (int i = 0; i < Outfits.Alle.Length; i++)
            {
                var o = Outfits.Alle[i];
                var r = new Rect(L + i % 2 * (w + LUECKE), 216 + i / 2 * (HOCH + LUECKE), w, HOCH);
                bool los = Bedienung.Knopf(r, out bool hell), an = o == hat;
                if (hell) hellt = o;
                Feldgrund(r, hell, an);
                var schrift = (hell ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
                // Schultern und Helm. Das Bild ist so schräg beschnitten wie sein Schild
                var bild = new Rect(r.x - 6, r.y + 5, HOCH - 10, HOCH - 10);
                Zeichen.Schild(new Rect(bild.x + bild.width * .08f, bild.y, bild.width * .84f, bild.height), GRUND.Mit(auf));
                Zeichen.Aufnahme(bild, Kartenbild(Bildname(o)), auf);
                float tx = bild.xMax + 4, breit = r.xMax - 22 - tx;
                Zeichen.Schrift(tx + 4, r.y + 32, o.name, 27, schrift, Rand.Links, false, breit - (an ? 30 : 0));
                Zeichner.Absatz(tx, r.y + 52, breit, o.text, 20, Zart(schrift, hell));
                if (an) Haken(r.xMax - 26, r.y + 30, 22, schrift);
                if (los) nimm = o;
            }
            string id = hellt?.id ?? "";
            if (id != willName) { willName = id; ruht = 0; willOutfit = hellt; }
            if (ruht > RUHE) outfit = willOutfit;
            if (nimm == null) return;
            outfit = willOutfit = nimm;
            NimmOutfit(nimm);
        }
    }
}
