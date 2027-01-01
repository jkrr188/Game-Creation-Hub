using UnityEngine;
using static Kampf.Taktik;

namespace Kampf
{
    /// Gefallen = gerade erwischt (am Boden oder tot) · Verblutet · Hingerichtet = wehrlos erschossen
    public enum Schlag { Gefallen, Verblutet, Hingerichtet }

    /// Der Mensch im Gegner (nur mit Leid.an): Wunden, Angst, Aufgeben, Kameraden.
    /// Hirn.cs ruft hier an, rechnet sonst aber ohne diese Datei
    public partial class Hirn
    {
        /// So rufen ihn die anderen; wer eigene Namen vergibt, setzt ihn
        public string rufname { get => eigenerName ?? Fuehrung.NAMEN[nummer * 7 % Fuehrung.NAMEN.Length]; set => eigenerName = value; }
        string eigenerName;
        /// Wo es ihn erwischt hat, für Körper und Stimme
        public Zone wunde;
        /// Sekunden, bis er verblutet
        public float blut;
        /// Ein Kamerad hat die Blutung gestillt: Er bleibt liegen, stirbt aber nicht mehr daran
        public bool versorgt;
        /// wer ihm hilft · wem er hilft
        public Hirn helfer, hilft;
        /// zieht ihn gerade in Deckung · kniet bei ihm
        public bool schleppt, kniet;

        float angst, zoegertBis = -1, panikBis = -1, aufgabeAb = -1, hilfeBis;
        float mutT, schmerzT, hilferufT, nameT, knieT, lautAb, blutVoll;
        int gesehen;
        Vector3 trauerOrt, panikZiel;
        string ruftName;

        void Gib(string art, float staerke, bool immer = false)
        {
            if (!immer && F.zeit < lautAb) return;
            lautAb = F.zeit + .3f;
            F.hand.Laut(this, art, staerke);
        }

        // ---------- Verwundet ----------
        /// Ein Treffer, den er überlebt hat (schaden schon nach Zone)
        partial void Verletzt(float schaden, Zone zone)
        {
            float rest = hp / maxHp, schwer = schaden / maxHp;
            bool arg = schwer > .3f || rest < .35f;
            if (leid > Leidstand.Verwundet) Gib("schrei", .9f); else Gib(arg ? "schrei" : "schmerz", Mathf.Clamp(.4f + schwer * 1.5f, .4f, 1));
            if (leid == Leidstand.AmBoden) { blut -= 8; versorgt = false; return; }
            float p = zone switch
            {
                Zone.Kopf => rest < .5f ? .75f : .25f,
                Zone.Bein => rest < .4f ? .7f : rest < .6f ? .25f : 0,
                Zone.Arm => rest < .15f ? .5f : 0,
                _ => rest < .2f ? .85f : rest < .38f ? .5f : 0,
            };
            if (F.Z() < (leid == Leidstand.Ergeben ? .5f + p : Zaeh ? p * .5f : p)) { BrichZusammen(zone); return; }
            if (leid == Leidstand.Ergeben) return;
            if (hilft != null && F.Z() < .35f) EndeHilfe();
            if (leid == Leidstand.Heil && (rest < .6f || schwer >= .4f || zone is Zone.Arm or Zone.Bein && schwer >= .18f)) Verwunde(zone);
            if (leid == Leidstand.Verwundet) GibtAuf(.8f);
        }
        void Verwunde(Zone zone)
        {
            leid = Leidstand.Verwundet;
            wunde = zone;
            leidTempo = zone == Zone.Bein ? .5f : .75f;
            leidZiel = zone == Zone.Arm ? .5f : .7f;
            schmerzT = 4 + F.Z() * 4;
            angst += .2f;
        }

        // ---------- Am Boden, ergeben ----------
        void BrichZusammen(Zone zone)
        {
            leid = Leidstand.AmBoden;
            wunde = zone;
            blut = blutVoll = zone switch { Zone.Kopf => 9 + F.Z() * 9, Zone.Rumpf => 20 + F.Z() * 18, _ => 34 + F.Z() * 22 };
            schmerzT = 1.6f + F.Z() * 1.2f;
            hilferufT = 3 + F.Z() * 2;
            LegeAb();
            Gib("schrei", 1, true);
            F.Gefallen(this);
        }
        void Ergib()
        {
            leid = Leidstand.Ergeben;
            schmerzT = 2 + F.Z() * 1.5f;
            LegeAb();
            Gib("flehen", 1, true);
            F.Sage(this, "aufgeben");
            F.Ansteckend(this);
        }
        /// Waffe, Schild, Deckung, Aufgaben: alles fällt
        void LegeAb()
        {
            if (hilft != null) EndeHilfe();
            Loslassen();
            F.GibZielrecht(this);
            schildHp = 0;
            blitz = blind = offen = lehnen = hocke = 0;
            geduckt = rennt = sieht = false;
            tempo = Vector3.zero;
            blickZiel = null;
            blickT = nameT = 0;
            flieht = null;
            rolle = Rolle.Keine;
            aufgabeAb = panikBis = zoegertBis = zornBis = -1;
        }

        partial void LeidLage(float dt)
        {
            var S = F.spieler;
            versatz *= Mathf.Exp(-4 * dt);
            float d = Flach(S.ort, ort);
            if ((blickT -= dt) <= 0)
            {
                blickT = .4f;
                sieht = S.lebt && d < 14 && F.welt.Sicht(ort + new Vector3(0, .7f, 0), S.auge);
            }
            blickZiel = sieht ? S.auge : (Vector3?)null; // er schaut ihn an
            schmerzT -= dt;
            if (leid == Leidstand.Ergeben) { Knie(dt, S, d); return; }

            if (!versorgt && !(helfer != null && helfer.kniet)) blut -= dt;
            if (blut <= 0) { hp = 0; Stirb(Zone.Rumpf, false); return; }
            LassDichZiehen(dt);
            float kraft = blut / blutVoll;
            if (schmerzT <= 0)
            {
                bool fleht = sieht && d < 7 && F.Z() < .5f;
                Gib(fleht ? "flehen" : wunde is Zone.Rumpf or Zone.Kopf ? "roecheln" : "wimmern", versorgt ? .35f : Mathf.Clamp(.3f + .6f * kraft, .3f, .9f));
                schmerzT = versorgt ? 7 + F.Z() * 6 : 2.4f + F.Z() * 2.4f + (1 - Mathf.Clamp01(kraft)) * 2; // wird stiller
                if (fleht || d < 9 && F.Z() < .35f) F.Sage(this, "liegt");
            }
            if (versorgt || helfer != null || (hilferufT -= dt) > 0) return;
            hilferufT = 4 + F.Z() * 3;
            F.SucheHelfer(this);
        }
        void LassDichZiehen(float dt)
        {
            tempo = Vector3.zero;
            if (helfer is not { schleppt: true } h) return;
            float l = Flach(h.ort, ort);
            if (l < .8f) return;
            float w = Mathf.Min(l - .8f, 1.7f * dt);
            F.welt.Rand(ort, ort + new Vector3((h.ort.x - ort.x) / l * w, 0, (h.ort.z - ort.z) / l * w), out var neu, out _);
            neu.y = F.welt.Hoehe(neu);
            if (Mathf.Abs(neu.y - ort.y) > .8f) return;
            tempo = (neu - ort) / dt;
            ort = neu;
        }
        void Knie(float dt, SpielerBild S, float d)
        {
            // rutscht beiseite, wenn der Spieler durch will, und dreht sich zu ihm
            float vx = 0, vz = 0;
            if (S.lebt) Schiebe(S.ort, 1.1f, ref vx, ref vz, true);
            float l = Laenge(vx, vz);
            if (l > 1) { vx /= l; vz /= l; }
            tempo = new Vector3(Sanft(tempo.x, vx, 6, dt), 0, Sanft(tempo.z, vz, 6, dt));
            if (Laenge(tempo.x, tempo.z) > .02f)
            {
                F.welt.Rand(ort, ort + tempo * dt, out var neu, out _);
                neu.y = F.welt.Hoehe(neu);
                if (Mathf.Abs(neu.y - ort.y) < .8f) ort = neu;
            }
            if (sieht) yaw = Wickle(yaw + Mathf.Clamp(Wickle(Mathf.Atan2(S.ort.x - ort.x, S.ort.z - ort.z) - yaw) * 5 * dt, -2 * dt, 2 * dt));
            if (schmerzT > 0) return;
            bool nah = sieht && d < 12;
            schmerzT = nah ? 2.8f + F.Z() * 3 : 6 + F.Z() * 5;
            Gib(nah ? "flehen" : "wimmern", nah ? Mathf.Clamp(1.1f - d / 20, .5f, 1) : .35f);
            if (nah && F.Z() < .6f) F.Sage(this, "flehen");
        }

        partial void Gestorben(Zone zone, bool vomSpieler, ref bool gemeldet)
        {
            bool wehrlos = leid > Leidstand.Verwundet, verblutet = leid == Leidstand.AmBoden && blut <= 0;
            if (hilft != null) EndeHilfe();
            // Kopfschuss: fast nichts mehr zu hören
            Gib("tod", zone == Zone.Kopf ? .2f : verblutet ? .35f : wehrlos ? .6f : 1, true);
            var bei = helfer;
            if (bei != null) bei.EndeHilfe();
            if (!wehrlos) return; // übliche Meldung über Fuehrung.Gefallen
            gemeldet = true;
            F.Ausgelitten(this, verblutet || !vomSpieler ? Schlag.Verblutet : Schlag.Hingerichtet);
            if (bei == null || !bei.Kampffaehig) return;
            bei.angst += .15f;
            bei.zornBis = F.zeit + 10;
            bei.RufeNamen(this);
        }

        // ---------- Angst ----------
        /// Er hat mitbekommen, wie es einen Kameraden erwischt
        public void Erlebe(Hirn opfer, float schwere, Schlag art)
        {
            if (!Kampffaehig) return;
            if (art == Schlag.Gefallen) gesehen++;
            angst += schwere * (Zaeh ? .4f : this.art.fern ? .7f : 1);
            trauerOrt = opfer.ort;
            if (flieht.HasValue) return;
            if (!Zaeh && hilft == null) zoegertBis = F.zeit + .35f + F.Z() * .9f;
            if (GibtAuf(1)) return;
            if (F.Z() < (art == Schlag.Hingerichtet ? .6f : .3f)) { zornBis = F.zeit + 8 + F.Z() * 5; if (F.Z() < .5f) F.Sage(this, "zorn", opfer.rufname); }
            else if (!Zaeh && !this.art.fern && hilft == null && F.Z() < Mathf.Clamp(angst - .45f, 0, .45f)) panikBis = 0;
        }
        public void Bange(float menge) { if (!Zaeh) angst += menge; }
        public void RufeNamen(Hirn wen) { if (nameT > 0) return; nameT = .3f + F.Z() * .5f; ruftName = wen.rufname; }

        /// Wirft er hin? Nur wer allein ist, verwundet oder mehrere hat sterben sehen, und nur wenn der Spieler ihn bedroht
        bool GibtAuf(float anlass)
        {
            if (aufgabeAb > 0 || !weiss || ohneSicht > 5 || HatSchild || !F.spieler.lebt) return false;
            bool allein = F.Allein(this), wund = leid == Leidstand.Verwundet;
            if (!allein && !wund && gesehen < 2) return false;
            float d = Flach(F.spieler.ort, ort);
            float mut = typ switch { "schwer" => .15f, "schuetze" => .2f, "schild" => .6f, "sturm" => .8f, _ => 1 };
            float p = (angst + (allein ? .3f : 0) + (wund ? .15f : 0) - .45f) * anlass * mut * F.Ergebung * (d < 8 ? 1.5f : d < 20 ? 1 : d < 35 ? .6f : .25f);
            if (F.Z() >= Mathf.Min(.6f, p)) return false;
            aufgabeAb = F.zeit + .35f + F.Z() * .8f;
            return true;
        }

        partial void Betroffen(float dt, ref bool gebunden, ref Vector3? ziel, ref float speed, ref Vector3? schau, ref bool ducken, ref bool eilt)
        {
            if (nameT > 0 && (nameT -= dt) <= 0) { Gib("name", 1, true); F.Sage(this, "mann", ruftName, true); }
            if (leid == Leidstand.Verwundet && (schmerzT -= dt) <= 0) { schmerzT = 6 + F.Z() * 7; Gib("schmerz", .4f); }
            if (aufgabeAb > 0 && F.zeit >= aufgabeAb) { Ergib(); return; }
            if ((mutT -= dt) <= 0)
            {
                mutT = 1.5f + F.Z();
                angst = Mathf.Max(0, angst - .015f);
                if (ImGefecht && hilft == null && (leid == Leidstand.Verwundet || gesehen > 0)) GibtAuf(.4f);
            }
            if (flieht.HasValue) return;
            if (F.zeit < zoegertBis && zustand != Zustand.Posten)
            {   // starrt hin, schießt nicht
                gebunden = true;
                schau = trauerOrt;
                ducken = zustand == Zustand.Deckung && deckung != null && deckung.Knien;
                return;
            }
            if (hilft != null) { Helfe(dt, ref ziel, ref speed, ref schau, ref ducken, ref eilt); gebunden = hilft != null; return; }
            if (panikBis == 0) BeginnePanik();
            if (F.zeit >= panikBis) return;
            if (Flach(panikZiel, ort) < 1.2f) { panikBis = -1; entscheidT = 0; return; }
            gebunden = eilt = true;
            ziel = Geh(panikZiel, dt);
            speed = F.basis.speed * 1.4f;
        }

        /// Rennt vom Spieler weg, am liebsten außer Sicht. Danach kämpft er weiter oder gibt auf
        void BeginnePanik()
        {
            var S = F.spieler;
            float w0 = Mathf.Atan2(ort.x - S.ort.x, ort.z - S.ort.z), best = NIE;
            panikBis = -1;
            for (int k = 0; k < 5; k++)
            {
                float w = w0 + (k == 0 ? 0 : (k + 1) / 2 * .55f * (k % 2 == 0 ? 1 : -1));
                if (!F.welt.Boden(ort + new Vector3(Mathf.Sin(w) * 18, 0, Mathf.Cos(w) * 18), 4, out var p)) continue;
                float wert = Flach(p, S.ort) + (F.welt.Sicht(S.auge, p + new Vector3(0, 1.2f, 0)) ? 0 : 12);
                if (wert > best) { best = wert; panikZiel = p; }
            }
            if (best == NIE) return;
            Loslassen();
            zustand = Zustand.Kampf;
            wegN = 0;
            planT = 0;
            salve = 0;
            panikBis = F.zeit + 5 + F.Z() * 3;
            F.GibZielrecht(this);
            Gib("schrei", .7f);
            F.Sage(this, "panik");
        }

        // ---------- Helfen ----------
        public bool KannHelfen => Kampffaehig && hilft == null && leid == Leidstand.Heil && !art.zaeh && !art.fern && !flieht.HasValue && panikBis != 0 && F.zeit >= panikBis && aufgabeAb < 0 && zustand != Zustand.Posten;

        public void Hilf(Hirn wem)
        {
            hilft = wem;
            wem.helfer = this;
            schleppt = kniet = false;
            knieT = -1;
            hilfeBis = F.zeit + 9;
            Loslassen();
            F.GibZielrecht(this);
            zustand = Zustand.Kampf;
            wegN = 0;
            planT = wurfT = ladeT = 0;
            F.Sage(this, "hilfe", wem.rufname);
        }
        void EndeHilfe()
        {
            if (hilft != null && hilft.helfer == this) hilft.helfer = null;
            hilft = null;
            schleppt = kniet = false;
            Loslassen();
            if (!Kampffaehig) return;
            zustand = Zustand.Kampf;
            entscheidT = .1f;
            wegN = 0;
        }
        /// Hinlaufen, aus der Schusslinie ziehen, bei ihm knien. Jeder Abschnitt hat eine Frist
        void Helfe(float dt, ref Vector3? ziel, ref float speed, ref Vector3? schau, ref bool ducken, ref bool eilt)
        {
            var o = hilft;
            var S = F.spieler;
            sieht &= S.lebt;
            if (!o.lebt || o.leid != Leidstand.AmBoden) { EndeHilfe(); return; }
            if (sieht && Flach(S.ort, ort) < 5) { EndeHilfe(); feuerT = Mathf.Min(feuerT, .3f); return; } // der Feind steht vor ihm: Waffe hoch
            if (kniet)
            {
                ducken = true;
                schau = o.ort;
                if ((knieT -= dt) > 0) return;
                o.versorgt = true;
                if (F.Z() < .5f) zornBis = F.zeit + 10;
                EndeHilfe();
                return;
            }
            bool spaet = F.zeit > hilfeBis;
            if (schleppt)
            {
                schau = o.ort;
                if (spaet || deckung == null || Flach(deckung.ort, ort) < .5f) { Knien(); return; }
                ziel = Geh(deckung.ort, dt);
                speed = 1.25f / Mathf.Max(.5f, art.tempo);
                return;
            }
            if (spaet) { EndeHilfe(); return; }
            if (Flach(o.ort, ort) > 1.05f || Mathf.Abs(o.ort.y - ort.y) > 1.2f)
            {
                ziel = Geh(o.ort, dt);
                speed = F.basis.speed * 1.25f;
                eilt = true;
                return;
            }
            schau = o.ort;
            if (!S.lebt || !F.welt.Sicht(S.auge, o.ort + new Vector3(0, .6f, 0))) { Knien(); return; } // liegt schon geschützt
            if (!F.DarfSuchen()) return; // nächster Schritt
            var d = SucheDeckung(Rolle.Halten);
            if (d == null || Flach(d.ort, ort) > 8) { Knien(); return; }
            deckung = d;
            d.besetzt = this;
            schleppt = true;
            wegN = 0;
            planT = 0;
            hilfeBis = F.zeit + 8;
        }
        void Knien() { kniet = true; schleppt = false; knieT = 3.5f + F.Z() * 2; }
    }
}
