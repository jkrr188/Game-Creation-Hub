using Kampf;
using UnityEngine;

namespace Nachtflut
{
    using Lage = Kampf.Lage; // Motocross hat eine eigene Klasse „Lage“

    /// Spielt die Einsätze der Insel selbst (Probe, Prüfung im Hub): zum Ziel laufen, schießen, vor der Horde ausweichen. Wege kommen
    /// aus demselben Feld wie bei den Infizierten. Gegenstück ohne Unity: unity/werkzeuge/nachttest/Lauf.cs
    public class Inselbot
    {
        readonly Kaempfer k;
        readonly Einsatz e;
        readonly Hordenfeld weg;
        float taste, seitwaerts, haengt;
        Vector3 alt;
        public Gegner Ziel { get; private set; }

        public Inselbot(Kaempfer k, Einsatz e)
        {
            this.k = k;
            this.e = e;
            weg = new Hordenfeld(Hordenregie.eins.Horde.jagd.boden);
        }
        static float Flach(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        public SpielerEingabe Denk(float dt)
        {
            var i = new SpielerEingabe();
            var hier = k.transform.position;
            Suche();
            float weit = Ziel ? Flach(Ziel.transform.position, hier) : 99;
            var hin = Wohin(hier, out var ziel, out float bis);
            bool benutzt = ziel != null && ziel.typ == "benutzen" && e.Nah(ziel) && weit > 4;
            i.benutzen = benutzt;

            var v = Vector3.zero;
            weg.Setze(hin);
            weg.Schritt(4000);
            if (bis > .5f && weg.Bereit && weg.Weiter(hier, out var marke, out _)) v = marke - hier;
            v.y = 0;
            if (v.sqrMagnitude > .001f) v.Normalize();
            if (!benutzt) v = Luecke(hier, v, ziel != null && ziel.id == "boot" ? 5 : 1.5f);

            if (Ziel)
            {
                var kopf = Ziel.koerper && Ziel.koerper.Kopf ? Ziel.koerper.Kopf.position : Ziel.transform.position + Vector3.up * 1.6f;
                var p = kopf - Vector3.up * .3f;
                float rest = Drehe(p - k.Auge, dt, ref i);
                i.waffe.zielen = weit > 9;
                taste += dt;
                if (weit < 34 && rest < Mathf.Max(1.2f, 16 / Mathf.Max(1, weit))) { i.waffe.feuer = taste % .5f < .36f; i.waffe.feuerNeu = taste % .16f < dt; }
            }
            else if (v != Vector3.zero) Drehe(v - Vector3.up * .08f, dt, ref i);
            if (k.waffen.Magazin == 0 || !Ziel && k.waffen.Magazin < 14) i.waffe.laden = true;
            if (v != Vector3.zero)
            {
                var l = Quaternion.Euler(0, -k.Yaw, 0) * v;
                i.laufen = new Vector2(l.x, l.z);
                i.sprinten = l.z > .8f && !Ziel;
                haengt = Flach(hier, alt) < dt * .8f ? haengt + dt : 0;
                if (haengt > 1) { i.springen = true; if (haengt > 1.3f) { haengt = 0; seitwaerts = .5f; } }
                if ((seitwaerts -= dt) > 0) i.laufen.x = 1;
            }
            alt = hier;
            i.waffe.blick = i.blick;
            return i;
        }

        void Suche()
        {
            Gegner best = null;
            float nah = 40;
            foreach (var g in Lage.gegner)
            {
                if (!g || !g.Lebt) continue;
                float d = Flach(g.transform.position, k.transform.position) * (g == Ziel ? .75f : 1);
                if (d < nah && !Physics.Linecast(k.Auge, g.transform.position + Vector3.up * 1.3f, Ebene.WELT, QueryTriggerInteraction.Ignore)) { nah = d; best = g; }
            }
            Ziel = best;
        }
        /// Ort des nächsten aktiven Ziels; bis = Strecke, die noch fehlt
        Vector3 Wohin(Vector3 hier, out ZielWerte ziel, out float bis)
        {
            ziel = null;
            bis = 0;
            float nah = 1e9f;
            var hin = hier;
            foreach (var z in e.Kette.ziele)
            {
                if (z.stand != Zielkette.Stand.Aktiv || z.werte.optional || e.OrtVon(z.werte.ort) is not { } p) continue;
                float d = Flach(p, hier);
                if (d >= nah) continue;
                nah = d;
                hin = p;
                ziel = z.werte;
            }
            if (ziel == null) return hier;
            bool da = e.Nah(ziel) && ziel.typ is "benutzen" or "halten" || ziel.typ == "zeit" && ziel.dann != "erreichen" && nah < 5;
            bis = da ? 0 : nah;
            return hin;
        }
        /// Von sechzehn Richtungen die mit der besten Lücke, ein Stück zum Ziel hin und nicht ans Wasser gedrängt
        Vector3 Luecke(Vector3 hier, Vector3 v, float zug)
        {
            bool eng = false;
            foreach (var g in Lage.gegner) if (g && g.Lebt && Flach(g.transform.position, hier) < 4.5f) eng = true;
            if (!eng) return v;
            var boden = weg.boden;
            float note = float.MinValue;
            var wahl = v;
            for (int i = 0; i < 16; i++)
            {
                var r = new Vector3(Mathf.Sin(i * Mathf.PI / 8), 0, Mathf.Cos(i * Mathf.PI / 8));
                var p = hier + r * 1.8f;
                if (boden.Frei(hier) && !boden.Gerade(hier, p)) continue;
                float n = Vector3.Dot(r, v) * zug - Mathf.Max(0, new Vector2(p.x, p.z).magnitude - 31) * .8f;
                foreach (var g in Lage.gegner)
                    if (g && g.Lebt) n -= Mathf.Max(0, 4.5f - Flach(g.transform.position, p)) + Mathf.Max(0, 3 - Flach(g.transform.position, hier + r * .7f)) * 1.5f;
                if (n > note) { note = n; wahl = r; }
            }
            return wahl;
        }
        float Drehe(Vector3 v, float dt, ref SpielerEingabe i)
        {
            float yaw = Mathf.DeltaAngle(k.Yaw, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg);
            float hoch = -k.Neigung, soll = Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg, max = 420 * dt, zieh = 1 - Mathf.Exp(-dt * 16);
            i.blick = new Vector2(Mathf.Clamp(yaw * zieh, -max, max), Mathf.Clamp((soll - hoch) * zieh, -max, max));
            return Mathf.Abs(yaw) + Mathf.Abs(soll - hoch);
        }
    }
}
