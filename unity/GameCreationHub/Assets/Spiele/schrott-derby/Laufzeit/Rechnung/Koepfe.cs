using UnityEngine;

namespace Derby
{
    /// Denkt für einen Gegner oder für den Prüf-Fahrer: Ziel suchen, Hindernissen ausweichen, festgefahrene Lagen lösen
    public sealed class Kopf
    {
        readonly Gefecht G;
        readonly Wagen W;
        float festZeit, zurueck, anlauf, seite, denkZeit, ladung;
        Vector3 anlaufZiel, altOrt;
        public int befreit;
        /// Der Boss kündigt den Sturmlauf an und wird dann schnell
        public bool Sturm => ladung > 0;

        public Kopf(Gefecht g, Wagen w)
        {
            G = g;
            W = w;
            seite = g.Zufall() < .5f ? -1 : 1;
            denkZeit = 3 + g.Zufall() * 4;
        }

        /// Nach einem Volltreffer kurz wegfahren und Schwung holen
        public void Gerammt()
        {
            if (anlauf > 0 || W.typ == "buggy") return;
            anlauf = 1.6f + G.Zufall() * 1.2f;
            float a = G.Zufall() * 6.283f;
            var weg = W.f.p + W.f.Vorn * -4 + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 24;
            float r = Mathf.Sqrt(weg.x * weg.x + weg.z * weg.z);
            anlaufZiel = r > 48 ? weg * (48 / r) : weg;
        }

        public Steuer Denke(Fahrwerk ziel, bool zielLebt)
        {
            var e = new Steuer();
            var f = W.f;
            Vector3 zu = ziel.p - f.p;
            zu.y = 0;
            float weit = Mathf.Max(.1f, zu.magnitude);
            Vector3 hin = ziel.p + ziel.v * Mathf.Min(1, weit / 30);
            float drang = W.werte.drang;

            if (W.typ == "buggy" && weit < 24)
            {
                // Schütze: umkreist sein Ziel
                denkZeit -= Fahrwerk.DT;
                if (denkZeit < 0) { seite = -seite; denkZeit = 5 + G.Zufall() * 5; }
                hin = ziel.p + new Vector3(-zu.z, 0, zu.x) * (15 / weit * seite) - zu * (7 / weit);
            }
            if (W.typ == "bosstruck")
            {
                denkZeit -= Fahrwerk.DT;
                if (denkZeit < 0 && weit > 14 && weit < 60) { ladung = 2.6f; denkZeit = 8; G.Melde(Was.Horn, f.p, default, 1, W); }
                if (ladung > 0) { ladung -= Fahrwerk.DT; e.nitro = ladung < 2; }
            }
            if (anlauf > 0) { anlauf -= Fahrwerk.DT; hin = anlaufZiel; if ((hin - f.p).sqrMagnitude < 25) anlauf = 0; }
            if (!zielLebt) hin = new Vector3(Mathf.Sin(seite * G.zeit * .3f), 0, Mathf.Cos(seite * G.zeit * .3f)) * 30;
            Fahre(ref e, hin, drang);

            if (W.werte.schiesst && zielLebt && weit < 50)
            {
                e.ziel = true;
                e.zielYaw = Mathf.Atan2(zu.x, zu.z) * Mathf.Rad2Deg;
                e.mg = Mathf.Abs(Mathf.DeltaAngle(e.zielYaw, f.Yaw)) < W.werte.schwenk && G.zeit > 1;
            }
            return e;
        }

        /// Lenkt zum Punkt, weicht Felsen, Rampen, Wracks, Freunden und der Mauer aus
        public void Fahre(ref Steuer e, Vector3 hin, float drang)
        {
            var f = W.f;
            Vector3 vorn = f.Vorn, zu = hin - f.p;
            zu.y = 0;
            float weit = Mathf.Max(.1f, zu.magnitude), tempo = f.Tempo;
            var will = zu / weit;
            float blick = 6 + Mathf.Abs(tempo) * .75f;
            foreach (var r in G.F.A.felsen) Weiche(ref will, new Vector3(r.x, 0, r.z), r.r + f.M.b * .7f + .6f, blick, weit);
            foreach (var r in G.F.A.rampen)
            {
                // Wer von unten kommt, darf springen
                float yaw = r.yaw * Mathf.Deg2Rad;
                var hoch = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
                var ab = new Vector3(r.x, 0, r.z) - f.p;
                float neben = Mathf.Abs(ab.x * hoch.z - ab.z * hoch.x);
                if (Vector3.Dot(hoch, vorn) > .85f && neben < 1.9f || f.p.y > f.sp + .4f) continue;
                Weiche(ref will, new Vector3(r.x, 0, r.z), 4.6f + f.M.b * .5f, blick, weit);
            }
            foreach (var w in G.wagen)
            {
                if (w == W || !w.wrack && (w.spieler || W.spieler)) continue;
                Weiche(ref will, w.f.p, w.f.M.l * .4f + f.M.b * .7f, blick * .7f, weit);
            }
            // Mauer: nicht frontal hinein
            var bald = f.p + f.v * .7f;
            float R = G.F.A.halbmesser, rad = Mathf.Sqrt(bald.x * bald.x + bald.z * bald.z);
            if (rad > R - 6) will = (will + new Vector3(-bald.x, 0, -bald.z) * (Mathf.Clamp01((rad - R + 6) / 6) * 1.5f / rad)).normalized;

            float quer = vorn.z * will.x - vorn.x * will.z, voraus = vorn.x * will.x + vorn.z * will.z;
            float winkel = Mathf.Atan2(quer, voraus);
            e.lenken = Mathf.Clamp(winkel * 2.2f, -1, 1);
            e.gas = drang;
            if (Mathf.Abs(winkel) > .9f && tempo > 13) e.gas = drang * .25f;
            if (Mathf.Abs(winkel) > 1.4f && tempo > 11) e.handbremse = true;
            if (Mathf.Abs(winkel) > 2.2f && weit < 12 && tempo < 5) { e.gas = -.8f; e.lenken = -e.lenken; }

            // Festgefahren?
            if ((f.p - altOrt).sqrMagnitude > 2.2f) { altOrt = f.p; festZeit = 0; }
            else festZeit += Fahrwerk.DT;
            if (festZeit > 1.4f && zurueck <= 0) { zurueck = 1.2f; festZeit = .2f; befreit++; seite = -seite; }
            if (zurueck > 0)
            {
                zurueck -= Fahrwerk.DT;
                bool vor = befreit % 3 == 2; // hinter mir ist auch etwas: mal nach vorn versuchen
                e.gas = vor ? 1 : -1;
                e.lenken = Mathf.Abs(e.lenken) > .3f ? (vor ? e.lenken : -e.lenken) : seite;
                e.handbremse = false;
            }
        }

        void Weiche(ref Vector3 will, Vector3 mitte, float platz, float blick, float zielWeit)
        {
            var d = mitte - W.f.p;
            d.y = 0;
            float vor = Vector3.Dot(d, will);
            if (vor < 0 || vor > blick || vor > zielWeit + 1) return;
            var quer = d - will * vor;
            float ab = quer.magnitude;
            if (ab > platz) return;
            var weg = ab > .1f ? quer * (-1 / ab) : new Vector3(will.z, 0, -will.x) * seite;
            float k = (platz - ab) / Mathf.Max(platz * .6f, vor);
            will = (will + weg * Mathf.Min(1.6f, k * 1.3f)).normalized;
        }
    }

    /// Prüf-Fahrer für den Platz des Spielers: rammt, schießt, holt Geschenke. Spielt wie jemand, der das Spiel kennt, aber nicht perfekt
    public sealed class Pruefer
    {
        readonly Gefecht G;
        readonly Kopf kopf;
        Wagen ziel;
        float neu;

        public Pruefer(Gefecht g)
        {
            G = g;
            kopf = new Kopf(g, g.ich);
        }
        public Steuer Denke()
        {
            var e = new Steuer();
            var ich = G.ich;
            neu -= Fahrwerk.DT;
            if (neu < 0 || ziel == null || !ziel.lebt)
            {
                neu = 1.5f;
                float best = 1e9f;
                ziel = null;
                foreach (var w in G.wagen)
                {
                    if (w.spieler || !w.lebt || w.einfahrt) continue;
                    var d = w.f.p - ich.f.p;
                    float wert = d.magnitude * (1.5f - Vector3.Dot(d.normalized, ich.f.Vorn));
                    if (wert < best) { best = wert; ziel = w; }
                }
            }
            Vector3 hin = ziel != null ? ziel.f.p + ziel.f.v * .5f : new Vector3(0, 0, -20);
            // Wenig Leben: weg vom Pulk und Geschenke holen
            foreach (var g in G.geschenke)
                if ((g.leben ? ich.leben < 75 : ich.raketen < 6) && (g.p - ich.f.p).magnitude < 45) hin = g.p;
            kopf.Fahre(ref e, hin, 1);
            if (ziel == null) return e;
            var zu = ziel.f.p - ich.f.p;
            float weit = zu.magnitude;
            e.ziel = true;
            e.zielYaw = Mathf.Atan2(zu.x, zu.z) * Mathf.Rad2Deg;
            e.mg = weit < 45 && Mathf.Repeat(G.zeit, 1.6f) < 1.1f;
            e.rakete = weit > 9 && weit < 40 && Mathf.Abs(Mathf.DeltaAngle(e.zielYaw, ich.f.Yaw)) < 25 && (ziel.boss || G.Lebende > 2);
            e.nitro = weit > 12 && weit < 40 && ich.f.lenk < .1f && ich.nitro > .4f;
            return e;
        }
    }
}
