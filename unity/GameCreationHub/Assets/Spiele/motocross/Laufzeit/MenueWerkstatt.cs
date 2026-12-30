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
        static readonly string[] HINWEIS = { "Enter oder A nimmt das Bike, Esc oder B zurück", "Enter oder A baut ein, Esc oder B zurück", "Enter oder A zieht es an, Esc oder B zurück" };
        static readonly string[] BALKEN = { "Durchzug", "Spitze", "Wendigkeit", "Beherrschbar", "Gelände" };
        static readonly Color GRUEN = new(.16f, .62f, .22f), WENIGER = new(.90f, .16f, .11f);
        /// Tafel: Breite, linke und rechte Kante des Inhalts · so lange ruht die Auswahl, bis Kamera und Bike folgen (Sekunden)
        const float TAFEL = 1040, L = X - 24, R = 1010, RUHE = .12f;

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
            Zeichner.Flaeche(new Rect(0, 0, TAFEL, Zeichner.H), Zeichen.ERDE.Mit(.94f * auf));
            Zeichner.Text(X - 2, 70, "Werkstatt", 58, Zeichen.PAPIER.Mit(auf), Schnitt.Fett);
            Zeichner.Text(R, 54, bike.name, 28, Zeichen.PAPIER.Mit(auf), Schnitt.Fett, Rand.Rechts);
            Zeichner.Text(R, 88, reiter == Reiter.Outfit ? Outfits.Finde(stand.outfit).name : AufbauName(bike), 22, Zeichen.Matt.Mit(auf), Schnitt.Normal, Rand.Rechts);
            ruht += dt;
            switch (reiter)
            {
                case Reiter.Bike: BikeSeite(dt); break;
                case Reiter.Tuning: TuningSeite(dt); break;
                default: OutfitSeite(); break;
            }
            if (Reiterleiste() is { } neu) { OeffneReiter(neu); return; }
            if (Punkt(X, 984, "Zurück", 220)) { Oeffne(garageVon); return; }
            Zeichner.Text(X, 1044, HINWEIS[(int)reiter], 21, Zeichen.PAPIER.Mit(.70f * auf));
            Zeichner.Text(R, 1044, "Drehen: Maus ziehen oder rechter Stick", 21, Zeichen.PAPIER.Mit(.70f * auf), Schnitt.Normal, Rand.Rechts);
            Ziehen();
        }
        /// „Tempo“, „Serie“ oder „Eigener Aufbau“
        string AufbauName(Bike b) => stand.AufbauVon(b).Paket()?.name ?? "Eigener Aufbau";

        Reiter? Reiterleiste()
        {
            const float Y = 118, HOCH = 54, TASTE = 62;
            Reiter? neu = null;
            float w = (R - L - 2 * TASTE) / REITER.Length;
            Taste(L, Y, TASTE, HOCH, "Q", "LB");
            Taste(R - TASTE, Y, TASTE, HOCH, "E", "RB");
            for (int i = 0; i < REITER.Length; i++)
            {
                var r = new Rect(L + TASTE + i * w, Y, w, HOCH);
                bool los = Bedienung.Knopf(r, out bool hell), an = (int)reiter == i;
                Zeichner.Flaeche(r, (an ? Zeichen.PAPIER : hell ? Zeichen.GELB : Zeichen.PAPIER.Mit(.10f)).Mit(auf), false);
                Zeichner.Text(r.center.x, r.center.y, REITER[i], 30, (an || hell ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf), Schnitt.Fett, Rand.Mitte, false, w - 24);
                if (an && hell) Zeichner.Flaeche(new Rect(r.x, r.yMax - 6, r.width, 6), Zeichen.GELB.Mit(auf), false);
                if (los && !an) neu = (Reiter)i;
            }
            return neu;
        }
        void Taste(float x, float y, float b, float h, string tasten, string pad)
        {
            Zeichner.Text(x + b / 2, y + h / 2 - 11, tasten, 22, Zeichen.PAPIER.Mit(.86f * auf), Schnitt.Halbfett, Rand.Mitte);
            Zeichner.Text(x + b / 2, y + h / 2 + 13, pad, 18, Zeichen.PAPIER.Mit(.70f * auf), Schnitt.Normal, Rand.Mitte);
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
        /// Texturen/Resources/werkstatt_<bike>.png, gebaut von unity/werkzeuge/werkstatt-bilder.py
        static readonly Dictionary<string, Texture2D> bikebilder = new();
        static Texture2D Bikebild(string id)
        {
            if (!bikebilder.TryGetValue(id, out var t) || !t) bikebilder[id] = t = Resources.Load<Texture2D>("werkstatt_" + id);
            return t;
        }
        void BikeSeite(float dt)
        {
            const float HOCH = 104, BILD = 2 * HOCH;
            float y = 194;
            Bike nimm = null;
            foreach (var x in Bikes.Alle)
            {
                var r = new Rect(L, y, R - L, HOCH);
                bool los = Bedienung.Knopf(r, out bool hell), dein = x == bike;
                if (hell) vorschau = x;
                Feldgrund(r, hell, dein);
                var schrift = (hell ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
                // Das Bild steht immer auf dunklem Grund: Auf Gelb ginge die Wespe unter
                Zeichner.Flaeche(new Rect(r.x + 4, r.y + 4, BILD, HOCH - 8), Zeichen.ERDE.Mit(auf), false);
                Zeichen.Bild(new Rect(r.x + 12, r.y + 4, BILD - 16, HOCH - 8), Bikebild(x.id), Color.white.Mit(auf));
                float tx = r.x + BILD + 28;
                Zeichner.Text(tx, r.center.y - 17, x.name, 36, schrift, Schnitt.Fett);
                Zeichner.Text(tx, r.center.y + 22, x.art, 22, Zart(schrift, hell));
                Zeichner.Text(r.xMax - 24, r.center.y + (dein ? 22 : 0), AufbauName(x), 22, Zart(schrift, hell), Schnitt.Normal, Rand.Rechts);
                if (dein)
                {
                    float w = Zeichner.Breite("Dein Bike", 24, Schnitt.Halbfett);
                    Zeichner.Text(r.xMax - 24, r.center.y - 16, "Dein Bike", 24, schrift, Schnitt.Halbfett, Rand.Rechts);
                    Haken(r.xMax - 24 - w - 22, r.center.y - 16, 22, schrift);
                }
                if (los) nimm = x;
                y += HOCH + 8;
            }
            y += 24;
            Zeichner.Text(X, y, vorschau.name, 30, Zeichen.PAPIER.Mit(auf), Schnitt.Fett);
            Zeichner.Absatz(X, y + 26, 440, vorschau.text, 22, Zeichen.PAPIER.Mit(.88f * auf));
            Vergleich(590, y, stand.AufbauVon(vorschau), vorschau == bike ? null : stand.AufbauVon(bike), "Gegenüber deinem Bike", dt);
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
            float y = 188, w = (R - L - 2 * LUECKE) / 3;
            for (int i = 0; i < Tuning.Pakete.Length; i++)
            {
                var p = Tuning.Pakete[i];
                var r = new Rect(L + i % 3 * (w + LUECKE), y + i / 3 * (74 + LUECKE), w, 74);
                bool los = Bedienung.Knopf(r, out bool hell), an = p == paketHat;
                Feldgrund(r, hell, an);
                var schrift = (hell ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
                Zeichner.Text(r.x + 24, r.center.y, p.name, 32, schrift, Schnitt.Fett, Rand.Links, false, w - 80);
                if (an) Haken(r.xMax - 32, r.center.y, 26, schrift);
                if (hell) { paket = p; name = p.id; }
                bauEin |= los;
                if (los) paket = p;
            }

            // Acht Steckplätze, je Zeile ihre Teile
            y += 2 * (74 + LUECKE) + 8;
            const float ZEILE = 47, SPALTE = 254;
            float tw = (R - SPALTE - 3 * LUECKE) / 4;
            foreach (Steck s in Plaetze)
            {
                var alle = Fuer(s);
                float m = y + ZEILE / 2;
                bool dieseZeile = false;
                for (int i = 0; i < alle.Length && alle.Length > 1; i++)
                {
                    var t = alle[i];
                    var r = new Rect(SPALTE + i * (tw + LUECKE), y + 3, tw, ZEILE - 6);
                    bool los = Bedienung.Knopf(r, out bool hell), an = hat.Hol(s) == t;
                    Feldgrund(r, hell, an);
                    // Das Paket unter der Auswahl würde dieses Teil einbauen
                    if (paket != null && !an && Tuning.Finde(s, paket.teile[(int)s]) == t) { Zeichner.Rahmen(r, Zeichen.GELB.Mit(auf), 2); tauscht++; }
                    var schrift = (hell ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
                    Zeichner.Text(r.x + 14, r.center.y, t.name, 21, schrift, an ? Schnitt.Fett : Schnitt.Halbfett, Rand.Links, false, tw - (an ? 44 : 24));
                    if (an) Haken(r.xMax - 18, r.center.y, 18, schrift);
                    if (hell || los) { teil = t; name = s + t.id; ziel = BlickAuf(s); }
                    if (hell) { dieseZeile = true; erstes = i == 0; letztes = i == alle.Length - 1; }
                    bauEin |= los;
                }
                if (alle.Length <= 1) Zeichner.Text(SPALTE + 14, m, "Ein Elektromotor braucht keinen", 21, Zeichen.PAPIER.Mit(.62f * auf));
                Zeichner.Text(X, m, Tuning.STECK[(int)s], 23, (dieseZeile ? Zeichen.GELB : Zeichen.PAPIER).Mit(auf), Schnitt.Halbfett, Rand.Links, false, SPALTE - X - 8);
                y += ZEILE;
            }

            if (Event.current.type == EventType.Repaint)
            {
                zeileLinks = erstes;
                zeileRechts = letztes;
            }
            if (name != willName) Will(name, hat, paket, teil, ziel);
            if (ruht > RUHE) { zeigt = will; blick = willBlick; }
            Einzelheiten(y + 14, hat, paketHat, paket, teil, tauscht, dt);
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
            Zeichner.Flaeche(r, (hell ? Zeichen.GELB : Zeichen.PAPIER.Mit(an ? .20f : .08f)).Mit(auf), false);
            if (an && !hell) Zeichner.Rahmen(r, Zeichen.PAPIER.Mit(auf), 2);
        }

        /// Unten: was das Teil oder Paket ist und was es ändert
        void Einzelheiten(float y, Aufbau hat, Paket paketHat, Paket paket, Teil teil, int tauscht, float dt)
        {
            const float BREIT = 440;
            Zeichner.Flaeche(new Rect(L, y, R - L, 1), Zeichen.PAPIER.Mit(.22f * auf), false);
            y += 30;
            string name = teil != null ? Tuning.STECK[(int)teil.steck] + ": " + teil.name : paket != null ? "Paket " + paket.name : paketHat != null ? "Paket " + paketHat.name : "Eigener Aufbau";
            string text = teil?.text ?? (paket ?? paketHat)?.text ?? "Selbst zusammengestellt. Ein Paket ersetzt alle Teile auf einmal.";
            Zeichner.Text(X, y, name, 28, Zeichen.PAPIER.Mit(auf), Schnitt.Fett, Rand.Links, false, BREIT);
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
            Vergleich(590, y, will ?? hat, neu ? hat : null, "Gegenüber jetzt", dt);
        }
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
            const float ZEILE = 30, BAHN = 170, BREIT = 190, HOCH = 12;
            float nah = dt > 0 ? 1 - Mathf.Exp(-dt * 14) : 0;
            for (int i = 0; i < BALKEN.Length; i++)
            {
                float m = y + i * ZEILE;
                balkenVor[i] += (vorher[i] - balkenVor[i]) * nah;
                balkenNach[i] += (nachher[i] - balkenNach[i]) * nah;
                float a = balkenVor[i], b = balkenNach[i], klein = Mathf.Min(a, b), gross = Mathf.Max(a, b);
                Zeichner.Text(x, m, BALKEN[i], 22, Zeichen.PAPIER.Mit(.88f * auf));
                var r = new Rect(x + BAHN, m - HOCH / 2, BREIT, HOCH);
                Zeichner.Flaeche(r, Zeichen.PAPIER.Mit(.16f * auf), false);
                Zeichner.Flaeche(new Rect(r.x, r.y, r.width * klein, HOCH), Zeichen.PAPIER.Mit(auf), false);
                int punkte = Mathf.RoundToInt(nachher[i] * 100) - Mathf.RoundToInt(vorher[i] * 100);
                if (punkte == 0) continue;
                var farbe = punkte > 0 ? GRUEN : WENIGER;
                Zeichner.Flaeche(new Rect(r.x + r.width * klein, r.y, r.width * (gross - klein), HOCH), farbe.Mit(auf), false);
                Zeichner.Text(R, m, (punkte > 0 ? "+" : "–") + Mathf.Abs(punkte), 22, farbe.Mit(auf), Schnitt.Fett, Rand.Rechts);
            }
        }

        // ---------- Reiter Outfit ----------
        void OutfitSeite()
        {
            const float LUECKE = 12, HOCH = 132;
            float w = (R - L - LUECKE) / 2;
            Outfit nimm = null, hellt = null;
            var hat = Outfits.Finde(stand.outfit);
            for (int i = 0; i < Outfits.Alle.Length; i++)
            {
                var o = Outfits.Alle[i];
                var r = new Rect(L + i % 2 * (w + LUECKE), 194 + i / 2 * (HOCH + LUECKE), w, HOCH);
                bool los = Bedienung.Knopf(r, out bool hell), an = o == hat;
                if (hell) hellt = o;
                Feldgrund(r, hell, an);
                var schrift = (hell ? Zeichen.TINTE : Zeichen.PAPIER).Mit(auf);
                // Trikot, Akzent, Hose, Helm als Streifen: So erkennt man es schon in der Liste
                var farben = new[] { o.trikot.haupt ?? bike.farbe, o.trikot.akzent ?? bike.akzent, o.hose.haupt ?? bike.farbe, o.helm.haupt ?? bike.farbe };
                for (int k = 0; k < farben.Length; k++) Zeichner.Echt(new Rect(r.x + k * 9, r.y, 9, r.height), Farbe(farben[k]).Mit(auf));
                Zeichner.Text(r.x + 58, r.y + 32, o.name, 28, schrift, Schnitt.Fett, Rand.Links, false, w - 110);
                Zeichner.Absatz(r.x + 58, r.y + 56, w - 78, o.text, 21, Zart(schrift, hell));
                if (an) Haken(r.xMax - 30, r.y + 32, 24, schrift);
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
