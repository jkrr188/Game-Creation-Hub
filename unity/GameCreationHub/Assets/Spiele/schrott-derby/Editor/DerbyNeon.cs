using System.Collections.Generic;
using UnityEngine;

namespace Derby
{
    /// Was das Derby nur im Stil Neon zeigt: Lichtbahnen an den Hinterrädern, die Arenabande, die Tore der Gegner und die Rampen
    public static class DerbyNeon
    {
        /// Wie in DerbyBild.Mauer: 72 Abschnitte, an den Toren fehlen sie. Oberkante der Leitwand (mit den rot-weißen Steinen) und ihr Abstand hinter dem Mauerkreis
        const int ABSCHNITTE = 72;
        const float LUECKE = 4.6f, OBEN = .98f, DAHINTER = .32f;

        public static void Baue(Transform welt, Arena a, WagenbildVertrag[] wagen)
        {
            foreach (var w in wagen)
            {
                var m = Mass.Von(w.name);
                float hinten = -m.achse - m.rad * .5f;
                // Die Lacke sind blass, deshalb hat jeder Typ seine Farbe: So erkennt man am Band, wer da fährt
                var farbe = w.name switch { "muscle" => new Color(1, .62f, .05f), "pickup" => new Color(1, .1f, .6f), "buggy" => new Color(.2f, 1, .3f), _ => new Color(1, .08f, .05f) };
                var b = StilNeon.Bahn(w, farbe, m.rad * .42f, m.rad * .36f, new Vector3(-m.spur, .04f, hinten), new Vector3(m.spur, .04f, hinten));
                b.dauer = 1.1f;
                b.nurVorwaerts = true;
            }

            var o = new GameObject("Leuchtkanten").transform;
            o.SetParent(welt, false);
            var bande = new StilNeon.Kanten();
            foreach (var p in Bande(a)) bande.Linie(p, false, .16f, .22f);
            bande.Fertig(o, "Bande", StilNeon.TUERKIS);

            var tore = new StilNeon.Kanten();
            foreach (var t in a.tore)
            {
                // Vorderkante des Rahmens, +Z zeigt in die Arena
                var lage = Matrix4x4.TRS(new Vector3(t.x, 0, t.z), Quaternion.Euler(0, t.yaw, 0), Vector3.one);
                float b = t.breite / 2 + .28f, h = t.hoehe + .32f, z = .34f;
                Vector3 P(float x, float y) => lage.MultiplyPoint3x4(new Vector3(x, y, z));
                tore.Linie(new[] { P(-b, .1f), P(-b, h) }, false, .12f, .18f);
                tore.Linie(new[] { P(b, .1f), P(b, h) }, false, .12f, .18f);
                tore.Linie(new[] { P(-b, h), P(b, h) }, false, .12f, .18f);
            }
            tore.Fertig(o, "Tore", StilNeon.ROT);

            var rampen = new StilNeon.Kanten();
            foreach (var r in a.rampen)
            {
                var lage = Matrix4x4.TRS(new Vector3(r.x, 0, r.z), Quaternion.Euler(0, r.yaw, 0), Vector3.one);
                float b = r.breite / 2 - .06f, l = r.laenge / 2;
                Vector3 P(float x, float z) => lage.MultiplyPoint3x4(new Vector3(x, (z + l) / r.laenge * r.hoehe - .01f, z));
                rampen.Linie(new[] { P(-b, -l), P(-b, l) }, false, .10f, .10f);
                rampen.Linie(new[] { P(b, -l), P(b, l) }, false, .10f, .10f);
                rampen.Linie(new[] { P(-b, l - .1f), P(b, l - .1f) }, false, .16f, .18f);
            }
            rampen.Fertig(o, "Rampen", StilNeon.GELB);
        }

        /// Stücke der Bande zwischen den Toren. Jeder Abschnitt der Leitwand ist gerade, deshalb zwei Punkte je Abschnitt
        public static List<List<Vector3>> Bande(Arena a)
        {
            const float SCHRITT = 360f / ABSCHNITTE, HALB = 2.6f, AM_TOR = 1.1f; // neben den Toren endet die Leiste vor dem Rahmen
            var alle = new List<List<Vector3>>();
            List<Vector3> stueck = null;
            int erster = 0;
            while (Frei(a, erster * SCHRITT) && erster < ABSCHNITTE) erster++; // in einer Lücke anfangen
            for (int k = 1; k <= ABSCHNITTE; k++)
            {
                float w = (erster + k) % ABSCHNITTE * SCHRITT;
                if (!Frei(a, w)) { stueck = null; continue; }
                if (stueck == null) alle.Add(stueck = new List<Vector3>());
                var aus = new Vector3(Mathf.Sin(w * Mathf.Deg2Rad), 0, Mathf.Cos(w * Mathf.Deg2Rad));
                var mitte = aus * (a.halbmesser + DAHINTER) + Vector3.up * (OBEN - .01f);
                var quer = new Vector3(aus.z, 0, -aus.x);
                stueck.Add(mitte - quer * (Frei(a, w - SCHRITT) ? HALB : AM_TOR));
                stueck.Add(mitte + quer * (Frei(a, w + SCHRITT) ? HALB : AM_TOR));
            }
            return alle;
        }
        static bool Frei(Arena a, float grad)
        {
            foreach (var t in a.tore) if (Mathf.Abs(Mathf.DeltaAngle(grad, Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg)) <= LUECKE) return false;
            return true;
        }
    }
}
