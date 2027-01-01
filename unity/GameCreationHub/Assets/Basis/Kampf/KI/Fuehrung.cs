using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Wer denselben Truppnamen trägt, teilt sich Rollen, Wissen und die Granatensperre
    public class Trupp
    {
        public string name;
        public readonly List<Hirn> alle = new();
        /// im Gefecht
        public readonly List<Hirn> kaempfer = new();
        /// So viele gehörten je dazu, auch Gefallene
        public int groesse;
        public float gerechnet = -9, gegruendet, granateAb, gesehen = -99;
        /// Wo der Spieler zuletzt war und wohin er lief
        public Vector3 letzterOrt, letztesTempo;
        /// Plätze, die der Trupp beim Suchen schon abgelaufen hat
        public readonly Vector3[] besucht = new Vector3[8];
        public int besuche;
    }

    /// Führt alle Gegner einer Szene: Rollen, Zielrechte, Granaten, Rufe und das Rechenbudget. Reine Rechnung ohne Unity-Szene
    public class Fuehrung
    {
        public const int MAX_ZIELENDE = 2;
        const int MAX_WEGE = 2, MAX_SUCHEN = 1;

        public readonly IUmwelt welt;
        public readonly IAusfuehrung hand;
        public readonly DeckungsRaster deckung = new();
        public readonly List<Hirn> alle = new();
        public readonly List<Trupp> trupps = new();
        public GegnerBasis basis = new();
        public Stufe stufe = new();
        /// Auf „leicht“ wirft niemand
        public bool granatenErlaubt = true;
        /// Mit Menschen: Wer allein, verwundet oder in die Enge getrieben ist, kann aufgeben (Hirn.Ergeben)
        public bool aufgebenErlaubt;
        /// Wer zuletzt gefallen ist: Der nächste „mann“-Ruf gilt ihm
        public Hirn gefallener;
        public SpielerBild spieler;
        public float zeit;
        public int gezielte, kaempfende;
        /// So lange sitzt der Spieler schon am selben Fleck (zählt nur im Kampf)
        public float sekInDeckung;
        public Vector3 sitz;

        struct Gefahr { public Vector3 ort; public float bis, radius; }
        readonly Gefahr[] gefahren = new Gefahr[6];
        readonly Rolle[] rollenNeu = new Rolle[64];
        bool sitzDa;
        int wege, suchen, truppZeiger, autoNr, nummer, gefahrNr;
        float granateAb, rufAb, gefechtAb, kampfZuletzt = -99, aufgebenAb;
        Hirn geplant;
        readonly Dictionary<string, float> rufArtAb = new();
        Trupp auto;
        uint saat;

        public Fuehrung(IUmwelt welt, IAusfuehrung hand, uint saat = 7) { this.welt = welt; this.hand = hand; this.saat = saat * 2654435761u | 1; }

        /// 0 … 1, gleicher Seed = gleicher Lauf
        public float Z() { saat ^= saat << 13; saat ^= saat >> 17; saat ^= saat << 5; return (saat & 0xffffff) / 16777216f; }

        public Hirn Stelle(GegnerTyp typ, Vector3 ort, float yaw, in Aufstellung a)
        {
            var h = new Hirn(this, typ, ort, yaw, a, nummer++);
            Trupp t = null;
            if (!string.IsNullOrEmpty(a.trupp))
            {
                foreach (var q in trupps) if (q.name == a.trupp) t = q;
                if (t == null) trupps.Add(t = new Trupp { name = a.trupp, gegruendet = zeit });
            }
            else
            {   // ohne Angabe: wer zusammen aufgestellt wird, zu viert
                if (auto == null || auto.alle.Count >= 4 || zeit - auto.gegruendet > 1 || !trupps.Contains(auto)) trupps.Add(auto = new Trupp { name = "auto" + ++autoNr, gegruendet = zeit });
                t = auto;
            }
            t.alle.Add(h);
            t.groesse++;
            h.trupp = t;
            alle.Add(h);
            if (a.alarm || a.jagt) h.Alarmiere(spieler.ort, .2f + Z() * .5f);
            return h;
        }

        public void Entferne(Hirn h) { h.Loslassen(); alle.Remove(h); h.trupp.alle.Remove(h); h.trupp.kaempfer.Remove(h); if (geplant == h) geplant = null; }

        /// Genau einmal je 1/60 s
        public void Schritt(float dt)
        {
            zeit += dt;
            wege = suchen = gezielte = kaempfende = 0;
            for (int i = 0; i < alle.Count; i++)
            {
                var h = alle[i];
                if (!h.lebt) continue;
                if (h.zieltBis > zeit) gezielte++;
                if (h.ImGefecht) kaempfende++;
            }
            // Ein Gefecht beginnt mit dem Kontakt und endet nach 20 s Ruhe
            if (kaempfende > 0) { if (zeit - kampfZuletzt > RUHE) gefechtAb = zeit; kampfZuletzt = zeit; }
            // Wo der Spieler sich festgesetzt hat: Der Anker wandert erst nach 2,5 m mit
            if (!sitzDa || Taktik.Flach(spieler.ort, sitz) > 2.5f) { sitzDa = true; sitz = spieler.ort; sekInDeckung = 0; }
            else if (kaempfende > 0 && spieler.lebt) sekInDeckung += dt;
            RollenVerteilen();
            for (int i = 0; i < alle.Count; i++) alle[i].Schritt(dt);
        }

        // Reihum ein Trupp je Schritt, jeder alle 2 s
        void RollenVerteilen()
        {
            if (trupps.Count == 0) return;
            truppZeiger = (truppZeiger + 1) % trupps.Count;
            var t = trupps[truppZeiger];
            if (zeit - t.gerechnet < 2) return;
            t.gerechnet = zeit;
            t.kaempfer.Clear();
            Hirn sieht = null;
            for (int i = t.alle.Count - 1; i >= 0; i--)
            {
                var h = t.alle[i];
                if (!h.lebt) { t.alle.RemoveAt(i); continue; }
                if (h.ImGefecht && !h.flieht.HasValue && t.kaempfer.Count < rollenNeu.Length) t.kaempfer.Add(h);
                else h.rolle = Rolle.Keine;
                if (h.sieht) sieht = h;
            }
            if (t.alle.Count == 0) { trupps.RemoveAt(truppZeiger); return; }
            if (t.kaempfer.Count == 0) return;
            // Wer den Spieler sieht, sagt den anderen, wo er ist
            if (sieht != null) foreach (var h in t.kaempfer) if (!h.sieht) h.Merke(spieler.ort);
            Taktik.Rollen(t.kaempfer, spieler.ort, rollenNeu);
            float mx = 0, mz = 0;
            foreach (var h in t.kaempfer) { mx += h.ort.x / t.kaempfer.Count; mz += h.ort.z / t.kaempfer.Count; }
            for (int i = 0; i < t.kaempfer.Count; i++)
            {
                var h = t.kaempfer[i];
                if (rollenNeu[i] != h.rolle) h.NeueRolle(rollenNeu[i], mx, mz);
            }
        }

        // ---------- Rechte und Budget ----------
        /// Höchstens zwei zielen gleichzeitig wirklich (je 2,5–3,5 s, dann 1,2 s Pause); alle anderen halten nur nieder
        public bool DarfZielen(Hirn h)
        {
            if (h.zieltBis > zeit) return true;
            if (h.zieltAb > zeit || gezielte >= MAX_ZIELENDE) return false;
            h.zieltBis = zeit + 2.5f + Z();
            h.zieltAb = h.zieltBis + 1.2f;
            gezielte++;
            return true;
        }
        /// Zielrecht zurückgeben (gefallen, Sicht verloren), damit ein anderer übernimmt
        public void GibZielrecht(Hirn h) { if (h.zieltBis > zeit) { h.zieltBis = zeit; h.zieltAb = zeit + 1.2f; gezielte--; } }
        public bool DarfPlanen() { if (wege >= MAX_WEGE) return false; wege++; return true; }
        public bool DarfSuchen() { if (suchen >= MAX_SUCHEN) return false; suchen++; return true; }

        // ---------- Aufgeben ----------
        /// So lange kämpft jeder erst einmal · nie zwei kurz hintereinander · nie mehr Kniende zugleich
        const float ERST_KAEMPFEN = 15, ABSTAND = 6, RUHE = 20;
        const int MAX_ERGEBENE = 3;
        public bool DarfAufgeben(Hirn h)
        {
            if (geplant != null && geplant != h && geplant.lebt) return false;
            if (zeit < aufgebenAb || zeit - kampfZuletzt > RUHE || zeit - gefechtAb < ERST_KAEMPFEN) return false;
            int n = 0;
            foreach (var q in alle) if (q.Ergeben) n++;
            return n < MAX_ERGEBENE;
        }
        /// Einer ist kurz davor; solange lässt kein anderer die Waffe fallen. null = doch nicht
        public void PlantAufgeben(Hirn h) => geplant = h;
        public void HatAufgegeben(Hirn h)
        {
            geplant = null;
            GibZielrecht(h);
            h.trupp.kaempfer.Remove(h);
            aufgebenAb = zeit + ABSTAND;
            rufAb = zeit + 1.7f; // ihn soll man hören
            hand.Ergib(h);
        }

        // ---------- Granaten ----------
        public bool GranateGesperrt(Hirn h) => !granatenErlaubt || zeit < h.trupp.granateAb || zeit < granateAb;
        public void SperreGranaten(Hirn h) { h.trupp.granateAb = zeit + 12; granateAb = zeit + 5; }
        /// Eine Granate wird dort liegen bleiben: Wer nah steht, rennt weg
        public void MeldeGranate(Vector3 ort, float zuender, float radius = 6.5f)
        {
            gefahren[gefahrNr] = new Gefahr { ort = ort, bis = zeit + zuender + .3f, radius = radius };
            gefahrNr = (gefahrNr + 1) % gefahren.Length;
        }
        public bool Gefahrlos(Vector3 p, out Vector3 ort)
        {
            foreach (var g in gefahren)
                if (g.bis > zeit && Taktik.Flach(p, g.ort) < g.radius && Mathf.Abs(p.y - g.ort.y) < 3) { ort = g.ort; return false; }
            ort = default;
            return true;
        }

        // ---------- Sinne ----------
        /// Lärm: nah genug heißt Alarm (Schuss 60 → 40 m wie im Browser, Explosion → 30 m), weiter weg drehen sie nur den Kopf
        public void Hoere(Vector3 ort, float weite, Seite von)
        {
            if (von == Seite.Gegner) return;
            float alarm = weite >= 80 ? 30 : weite * 2 / 3;
            foreach (var h in alle)
            {
                if (!h.lebt) continue;
                float d = Vector3.Distance(h.ort, ort);
                if (d < alarm) h.Alarmiere(von == Seite.Spieler ? spieler.ort : ort, -1);
                else if (d < weite) h.Horche(ort);
            }
        }
        /// Kugeln, die knapp vorbeigehen, lassen in Deckung gehen und schlechter zielen
        public void KugelFlog(Vector3 a, Vector3 b, Seite von)
        {
            if (von != Seite.Spieler) return;
            var r = b - a;
            float lang = r.magnitude;
            if (lang < .01f) return;
            r *= 1 / lang;
            foreach (var h in alle)
            {
                if (!h.lebt) continue;
                var v = new Vector3(h.ort.x - a.x, h.ort.y + 1.2f - a.y, h.ort.z - a.z);
                float t = Vector3.Dot(v, r);
                // etwas über den Einschlag hinaus: Treffer in die Deckung zählen auch
                if (t < 2 || t > lang + 1.5f || (v - r * t).magnitude > 2.2f) continue;
                h.UnterFeuer(1.6f);
            }
        }
        /// Steht ein Kamerad in der Schusslinie?
        public bool KameradImWeg(Hirn ich, Vector3 von, Vector3 zu)
        {
            var r = zu - von;
            float lang = Taktik.Laenge(r.x, r.z);
            if (lang < 1) return false;
            float rx = r.x / lang, rz = r.z / lang;
            foreach (var h in alle)
            {
                if (h == ich || !h.lebt) continue;
                float vx = h.ort.x - von.x, vz = h.ort.z - von.z, t = vx * rx + vz * rz;
                if (t < .3f || t > lang - .5f || Mathf.Abs(vx * rz - vz * rx) > .45f) continue;
                float hoch = von.y + r.y * t / lang;
                if (hoch < h.ort.y + (h.geduckt ? 1.25f : 1.85f) && hoch > h.ort.y - .1f) return true;
            }
            return false;
        }
        /// Einer ist gefallen: Alle in Hörweite wissen Bescheid, und manchem reicht es. Wer schon aufgegeben hatte, stirbt still
        public void Gefallen(Hirn tot)
        {
            GibZielrecht(tot);
            if (tot.hatAufgegeben) return;
            gefallener = tot;
            Hirn zeuge = null;
            foreach (var h in alle)
            {
                if (h == tot || !h.lebt || h.Ergeben) continue;
                float d = Vector3.Distance(h.ort, tot.ort);
                if (d < 20) h.Alarmiere(spieler.ort, -1);
                if (d < 25) zeuge ??= h;
            }
            if (zeuge != null) Rufe(zeuge, "mann");
            if (!aufgebenErlaubt) return;
            foreach (var h in alle) if (h != tot && h.lebt && Vector3.Distance(h.ort, tot.ort) < 25) h.Erwaege(false);
        }

        // ---------- Rufe ----------
        static readonly Dictionary<string, string[]> TEXTE = new()
        {
            ["kontakt"] = new[] { "Kontakt! Da vorn!", "Rebell, zwölf Uhr!", "Feind in Sicht!" },
            ["feuer"] = new[] { "Ich geb Feuerschutz!", "Haltet ihn unten!", "Unterdrückungsfeuer!" },
            ["flanke"] = new[] { "Ich geh außen rum!", "Komm von der Seite!", "Flankiere!" },
            ["vor"] = new[] { "Vorrücken!", "Ich geh vor!", "Nächste Deckung, los!" },
            ["halten"] = new[] { "Bin getroffen, zieh mich zurück!", "Brauche Deckung!" },
            ["granate"] = new[] { "Granate raus!", "Granate, Achtung!" },
            ["weg"] = new[] { "Granate! Weg hier!", "Runter, Granate!" },
            ["laden"] = new[] { "Lade nach!", "Magazin leer!" },
            ["mann"] = new[] { "Mann am Boden!", "Wir haben einen verloren!" },
            ["weglos"] = new[] { "Wo ist er hin?", "Sichtkontakt verloren!", "Sucht ihn!" },
            ["frei"] = new[] { "Hier ist niemand.", "Alles ruhig. Zurück auf Posten." },
            ["schild"] = new[] { "Schild ist hin!", "Schild gebrochen!" },
        };
        /// Kommandos nacheinander, nicht durcheinander; „weg“ und „granate“ dürfen immer
        public void Rufe(Hirn wer, string art)
        {
            bool eilig = art == "weg" || art == "granate";
            if (!eilig && zeit < rufAb || rufArtAb.TryGetValue(art, out float ab) && zeit < ab) return;
            rufAb = zeit + 1.7f;
            rufArtAb[art] = zeit + (eilig ? 2 : 5);
            var t = TEXTE[art];
            hand.Rufe(wer, art, t[Mathf.Min(t.Length - 1, (int)(Z() * t.Length))]);
        }
    }
}
