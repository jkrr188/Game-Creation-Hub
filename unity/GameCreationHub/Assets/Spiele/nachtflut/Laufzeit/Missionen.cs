using System;
using System.Collections.Generic;
using Basis.Hub;
using Kampf;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Nachtflut
{
    using Lage = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

    /// Was alle drei Einsätze teilen: Insel, Wellen, Mast (Gegenstück zu games/nachtflut/insel.js)
    public abstract class Inselmission : Mission
    {
        protected Wellenplan plan;
        protected Mastimpuls mast;
        protected Buehne B;
        protected JObject insel;
        Einsatz einsatz;
        public Wellenplan Plan => plan;

        /// Orte, Licht, Wellen. start = Platz des Spielers, wenn der Einsatz neu beginnt
        protected void Baue(Einsatz M, bool nacht, float nebel, Vector3 start, float yaw)
        {
            einsatz = M;
            B = Buehne.eins;
            B.Feld();
            insel = JObject.Parse(B.inselDaten.text);
            foreach (var z in insel["ziele"]) M.Merkort((string)z["id"], V(z["ort"]), (float)z["radius"]);
            Inselwetter.Stelle(nacht, nebel);
            B.lampe.Schalte(nacht);
            if (!M.Fortgesetzt && Lage.spieler is Kaempfer k) k.Stelle(Einsatz.Boden(start), yaw);

            var regeln = Einsatzregeln.Fuer(M.Werte.id);
            mast = new Mastimpuls { strom = regeln.strom };
            B.Strom(regeln.strom);
            plan = new Wellenplan(regeln, M.Werte.id[1] * 7, () => HubWerte.Ganz("welle.erste", 4), () => HubWerte.Zahl("welle.abstand", 30));
            plan.Kuendigt += Kuendige;
            plan.Kommt += Stelle;
            // Lauernde nur beim Neubeginn: Ab Zwischenstand ist die Insel schon in Aufruhr
            if (M.Fortgesetzt) return;
            int i = 0;
            foreach (var p in Schlaefer.Plaetze(insel, regeln.schlaefer))
                M.Stelle(new Aufstellung { typ = "infiziert", ort = p, yaw = 40 + 97 * i++, tag = "schlaefer" });
        }
        static Vector3 V(JToken t) => new((float)t[0], (float)t[1], (float)t[2]);

        void Kuendige(float richtung)
        {
            B.klang.Kuendige(richtung);
            if (plan.welle > 0 || einsatz.Kette.Zeit > 3) einsatz.Tipp("Etwas kommt aus " + Wellenplan.Woher(richtung), 2.6f);
        }
        void Stelle(int welle, List<Wellenplan.Kopf> koepfe)
        {
            foreach (var k in koepfe)
            {
                var spieler = Lage.spieler.Koerper.position - k.ort;
                var a = new Aufstellung { typ = k.typ, ort = k.ort, yaw = Mathf.Atan2(spieler.x, spieler.z) * Mathf.Rad2Deg, jagt = true, tag = "welle" };
                var g = Infizierter.Aufstellen(Hordenregie.eins, a, k.leben);
                if (!g) continue;
                einsatz.Ordne(g, "welle");
                if (k.typ == "infiziert_laeufer") einsatz.Ordne(g, "laeufer");
            }
            bool laeufer = koepfe.Exists(k => k.typ == "infiziert_laeufer"), brocken = koepfe.Exists(k => k.typ == "infiziert_brocken");
            einsatz.Tipp($"Welle {welle} · {(brocken ? "Ein Brocken ist dabei!" : laeufer ? "Läufer am Ufer!" : "Sie kommen!")}", 1.8f);
        }

        bool erster = true;
        /// Einmal vor dem ersten Schritt, wenn ab Zwischenstand gespielt wird: Zeit und Ziele stehen dann schon
        protected virtual void Weiter(Einsatz M) => plan.welle = Mathf.Clamp(Mathf.FloorToInt(M.Kette.Zeit / plan.Abstand), 0, 12);

        public override void Schritt(Einsatz M, float dt)
        {
            if (erster && M.Fortgesetzt) Weiter(M);
            erster = false;
            var p = Lage.spieler.Koerper.position;
            plan.Schritt(dt, Hordenregie.eins.Horde.Lebende, p);
            if (!mast.Schritt(dt)) return;
            B.Impuls(mast.Weite);
            foreach (var g in new List<Infizierter>(Hordenregie.eins.Alle))
            {
                if (!g || !g.Lebt) continue;
                var o = g.transform.position;
                if (new Vector2(o.x, o.z).magnitude > mast.Weite) continue;
                g.Treffe(new Treffer { schaden = mast.Schaden, ort = o + Vector3.up, richtung = new Vector3(o.x, 0, o.z).normalized, normale = Vector3.up, von = Seite.Neutral, waffe = "mast", wucht = 30 });
            }
        }
    }

    /// Einsatz 1 „Batterien“: drei Batterien bergen (Reihenfolge frei) und am Mast einsetzen. Jede geborgene scheucht die nächste Welle auf
    public class Batterien : Inselmission
    {
        public override void Aufbau(Einsatz M)
        {
            Baue(M, HubWerte.Zahl("insel.licht", 0) > .5f, 0, new Vector3(0, 0, -7), 0);
            if (M.Fortgesetzt) return;
            M.Nach(1.5f, () => M.Funk("Funk", "Die Frequenz lockt sie an. Hol die drei Batterien aus den Schuppen!"));
            M.Nach(8, () => M.Tipp("F: Lampe. Licht und Lärm locken sie an", 4));
        }
        /// Geborgene Batterien verschwinden aus dem Schuppen, auch die aus einem Zwischenstand (dann ohne Meldung)
        void Geborgen(Einsatz M, bool still)
        {
            int n = 0;
            for (int i = 0; i < 3; i++)
            {
                if (M.Kette.ziele[i].stand != Zielkette.Stand.Geschafft) continue;
                n++;
                if (!B.Nimm(i) || still) continue;
                plan.Locke(5);
                if (n < 3) M.Tipp($"Batterie gesichert · {n}/3", 2);
            }
        }
        public override void Phase(string ziel, Einsatz M)
        {
            if (ziel == "einsetzen") M.Funk("Funk", "Das war die letzte. Zum Mast, setz sie ein!");
        }
        protected override void Weiter(Einsatz M) { base.Weiter(M); Geborgen(M, true); }
        public override void Schritt(Einsatz M, float dt)
        {
            base.Schritt(M, dt);
            Geborgen(M, false);
        }
    }

    /// Einsatz 2 „Funkmast“: nachts den Notruf senden, dann 75 s am Mast durchhalten. Sein Impuls trifft alles in der Nähe
    public class Funkmast : Inselmission
    {
        public override void Aufbau(Einsatz M)
        {
            Baue(M, true, .15f, new Vector3(0, 0, -6), 0);
            for (int i = 0; i < 3; i++) B.Nimm(i); // stecken schon im Mast
            M.Ring("stellung");
            if (!M.Fortgesetzt) M.Nach(2, () => M.Funk("Funk", "Der Mast hat Strom. Sende den Notruf, bevor die erste Welle da ist."));
        }
        public override void Phase(string ziel, Einsatz M)
        {
            if (ziel != "halten") return;
            plan.Druck();
            M.Munition(.2f);
            M.Funk("Leitstelle", "Notruf empfangen. Haltet durch, wir brauchen etwas über eine Minute!");
            mast.bis = 0; // der Mast zeigt sofort, wie weit er schützt
        }
    }

    /// Einsatz 3 „Flucht“: im Nebel zum Leuchtfeuer, 45 s aushalten, dann in 20 s ins Boot
    public class Flucht : Inselmission
    {
        float wartet = -1;
        public override void Aufbau(Einsatz M)
        {
            Baue(M, true, .8f, new Vector3(0, 0, 3), 180);
            for (int i = 0; i < 3; i++) B.Nimm(i);
            M.Ring("ufer");
            M.Ring("boot");
            // Der Ring am Anleger schwimmt auf dem Wasser, nicht auf dem Boot, das noch gar nicht da ist
            if (M.transform.Find("Ring boot") is { } r) r.position = new Vector3(r.position.x, InselForm.MEER + .14f, r.position.z);
            B.Boot(0);
            if (!M.Fortgesetzt) M.Nach(1.5f, () => M.Funk("Leitstelle", "Das Boot kommt zum Leuchtfeuer am Südufer. Lauf!"));
        }
        public override void Phase(string ziel, Einsatz M)
        {
            if (ziel == "warten")
            {
                wartet = 0;
                plan.Locke(6);
                M.Munition(.2f);
                M.Heile(40);
                M.Funk("Leitstelle", "Wir sehen euer Feuer. Noch eine Dreiviertelminute!");
            }
            if (ziel != "boot") return;
            wartet = 99;
            plan.Locke(2);
            M.Funk("Leitstelle", "Das Boot ist da. Rein, wir legen gleich ab!");
        }
        public override void Schritt(Einsatz M, float dt)
        {
            base.Schritt(M, dt);
            if (wartet < 0) return;
            wartet += dt;
            B.Boot((wartet - 24) / 20);
        }
    }
}
