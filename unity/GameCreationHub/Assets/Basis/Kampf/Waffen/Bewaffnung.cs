using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Kampf
{
    /// Waffen des Spielers: verbindet Schusslogik (WaffenLogik), Bild (EgoAnsicht), Kugeln (Ballistik), Wirkung und Klang.
    /// Der Spieler ruft je Bild Zeige() auf, addiert Rueckstoss() auf den Blick und nimmt Sichtfeld() für die Kamera
    public class Bewaffnung : MonoBehaviour
    {
        const float NAHKAMPF = 1.9f,
            MESSER_SCHADEN = 60,
            MESSER_PAUSE = .7f;

        public WaffenWerte Aktiv => logik?.s?.w;
        public int Magazin => logik != null && logik.waffen.Count > 0 ? logik.V.magazin : 0;
        public int Reserve => logik != null && logik.waffen.Count > 0 ? logik.V.reserve : 0;
        public int Granaten => logik != null && logik.vorrat.TryGetValue("granate", out var v) && logik.waffen.Contains("granate") ? v.magazin + v.reserve : 0;
        public string Modus => logik != null && logik.waffen.Count > 0 ? logik.Modus : "";

        /// 0 Hüfte … 1 im Visier (weich)
        public float Zielen01 => logik == null ? 0 : logik.zielen * logik.zielen * (3 - 2 * logik.zielen);

        /// Halber Öffnungswinkel der Streuung in rad, fürs Fadenkreuz
        public float Streuung { get; private set; }
        public float Mobilitaet => logik?.s?.w.mobility ?? 1;

        /// Zum Anzeigen: Nachladen 0…1, Blick durchs Fernrohr, Kopfneigen beim Schuss (Grad)
        public float Lade01 => logik?.Lade01 ?? 0;
        public bool ImFernrohr => ansicht && ansicht.ImFernrohr;
        public float Neigung => ansicht ? ansicht.r.neigung : 0;
        public IReadOnlyList<string> Waffen => logik?.waffen;
        public event Action<Treffer, bool> HatGetroffen;

        WaffenLogik logik;
        EgoAnsicht ansicht;
        Camera kamera;
        ISpieler spieler;
        readonly Dictionary<string, HashSet<string>> aufsaetze = new();
        Dictionary<string, AufsatzWerte> aufsatzWerte = new();
        readonly Dictionary<string, JObject> roh = new();
        readonly Dictionary<string, WaffenStand> stand = new();
        readonly System.Random zufall = new(29);
        Vector3 tempo;
        bool boden,
            geduckt;
        float messerPause;

        public void Starte(Camera augen, ISpieler wer, IEnumerable<string> waffen, IDictionary<string, HashSet<string>> auf)
        {
            kamera = augen;
            spieler = wer;
            roh.Clear();
            stand.Clear();
            aufsaetze.Clear();
            foreach (JObject o in JArray.Parse(KampfDaten.eins.waffen.text))
                roh[(string)o["Name"]] = o;
            aufsatzWerte = WaffenStand.LiesAufsaetze(KampfDaten.eins.aufsaetze.text);
            if (auf != null)
                foreach (var (id, menge) in auf)
                    aufsaetze[id] = new HashSet<string>(menge);
            _ = Wirkung.Eins;
            _ = WaffenKlang.Eins;
            _ = Geschosse.Eins;
            if (ansicht)
                Destroy(ansicht.gameObject);
            ansicht = EgoAnsicht.Baue(augen);
            logik = new WaffenLogik(Environment.TickCount) { werte = Stand };
            logik.schuss = Schiesse;
            logik.wurf = Wirf;
            logik.gewechselt = () =>
            {
                ansicht.Zeig(logik.Id, logik.s);
                Klang("wechsel", .5f);
            };
            logik.leer = () => Klang("leer", .5f);
            logik.marke = Marke;
            Tausche(waffen);
        }

        public void Tausche(IEnumerable<string> waffen)
        {
            if (logik == null)
                return;
            logik.Setze(waffen);
            foreach (var id in logik.waffen)
                ansicht.Lade(id);
            if (logik.waffen.Count > 0)
            {
                ansicht.Zeig(logik.Id, logik.s);
                logik.wechsel = WaffenLogik.WECHSEL;
            }
        }

        public void Aufsatz(string waffe, string aufsatz, bool an)
        {
            if (!aufsaetze.TryGetValue(waffe, out var l))
                aufsaetze[waffe] = l = new HashSet<string>(WaffenStand.Werk(waffe));
            if (an && aufsatzWerte.TryGetValue(aufsatz, out var a)) // je Einbauplatz nur einer
                l.RemoveWhere(x => aufsatzWerte.TryGetValue(x, out var b) && WaffenStand.Platz(b) == WaffenStand.Platz(a));
            if (an)
                l.Add(aufsatz);
            else
                l.Remove(aufsatz);
            stand.Remove(waffe);
            if (logik == null || !logik.waffen.Contains(waffe))
                return;
            logik.Neu();
            if (logik.Id == waffe)
                ansicht.Zeig(waffe, logik.s);
        }

        public void Munition(float anteil)
        {
            if (logik == null)
                return;
            logik.Munition(anteil);
            Klang("griff", .6f);
        }

        public float Sichtfeld(float basis) => logik?.s == null || logik.s.w.type == "grenade" ? basis : Mathf.Lerp(basis, Mathf.Min(basis, logik.s.w.fov), Zielen01);

        public Vector2 Rueckstoss() => logik?.NimmRueckstoss() ?? default;

        /// Werte samt Aufsätzen; ohne eigene Wahl gelten die Aufsätze ab Werk
        WaffenStand Stand(string id)
        {
            if (stand.TryGetValue(id, out var s))
                return s;
            if (!KampfDaten.Waffen.TryGetValue(id, out var w))
            {
                Debug.LogWarning("WAFFEN unbekannt: " + id);
                return null;
            }
            roh.TryGetValue(id, out var j);
            IEnumerable<string> l = aufsaetze.TryGetValue(id, out var a) ? a : WaffenStand.Werk(id);
            return stand[id] = WaffenStand.Rechne(w, j, l, aufsatzWerte);
        }

        public void Zeige(WaffenEingabe e, Vector3 v, bool amBoden, bool rennt, bool hockt, float dt)
        {
            if (logik == null || logik.waffen.Count == 0 || dt <= 0)
                return;
            tempo = v;
            boden = amBoden;
            geduckt = hockt;
            messerPause -= dt;
            var k = kamera.transform;
            bool lebt = spieler == null || spieler.Lebt;
            if (!lebt)
                e = default;
            float wand = Physics.Raycast(k.position, k.forward, out var h, 1.2f, Ebene.WELT, QueryTriggerInteraction.Ignore)
                ? Mathf.Clamp01((.95f - h.distance) / .6f)
                : 0;
            if (e.messer && messerPause <= 0)
                Messer();
            logik.Schritt(e, hockt, ansicht.r.Zurueck > .35f, dt);
            var flach = new Vector3(v.x, 0, v.z);
            float t = flach.magnitude;
            Streuung = logik.Streuung(t, amBoden, hockt);
            var a = logik.V;
            ansicht.Zeichne(
                new EgoLage
                {
                    zielen = logik.zielen,
                    lade = logik.Lade01,
                    laedt = logik.Laedt,
                    einzeln = logik.s.w.perShell,
                    wechsel = logik.wechsel,
                    pumpe = logik.Pumpe01,
                    munition = a.magazin,
                    granateHoch = logik.granateGehalten,
                    tempoSeite = Vector3.Dot(flach, k.right),
                    tempoHoch = v.y,
                    tempoFlach = t,
                    boden = amBoden,
                    rennt = rennt && !e.feuer && logik.zielen < .3f && !logik.Laedt,
                    wand = wand,
                    blick = e.blick,
                },
                dt
            );
        }

        // ---------- Schuss ----------
        Vector3 Ziel(float streuung)
        {
            float a = (float)zufall.NextDouble() * Mathf.PI * 2,
                r = Mathf.Sqrt((float)zufall.NextDouble()) * streuung;
            var k = kamera.transform;
            return (k.forward + k.right * (Mathf.Cos(a) * r) + k.up * (Mathf.Sin(a) * r)).normalized;
        }

        void Schiesse()
        {
            var s = logik.s;
            var k = kamera.transform;
            float streuung = logik.Streuung(new Vector3(tempo.x, 0, tempo.z).magnitude, boden, geduckt);
            var muendung = ansicht.Muendung;
            if (s.w.type == "rocket")
                Geschosse.Eins.Rakete(Frei(muendung), Ziel(streuung), s, Seite.Spieler);
            else
            {
                Ballistik.autoFaktor = s.auto;
                float alt = s.w.spread;
                if (s.w.pellets > 1)
                    s.w.spread = streuung;
                Schuss.Feuere(k.position, s.w.pellets > 1 ? k.forward : Ziel(streuung), s.w, 1, Seite.Spieler, muendung);
                s.w.spread = alt;
                Ballistik.autoFaktor = 1;
            }
            ansicht.Feuer(tempo);
            WaffenKlang.Eins.Schuss(s.w.sound, s.leise, k.position, true);
            Lage.Laut(k.position, s.leise ? 14 : 60 * Mathf.Min(1.25f, s.laut), Seite.Spieler);
            spieler?.Wackle(
                s.w.type == "rocket" ? .12f
                : s.w.pellets > 1 ? .08f
                : .02f
            );
            if (s.w.modes[0] is "pump" or "bolt")
            {
                Klang(s.w.modes[0] == "pump" ? "pumpe" : "kammer", .6f, .2f);
                Invoke(nameof(Huelse), s.w.modes[0] == "pump" ? .3f : .42f);
            }
            else if (s.w.type == "hitscan")
                Huelse();
        }

        void Huelse()
        {
            if (logik?.s == null || !ansicht)
                return;
            var k = kamera.transform;
            Wirkung.Eins.Huelse(ansicht.Auswurf, k.right, k.forward, tempo, logik.s.w.sound);
        }

        /// Steckt die Mündung hinter einer Wand, startet das Geschoss vor ihr
        Vector3 Frei(Vector3 p)
        {
            var a = kamera.transform.position;
            return Physics.Linecast(a, p, out var h, Ebene.WELT, QueryTriggerInteraction.Ignore) ? h.point - (p - a).normalized * .1f : p;
        }

        void Wirf(bool links)
        {
            var k = kamera.transform;
            var w = Stand("granate").w;
            var d = (k.forward + k.up * .12f).normalized;
            var von = Frei(k.position + d * .5f + (links ? k.right * -.15f : k.right * .1f));
            Schuss.Granate?.Invoke(von, d * (w.wurf > 0 ? w.wurf : 17) + new Vector3(tempo.x, 0, tempo.z) * .5f, w.fuse > 0 ? w.fuse : 2.4f, Seite.Spieler);
            ansicht.r.Wirf(links);
        }

        /// Schlag mit der Waffe
        void Messer()
        {
            messerPause = MESSER_PAUSE;
            ansicht.r.Stoss(-1.6f);
            Klang("messer", .7f);
            var k = kamera.transform;
            if (!Physics.SphereCast(k.position, .18f, k.forward, out var h, NAHKAMPF, Ebene.SCHUSS, QueryTriggerInteraction.Collide))
                return;
            bool zone = h.collider.TryGetComponent<Trefferzone>(out var z);
            var ziel = zone ? z.Ziel : h.collider.GetComponentInParent<ITreffbar>();
            if (zone && (ziel == null || ziel.Seite == Seite.Spieler))
                return;
            Wirkung.Eins.Einschlag(
                h.point,
                h.normal,
                zone && z.zone != Zone.Schild ? Grund.Mensch
                    : zone ? Grund.Metall
                    : Untergrund.Von(h),
                k.forward,
                false,
                null,
                true
            );
            if (ziel == null || !ziel.Lebt)
                return;
            var t = new Treffer
            {
                schaden = MESSER_SCHADEN,
                ort = h.point,
                richtung = k.forward,
                normale = h.normal,
                zone = zone ? z.zone : Zone.Rumpf,
                von = Seite.Spieler,
                waffe = "messer",
                wucht = 45,
            };
            t.schaden = ziel.Treffe(t);
            Melde(t, !ziel.Lebt);
        }

        void Melde(Treffer t, bool tot)
        {
            if (t.von != Seite.Spieler)
                return;
            HatGetroffen?.Invoke(t, tot);
            if (KampfDaten.Menschen != null)
                return; // kein Belohnungston für einen Menschen
            Klang(
                tot ? "tot"
                    : t.zone == Zone.Kopf ? "kopf"
                    : "treffer",
                .35f
            );
        }

        void OnEnable() => Ballistik.Getroffen += Melde;

        void OnDisable() => Ballistik.Getroffen -= Melde;

        void Marke(int nr)
        {
            var id = logik.Id;
            float k =
                id is "pistole" or "mp" ? 1.25f
                : id is "mg" or "raketenwerfer" ? .7f
                : id is "scharfschuetze" or "dmr" ? .85f
                : 1; // schwere Waffen klingen tiefer
            float ladezeit = logik.s.w.reload; // eigene Handgriffe, Zeiten wie in EgoRechnung
            switch (id, nr)
            {
                case ("mg", 0):
                    Klang("deckelauf", .55f);
                    Klang("raus", .55f, .12f * ladezeit, k);
                    return;
                case ("mg", 2):
                    Klang("deckelzu", .6f);
                    return;
                case ("raketenwerfer", 0):
                    Klang("griff", .5f, 0, k);
                    return;
                case ("raketenwerfer", 1):
                    Klang("einschub", .6f);
                    return;
                case ("scharfschuetze", 1):
                    Klang("rein", .55f, 0, k);
                    Klang("kammer", .55f, .16f * ladezeit, k);
                    return;
                case ("scharfschuetze", 2):
                    return; // steckt schon im Repetieren
            }
            Klang(
                nr switch
                {
                    -1 => "griff",
                    0 => "raus",
                    1 => "rein",
                    2 => "spannen",
                    _ => "patrone",
                },
                .55f,
                0,
                k
            );
        }

        static void Klang(string n, float laut, float ab = 0, float hoehe = 1) => WaffenKlang.Eins.Spiele(n, null, laut, ab, hoehe);

        void OnDestroy()
        {
            if (ansicht)
                Destroy(ansicht.gameObject);
        }
    }
}
