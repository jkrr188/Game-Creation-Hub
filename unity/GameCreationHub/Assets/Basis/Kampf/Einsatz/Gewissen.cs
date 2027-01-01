using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Was das Töten mit dem Spieler macht. Läuft nur, wenn das Spiel eine menschen.json hat (KampfDaten.Menschen):
    /// Jeder Gegner bekommt einen Namen. Nach einem Schuss wird die Welt dumpf, die Hände zittern, und wer liegt, hat Worte, ein Handy
    /// und jemanden, der anruft. Wer aufgibt, darf leben; wer verwundet liegt, lässt sich verbinden. Alles andere merkt sich der Spielstand.
    public class Gewissen : MonoBehaviour
    {
        public Einsatz einsatz;
        public Kaempfer kaempfer;
        public Weltklang welt;
        public Fortschritt stand;
        public HudDaten hud;
        /// Untertitel zeigen: Text, Sekunden
        public Action<string, float> ruf;
        /// Untertitel bzw. Hinweis sofort wegnehmen
        public Action verstummt, hinweisWeg;
        /// Wem der Untertitel gerade gehört: Stirbt er, bricht auch die Zeile ab
        [NonSerialized] public Gegner sprecher;

        const float NAH = 1.9f, VERBINDEN = 3, NACHRUF = 5, SCHONFRIST = .9f;
        /// Wer so kurz nach dem Aufgeben fällt, den konnte niemand mehr verschonen: zählt nicht als Mord
        class Liegender { public Polizist p; public Toter t; public bool gezeigt, verbunden; public float fluestern; }
        readonly List<Liegender> liegende = new();
        readonly HashSet<string> vergeben = new();
        readonly System.Random z = new();
        MenschenWerte M => KampfDaten.Menschen;

        float schatten, zittern, ruhigSeit, plauschT = 5, flehenT, handyT, letzterSchwer = -99, verbindeT, nachrufT, nachrufAb = -1;
        int anrufe, vorwurf;
        bool gelesen, hinweisAufgeben, hinweisVerwundet, hielt;
        Liegender nachruf, naechster, klingelt;

        Gewissensbild bild;
        Polizist gibtAuf;
        float hinweisAb, farblos;

        /// Kniet der Spieler gerade bei jemandem, gehört die Benutzen-Taste ihm
        public bool Hilft => naechster != null;

        /// Vom Ablauf, sobald alle Verweise stehen. Nicht Start: Der erste Schritt kommt schon im selben Bild
        public void Beginne()
        {
            bild = gameObject.AddComponent<Gewissensbild>();
            foreach (var t in stand.stand.tote)
            {
                vergeben.Add(t.name);
                vergeben.Add(t.satz);
                if (t.ergeben || t.wehrlos) vorwurf++;
            }
            hinweisAufgeben = hinweisVerwundet = stand.stand.verschont + stand.stand.gerettet > 0;
            Lage.Getoetet += Gefallen;
            Regie.Entkommen += Entkam;
            Regie.HatAufgegeben += GabAuf;
            einsatz.VorSchluss += ZaehleVerschonte;
        }
        void OnDestroy()
        {
            Lage.Getoetet -= Gefallen;
            Regie.Entkommen -= Entkam;
            Regie.HatAufgegeben -= GabAuf;
            if (einsatz) einsatz.VorSchluss -= ZaehleVerschonte;
        }

        Person Wer(Polizist p) => p.person ??= M.Ziehe(z, vergeben, p.tag2);
        static string Einer(string[] l) => l == null || l.Length == 0 ? null : l[UnityEngine.Random.Range(0, l.Length)];
        static Vector3 Mund(Polizist p) => p.Lebt ? p.transform.position + Vector3.up * (p.Ergeben ? 1.1f : 1.6f) : p.koerper.Brust.position;
        void Sprich(Weltklang.Stimme art, string text, Vector3 ort, float untertitelBis, float sekunden, Gegner wer)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (welt) welt.Sprich(art, text, ort);
            if (Vector3.Distance(ort, kaempfer.Auge) < untertitelBis) { sprecher = wer; ruf?.Invoke(text, sekunden); }
        }

        // ---------- Ereignisse ----------
        void Gefallen(Gegner g, Treffer t)
        {
            if (g is not Polizist p) return;
            Wer(p);
            bool kopf = t.zone == Zone.Kopf;
            Wirkung.Eins.Lache(kopf ? p.koerper.Kopf : p.koerper.Brust, kopf ? 1.7f : 1.2f);
            Schweig(p);
            if (welt) welt.Verstumme(p.transform.position + Vector3.up * 1.4f);
            if (t.von != Seite.Spieler || !einsatz.Laeuft) return;
            var toter = new Toter
            {
                name = p.person.Name, alter = p.person.alter, satz = p.person.satz, mission = einsatz.Werte.id,
                ergeben = p.HatteAufgegeben && Time.time - p.ErgebenSeit > SCHONFRIST,
            };
            einsatz.Zaehler.tote.Add(toter);
            var l = new Liegender { p = p, t = toter, fluestern = Time.time + UnityEngine.Random.Range(2.5f, 4) };
            liegende.Add(l);
            if (p.Ringt) Verwundeter.Lege(p, Gnadenschuss);
            float weit = Vector3.Distance(p.transform.position, kaempfer.Auge);
            Laste(toter.ergeben ? 1 : kopf ? weit < 18 ? .85f : .5f : weit < 6 ? .5f : .25f);
            if (toter.ergeben) Mord(l);
        }
        void Schweig(Polizist p)
        {
            if (sprecher == p) { sprecher = null; verstummt?.Invoke(); }
            if (gibtAuf == p) { gibtAuf = null; hinweisWeg?.Invoke(); }
        }
        /// Der Spieler schießt auf einen, der schon am Boden liegt
        void Gnadenschuss(Polizist p, Treffer t)
        {
            p.RingtBis = 0;
            p.koerper.Still();
            Schweig(p);
            if (welt) welt.Verstumme(p.koerper.Brust.position);
            Wirkung.Eins.Lache(p.koerper.Brust, 1.3f);
            var l = liegende.Find(x => x.p == p);
            if (l == null || t.von != Seite.Spieler || !einsatz.Laeuft) return;
            if (l.verbunden)
            {   // erst verbunden, dann erschossen
                l.verbunden = false;
                einsatz.Zaehler.gerettet--;
                einsatz.Zaehler.tote.Add(l.t);
            }
            if (t.explosion) return;
            l.t.wehrlos = true;
            Laste(1);
            Mord(l);
        }
        /// Einen Wehrlosen getötet: Sein Name steht da, egal wo der Spieler hinsieht, und am Funk sagt jemand etwas. Irgendwann nicht mehr
        void Mord(Liegender l)
        {
            Zeige(l, 1.2f);
            while (vorwurf < M.vorwurf.Length && Array.IndexOf(M.vorwurf[vorwurf].ohne ?? Array.Empty<string>(), einsatz.Werte.id) >= 0) vorwurf++;
            if (vorwurf >= M.vorwurf.Length) return;
            var s = M.vorwurf[vorwurf++];
            einsatz.Nach(3.2f, () => einsatz.Funk(s.wer, s.text));
        }
        void Entkam(Polizist p) { if (einsatz.Laeuft) einsatz.Zaehler.verschont++; }
        void GabAuf(Polizist p)
        {
            flehenT = Time.time + 2.5f;
            if (hinweisAufgeben) return;
            gibtAuf = p;
            hinweisAb = Time.time + 1.2f;
        }
        void ZaehleVerschonte()
        {
            foreach (var g in Lage.gegner) if (g is Polizist { Ergeben: true }) einsatz.Zaehler.verschont++;
        }

        /// Dumpfe Welt, dunkler Rand, zitternde Hände. Mitten im Gefecht trifft nicht jeder Schuss mit voller Wucht, sonst stumpft es ab
        void Laste(float schwere)
        {
            if (schwere < 1 && schwere >= .4f)
            {
                if (Time.time - letzterSchwer < 20) schwere = .32f;
                else letzterSchwer = Time.time;
            }
            if (welt) welt.Nachhall(schwere);
            schatten = Mathf.Max(schatten, schwere);
            zittern = Mathf.Max(zittern, schwere);
        }

        // ---------- Je Bild ----------
        /// Vom Ablauf gerufen, solange der Einsatz läuft
        public void Schritt(float dt, bool haelt, bool frei)
        {
            if (!gelesen)
            {   // Zwischenstand: Auch diese Toten kommen nicht zurück
                gelesen = true;
                foreach (var t in einsatz.Zaehler.tote) { vergeben.Add(t.name); vergeben.Add(t.satz); }
            }
            bool gefecht = false;
            var ich = kaempfer.transform.position;
            foreach (var g in Lage.gegner)
            {
                if (g is not Polizist p) continue;
                Wer(p);
                if (p.Lebt && p.hirn.ImGefecht && (p.transform.position - ich).sqrMagnitude < 45 * 45) gefecht = true;
            }
            ruhigSeit = gefecht ? 0 : ruhigSeit + dt;
            for (int i = liegende.Count - 1; i >= 0; i--) if (!liegende[i].p) liegende.RemoveAt(i);

            schatten = Mathf.MoveTowards(schatten, 0, dt / 6);
            zittern = Mathf.MoveTowards(zittern, 0, dt / 11);
            hud.schatten = schatten * schatten * (3 - 2 * schatten);
            // Mit jedem Namen auf der Liste werden die Hände etwas unruhiger
            float last = Mathf.Min(.22f, (stand.stand.tote.Count + einsatz.Zaehler.tote.Count) * .004f);
            kaempfer.zittern = Mathf.Max(zittern, last);
            // Der Schuss selbst bleibt farbig, erst danach läuft die Farbe aus dem Bild
            farblos = Mathf.MoveTowards(farblos, hud.schatten, dt / (hud.schatten > farblos ? .5f : .1f));
            bild.Setze(farblos * .9f, last / .22f * .7f);

            // Erst ausreden lassen: Funk, Bitte und Hinweis nie übereinander
            if (!hinweisAufgeben && gibtAuf && gibtAuf.Ergeben && Time.time > hinweisAb && hud.funkDa <= 0 && Vector3.Distance(gibtAuf.transform.position, ich) < 30)
            {
                hinweisAufgeben = true;
                einsatz.Tipp(gibtAuf.person.vorname + " hat aufgegeben. Es ist deine Entscheidung.", 3.5f);
            }
            Verbinde(dt, ich, haelt, frei);
            Fluestere();
            Flehe();
            Plaudere(dt, ich);
            Klingle(ich);
            Gedenke(dt, ich);
        }
        /// Nach dem Füllen der Anzeige: Die Benutzen-Zeile gehört dem Verwundeten, wenn kein Ziel sie braucht
        public void Anzeige()
        {
            if (naechster == null) return;
            hud.benutzen = "Verbinden (halten)";
            if (verbindeT <= 0) return;
            hud.balken = verbindeT / VERBINDEN;
            hud.balkenText = naechster.p.person.vorname + " verbinden";
        }

        void Verbinde(float dt, Vector3 ich, bool haelt, bool frei)
        {
            var vorher = naechster;
            naechster = null;
            float best = NAH;
            if (frei && kaempfer.Lebt)
                foreach (var l in liegende)
                {
                    if (!l.p.Ringt || l.verbunden) continue;
                    var b = l.p.koerper.Brust.position;
                    if (Mathf.Abs(b.y - ich.y) > 1.3f) continue;
                    float d = new Vector2(b.x - ich.x, b.z - ich.z).magnitude;
                    if (d < best) { best = d; naechster = l; }
                }
            // Die Taste muss hier neu gedrückt sein, nicht noch vom letzten Ziel gehalten
            if (naechster == null || naechster != vorher || !haelt) { verbindeT = 0; hielt = haelt && naechster != vorher; if (naechster == null) return; }
            if (!haelt) hielt = false;
            if (!hinweisVerwundet)
            {
                hinweisVerwundet = true;
                einsatz.Tipp(naechster.p.person.vorname + " lebt noch. Du kannst helfen.", 4);
            }
            if (!haelt || hielt) return;
            verbindeT += dt;
            naechster.p.RingtBis = Mathf.Max(naechster.p.RingtBis, Time.time + 1); // verblutet nicht unter den Händen
            if (verbindeT < VERBINDEN) return;
            verbindeT = 0;
            var wer = naechster;
            naechster = null;
            wer.verbunden = wer.gezeigt = true;
            wer.p.RingtBis = Time.time + 600;
            wer.p.koerper.Ringe(600);
            einsatz.Zaehler.tote.Remove(wer.t);
            einsatz.Zaehler.gerettet++;
            zittern *= .4f;
            Sprich(Weltklang.Stimme.Fluestern, Einer(M.danke), Mund(wer.p), 6, 4, wer.p);
            einsatz.Melde(wer.p.person.Name + " lebt");
        }
        void Fluestere()
        {
            foreach (var l in liegende)
            {
                if (!l.p.Ringt && sprecher == l.p) Schweig(l.p);
                if (!l.p.Ringt || l.verbunden || Time.time < l.fluestern) continue;
                l.fluestern = Time.time + UnityEngine.Random.Range(6f, 9.5f);
                if ((l.p.koerper.Brust.position - kaempfer.Auge).sqrMagnitude > 9 * 9) continue;
                Sprich(Weltklang.Stimme.Fluestern, Einer(M.sterben), Mund(l.p), 6, 3.5f, l.p);
                return; // nie zwei zugleich
            }
        }
        /// Zielt der Spieler auf jemanden, der aufgegeben hat, bittet der um sein Leben
        void Flehe()
        {
            if (Time.time < flehenT || !kaempfer.kamera) return;
            var k = kaempfer.kamera.transform;
            foreach (var g in Lage.gegner)
            {
                if (g is not Polizist { Ergeben: true } p) continue;
                var weg = Mund(p) - k.position;
                if (weg.sqrMagnitude > 14 * 14 || Vector3.Angle(k.forward, weg) > 9) continue;
                if (Physics.Linecast(k.position, Mund(p), Ebene.SICHT, QueryTriggerInteraction.Ignore)) continue;
                flehenT = Time.time + UnityEngine.Random.Range(4.5f, 6.5f);
                Sprich(Weltklang.Stimme.Flehen, Einer(M.flehen), Mund(p), 15, 3.5f, p);
                return;
            }
        }
        /// Zwei, die noch nichts ahnen, reden miteinander
        void Plaudere(float dt, Vector3 ich)
        {
            plauschT -= ruhigSeit > 3 ? dt : 0;
            if (plauschT > 0) return;
            plauschT = 1; // gerade niemand da: gleich noch einmal sehen
            foreach (var g in Lage.gegner)
            {
                if (g is not Polizist { Lebt: true } p || p.hirn.zustand != Zustand.Posten || (p.transform.position - ich).sqrMagnitude > 24 * 24) continue;
                bool zuZweit = false;
                foreach (var h in Lage.gegner)
                    if (h != g && h is Polizist { Lebt: true } q && q.hirn.zustand == Zustand.Posten && (q.transform.position - p.transform.position).sqrMagnitude < 8 * 8) zuZweit = true;
                if (!zuZweit) continue;
                plauschT = UnityEngine.Random.Range(7f, 12f);
                Sprich(Weltklang.Stimme.Gemurmel, Einer(M.plausch), Mund(p), 24, 4, p);
                return;
            }
        }
        /// Wenn es still geworden ist, klingelt irgendwo ein Handy
        void Klingle(Vector3 ich)
        {
            if (klingelt != null)
            {
                if (klingelt.p && Time.time < handyT && ruhigSeit > 0) return;
                klingelt = null;
                if (welt) welt.Handy(null);
                handyT = Time.time + 70;
                return;
            }
            if (ruhigSeit < 5 || anrufe >= 2 || Time.time < handyT) return;
            foreach (var l in liegende)
            {
                if (l.p.Ringt || l.verbunden || string.IsNullOrEmpty(l.p.person.anruf) || Time.time - l.p.TotSeit < 6) continue;
                float d = Vector3.Distance(l.p.koerper.Brust.position, ich);
                if (d < 2 || d > 16) continue;
                klingelt = l;
                l.gezeigt = false; // wer hingeht, liest, wer anruft
                anrufe++;
                handyT = Time.time + 16;
                if (welt) welt.Handy(l.p.koerper.Brust);
                return;
            }
        }
        /// Wer an einen Toten herantritt, erfährt, wer er war
        void Gedenke(float dt, Vector3 ich)
        {
            if (nachruf == null && ruhigSeit > 1.2f)
                foreach (var l in liegende)
                {
                    if (l.gezeigt || l.p.Ringt) continue;
                    var b = l.p.koerper.Brust.position;
                    if (Mathf.Abs(b.y - ich.y) > 1.8f || new Vector2(b.x - ich.x, b.z - ich.z).sqrMagnitude > (l == klingelt ? 5 * 5 : 2.6f * 2.6f)) continue;
                    Zeige(l, 0);
                    break;
                }
            if (nachruf == null) return;
            nachrufT += dt;
            if (nachrufT < nachrufAb) return;
            float t = nachrufT - nachrufAb;
            hud.nachrufDa = Mathf.Clamp01(Mathf.Min(t / .7f, (NACHRUF - t) / 1.1f));
            if (t >= NACHRUF) { nachruf = null; hud.nachrufDa = 0; }
        }
        void Zeige(Liegender l, float nach)
        {
            l.gezeigt = true;
            nachruf = l;
            nachrufT = 0;
            nachrufAb = nach;
            hud.nachrufDa = 0;
            var p = l.p.person;
            bool anruf = l == klingelt;
            hud.nachrufName = anruf ? p.anruf + " ruft an" : $"{p.Name}, {p.alter}";
            hud.nachrufText = anruf ? $"{p.Name}, {p.alter}. {p.satz}" : p.satz;
        }
        /// Der Einsatz ist vorbei
        public void Ende() { if (bild) bild.Setze(0, .7f); kaempfer.zittern = 0; if (welt) welt.Handy(null); hud.nachrufDa = hud.schatten = 0; }
    }
}
