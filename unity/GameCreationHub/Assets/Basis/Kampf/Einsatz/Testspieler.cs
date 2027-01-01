using UnityEngine;
using UnityEngine.AI;

namespace Kampf
{
    /// Spielt den Einsatz selbst: läuft zum aktiven Ziel, zielt auf den nächsten sichtbaren Gegner, schießt und lädt nach.
    /// Für die Programm-Probe und die Prüfung im Hub, nicht als Gegner gedacht.
    public class Testspieler
    {
        const float WENDE = 420; // Grad je Sekunde
        readonly Kaempfer k;
        readonly Einsatz e;
        readonly NavMeshPath weg = new();
        int ecke;
        float neuerWeg, haengt, taste, springt, ausweichen, warten;
        bool holen;
        Vector3 alterOrt;
        public Gegner Ziel { get; private set; }
        /// Der Bot läuft, ohne zu schießen (Bilder)
        public bool friedlich;

        public Testspieler(Kaempfer k, Einsatz e) { this.k = k; this.e = e; }

        public SpielerEingabe Denk(float dt)
        {
            var i = new SpielerEingabe();
            Ziel = friedlich ? null : Sichtbar();
            var auge = k.Auge;
            float weit = Ziel ? Vector3.Distance(auge, Zielpunkt(Ziel)) : 99;
            if (Ziel)
            {
                var v = Zielpunkt(Ziel) - auge;
                float rest = Drehe(v, dt, ref i);
                i.waffe.zielen = weit > 7;
                taste += dt;
                if (rest < Mathf.Max(.7f, 14 / weit))
                {
                    i.waffe.feuer = taste % .5f < .34f; // kurze Feuerstöße
                    i.waffe.feuerNeu = taste % .16f < dt;
                }
            }
            if (k.waffen.Magazin == 0 || !Ziel && k.waffen.Magazin < 12) i.waffe.laden = true;
            var stelle = Stelle();
            if (stelle == Platz.Bleib) i.laufen = Vector2.zero; // Hände am Zünder, in der Stellung oder auf den Begleiter warten
            else if (!Ziel || weit > 32 || stelle == Platz.Zurueck) Laufe(dt, Ziel != null, ref i);
            else { ausweichen += dt; i.laufen.x = Mathf.Sin(ausweichen * 1.3f) * .7f; }
            i.benutzen = Benutzt();
            i.waffe.blick = i.blick;
            return i;
        }

        bool Benutzt()
        {
            foreach (var z in e.Kette.ziele) if (z.stand == Zielkette.Stand.Aktiv && z.werte.typ == "benutzen" && e.Nah(z.werte)) return true;
            return false;
        }
        enum Platz { Frei, Bleib, Zurueck }
        /// Muss er wegen des Ziels stehen bleiben oder zurück, auch wenn gerade geschossen wird?
        Platz Stelle()
        {
            var z = e.Kette?.Aktuell?.werte;
            if (z == null || e.OrtVon(z.ort) is not { } ort) return Platz.Frei;
            var hier = k.transform.position;
            switch (z.typ)
            {
                case "benutzen":
                    // Für den Griff nah heran, dann stehen: Wer vor dem Feind ausweicht, verliert den Zünder
                    return Flach(ort - hier).magnitude < z.r * .8f && e.Nah(z) ? Platz.Bleib : Platz.Frei;
                case "halten":
                    float d = Flach(ort - hier).magnitude;
                    return d > z.r * .6f ? Platz.Zurueck : Ziel ? Platz.Frei : d < z.r * .4f ? Platz.Bleib : Platz.Zurueck;
                case "begleiten" when ((Zielkette.IWelt)e).Begleiter(z.wer, out var er):
                    float ab = Vector3.Distance(er, hier);
                    if (ab < 5) { warten = 0; holen = false; }
                    if (ab > 18 || warten > 6) holen = true; // abgehängt oder hängen geblieben: zurück und ihn holen
                    if (holen || Ziel || ab < 7) return Platz.Frei;
                    warten += Time.deltaTime;
                    return Platz.Bleib;
                default: return Platz.Frei;
            }
        }
        static Vector3 Zielpunkt(Gegner g)
        {
            // Beim Schildträger auf den Kopf, sonst auf die Brust
            var kopf = g.koerper && g.koerper.Kopf ? g.koerper.Kopf.position : g.transform.position + Vector3.up * 1.6f;
            return g.typ == "schild" ? kopf : kopf - Vector3.up * .32f;
        }
        Gegner Sichtbar()
        {
            Gegner best = null;
            float nah = 70;
            foreach (var g in Lage.gegner)
            {
                if (!g || !g.Kampffaehig) continue;
                var p = Zielpunkt(g);
                float d = Vector3.Distance(k.Auge, p);
                if (g == Ziel) d *= .7f; // beim Ziel bleiben
                if (d < nah && !Physics.Linecast(k.Auge, p, Ebene.WELT, QueryTriggerInteraction.Ignore)) { nah = d; best = g; }
            }
            return best;
        }
        /// Dreht den Blick in Richtung v, gibt den verbleibenden Winkel zurück
        float Drehe(Vector3 v, float dt, ref SpielerEingabe i)
        {
            float yaw = Mathf.DeltaAngle(k.Yaw, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg);
            float hoch = -k.Neigung, soll = Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg;
            float max = WENDE * dt, zieh = 1 - Mathf.Exp(-dt * 16);
            i.blick = new Vector2(Mathf.Clamp(yaw * zieh, -max, max), Mathf.Clamp((soll - hoch) * zieh, -max, max));
            return Mathf.Abs(yaw) + Mathf.Abs(soll - hoch);
        }

        Vector3? Wohin()
        {
            var z = e.Kette?.Aktuell;
            if (z == null) return null;
            if (z.werte.typ == "ausschalten")
            {
                Vector3? best = null;
                float nah = float.MaxValue;
                foreach (var g in e.Trupp(z.werte.tag))
                {
                    if (!g || !g.Kampffaehig) continue;
                    float d = (g.transform.position - k.transform.position).sqrMagnitude;
                    if (d < nah) { nah = d; best = g.transform.position; }
                }
                if (best != null) return best;
            }
            if (holen && z.werte.typ == "begleiten" && ((Zielkette.IWelt)e).Begleiter(z.werte.wer, out var er)) return er;
            return e.OrtVon(z.werte.ort);
        }
        void Laufe(float dt, bool kaempft, ref SpielerEingabe i)
        {
            if (Wohin() is not { } ziel) return;
            neuerWeg -= dt;
            if (neuerWeg <= 0) { neuerWeg = .8f; Plane(ziel); }
            var hier = k.transform.position;
            var punkt = ziel;
            if (weg.status != NavMeshPathStatus.PathInvalid && weg.corners.Length > 1)
            {
                while (ecke < weg.corners.Length - 1 && Flach(weg.corners[ecke] - hier).magnitude < .28f && Mathf.Abs(weg.corners[ecke].y - hier.y) < 1.2f) ecke++;
                punkt = weg.corners[ecke];
            }
            var v = Flach(punkt - hier);
            if (!kaempft) Drehe(v + Vector3.up * -.1f, dt, ref i);
            var lokal = Quaternion.Euler(0, -k.Yaw, 0) * v.normalized;
            i.laufen = new Vector2(lokal.x, lokal.z);
            i.sprinten = !kaempft && lokal.z > .9f && v.magnitude > 3;
            // Hängt er fest, springt oder steigt er drüber
            haengt = Flach(hier - alterOrt).magnitude < dt * 1.2f ? haengt + dt : 0;
            alterOrt = hier;
            if (haengt > .7f)
            {
                // Erst zurück und zur Seite (Türrahmen, Geländer), jedes zweite Mal springen
                if (fest % 2 == 0) { loest = .45f; seite = -seite; } else springt = .25f;
                haengt = 0; neuerWeg = 0;
                if (++fest <= 12) Debug.Log($"BOT hängt bei {hier:0.00}, will nach {punkt:0.00} (Ecke {ecke}/{weg.corners.Length}, {weg.status}, Ziel {ziel:0.0}): {Davor(v)}");
            }
            loest -= dt;
            if (loest > 0) { i.laufen = new Vector2(seite * .8f, -1); i.sprinten = false; }
            springt -= dt;
            i.springen = springt > 0;
        }
        int fest;
        float loest, seite = 1;
        /// Was steht im Weg? Fürs Protokoll
        string Davor(Vector3 v)
        {
            var p = k.transform.position;
            var namen = new System.Collections.Generic.List<string>();
            foreach (var t in Physics.CapsuleCastAll(p + Vector3.up * .5f, p + Vector3.up * 1.4f, .3f, v.normalized, .5f, ~0, QueryTriggerInteraction.Ignore))
                if (!t.collider.transform.IsChildOf(k.transform)) namen.Add($"{t.collider.name} {t.collider.bounds.center:0.0}/{t.collider.bounds.size:0.0}");
            return string.Join(", ", namen);
        }
        void Plane(Vector3 ziel)
        {
            ecke = 1;
            var von = NavMesh.SamplePosition(k.transform.position, out var a, 2, NavMesh.AllAreas) ? a.position : k.transform.position;
            var nach = NavMesh.SamplePosition(ziel, out var b, 4, NavMesh.AllAreas) ? b.position : ziel;
            NavMesh.CalculatePath(von, nach, NavMesh.AllAreas, weg);
        }
        static Vector3 Flach(Vector3 v) => new(v.x, 0, v.z);
    }
}
