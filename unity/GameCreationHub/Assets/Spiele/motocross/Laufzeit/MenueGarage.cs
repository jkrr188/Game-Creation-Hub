using System;
using Kampf;
using UnityEngine;

namespace Mx
{
    /// Garage: Bike, Tuning und Ausrüstung
    public partial class Menue
    {
        // ---------- Garage ----------
        /// „#rrggbb“. Gezeichnet wird in linearen Farben, sonst wirkt alles blass
        static Color Farbe(string hex)
        {
            float K(int i) => Mathf.Pow(Convert.ToInt32(hex.Substring(i, 2), 16) / 255f, 2.2f);
            return new Color(K(1), K(3), K(5), 1);
        }
        /// Zwei schräge Balken in den Farben des Bikes
        void Farbfeld(Rect r, Bike x)
        {
            Zeichner.Echt(r, Farbe(x.farbe).Mit(auf));
            Zeichner.Echt(new Rect(r.xMax - r.width * .3f, r.y, r.width * .3f, r.height), Farbe(x.akzent).Mit(auf));
        }
        void BikeKarte(Rect r)
        {
            bool los = Bedienung.Knopf(r, out bool hell);
            Zeichner.Flaeche(r, (hell ? Zeichen.GELB : Zeichen.PAPIER.Mit(.30f)).Mit(auf));
            Zeichner.Flaeche(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), Zeichen.ERDE.Mit(auf), false);
            Farbfeld(new Rect(r.x + 4, r.y + 4, 22, r.height - 8), bike);
            Zeichner.Text(r.x + 50, r.y + 44, bike.name, 40, (hell ? Zeichen.GELB : Zeichen.PAPIER).Mit(auf), Schnitt.Fett);
            Zeichner.Text(r.x + 50, r.y + 86, bike.art, 24, Zeichen.PAPIER.Mit(.80f * auf));
            Zeichner.Text(r.xMax - 28, r.center.y, "Bike wechseln", 24, Zeichen.Matt.Mit(auf), Schnitt.Halbfett, Rand.Rechts);
            if (los) OeffneGarage();
        }
        /// Kleine Fassung neben „Zurück“
        void BikeKnopf(Rect r)
        {
            bool los = Bedienung.Knopf(r, out bool hell);
            Zeichner.Flaeche(r, hell ? Zeichen.GELB : Zeichen.PAPIER.Mit(.14f));
            Farbfeld(new Rect(r.x, r.y, 14, r.height), bike);
            Zeichner.Text(r.x + 34, r.center.y, "Bike: " + bike.name, 26, hell ? Zeichen.TINTE : Zeichen.PAPIER, Schnitt.Halbfett);
            if (los) OeffneGarage();
        }
        static readonly string[] BALKEN = { "Durchzug", "Spitze", "Wendigkeit", "Beherrschbar" };
        void Garage()
        {
            Zeichner.Form("links", new Rect(0, 0, 1180, Zeichner.H), Zeichen.ERDE.Mit(.92f * auf));
            Zeichner.Text(X, 100, "Garage", 60, Zeichen.PAPIER.Mit(auf), Schnitt.Fett);
            float y = 158;
            Bike nimm = null;
            foreach (var x in Bikes.Alle)
            {
                var r = new Rect(X - 24, y, 640, 98);
                bool los = Bedienung.Knopf(r, out bool hell);
                bool schon = vorschau == x;
                if (hell && !Bedienung.MitMaus || los) vorschau = x;
                if (Bedienung.MitMaus && !schon) los = false;
                bool an = vorschau == x;
                var schrift = an ? Zeichen.TINTE : Zeichen.PAPIER;
                Zeichner.Flaeche(r, (an ? Zeichen.PAPIER : Zeichen.PAPIER.Mit(.07f)).Mit(an ? auf : .07f * auf));
                Farbfeld(new Rect(r.x, r.y, 26, r.height), x);
                Zeichner.Text(r.x + 52, r.center.y - 17, x.name, 34, schrift.Mit(auf), Schnitt.Fett);
                Zeichner.Text(r.x + 52, r.center.y + 22, x.art, 23, schrift.Mit(.74f * auf));
                if (x == bike) Zeichner.Text(r.xMax - 24, r.center.y, "Dein Bike", 23, schrift.Mit(.85f * auf), Schnitt.Halbfett, Rand.Rechts);
                if (los) nimm = x;
                y += 106;
            }
            y += 18;
            Zeichner.Absatz(X, y, 600, vorschau.text, 25, Zeichen.PAPIER.Mit(.88f * auf));
            y += 118;
            for (int i = 0; i < BALKEN.Length; i++)
            {
                float bx = X + i % 2 * 316, by = y + i / 2 * 54;
                Zeichner.Text(bx, by, BALKEN[i], 22, Zeichen.PAPIER.Mit(.78f * auf));
                Zeichner.Flaeche(new Rect(bx, by + 17, 284, 8), Zeichen.PAPIER.Mit(.20f * auf));
                Zeichner.Flaeche(new Rect(bx, by + 17, 284 * vorschau.balken[i] * auf, 8), Zeichen.GELB.Mit(auf));
            }
            y += 128;
            if (Punkt(X, y, "Zurück", 220)) { Oeffne(garageVon); return; }
            Hinweis("Hoch und runter zeigt ein Bike, Enter nimmt es, Esc zurück");
            if (nimm == null) return;
            NimmBike(nimm);
            Oeffne(garageVon);
        }
    }
}
