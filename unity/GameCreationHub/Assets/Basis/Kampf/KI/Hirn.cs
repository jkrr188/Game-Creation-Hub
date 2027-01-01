using UnityEngine;
using static Kampf.Taktik;

namespace Kampf
{
    public enum Zustand { Posten, Alarm, Kampf, Deckung, Suche, Tot, Ergeben }

    /// Der Kopf eines Gegners: sehen, entscheiden, laufen, schießen. Verhalten und Zahlen aus src/kit/foot/ki.js.
    /// Kennt nur Fuehrung, IUmwelt und IAusfuehrung, läuft deshalb auch ohne Unity (unity/werkzeuge/kampftest)
    public class Hirn
    {
        // ---------- Wer ----------
        public readonly string typ;
        public readonly GegnerTyp art;
        public readonly int nummer;
        public Trupp trupp;
        public float hp, maxHp, schildHp;
        public bool lebt = true;

        // ---------- Was der Körper zeigt ----------
        public Vector3 ort, vorher, tempo;
        /// Blickrichtung in Bogenmaß, 0 = Nord
        public float yaw, yawVorher;
        /// 0…1 hockt · −1…1 lehnt · 0…1 feuert blind · 0…1 Glas blitzt · 0…1 Schild zur Seite
        public float hocke, lehnen, blind, blitz, offen;
        public bool geduckt, rennt;
        public Vector3? blickZiel;
        /// Rest eines Sprungs (Platz im Netz berichtigt): wird im Bild in 0,3 s weich ausgeglichen
        public Vector3 versatz;

        // ---------- Lage ----------
        public Zustand zustand = Zustand.Posten;
        public Rolle rolle;
        public bool sieht;
        public float ohneSicht = 99, zieltBis, zieltAb;
        public Vector3? flieht;
        public Deckungspunkt deckung;
        public bool ImGefecht => lebt && (zustand == Zustand.Kampf || zustand == Zustand.Deckung);
        public bool Ergeben => lebt && zustand == Zustand.Ergeben;
        /// Hat die Waffe weggeworfen. Bleibt auch nach seinem Tod stehen (Ergeben gilt nur, solange er lebt)
        public bool hatAufgegeben;
        /// Aufgegeben und wieder aufgestanden: läuft vom Spieler weg · ist außer Sicht angekommen, die Regie nimmt ihn aus der Szene
        public bool entkommt, entkommen;
        public bool HatSchild => schildHp > 0;
        /// zäh = Treffer bringen ihn nicht aus dem Tritt (Schildträger nur, solange der Schild hält)
        bool Zaeh => art.zaeh && !(art.schild > 0 && !HatSchild);
        bool Nah => art.nah && !(art.schild > 0 && !HatSchild);

        /// Zahlen für den Test
        public int haenger, schuesse;
        public string letzte = "";
        public string Spur => $"Weg {wegI}/{wegN}" + (wegI < wegN ? $" → {weg[wegI].x:F1}/{weg[wegI].z:F1}" : "") + $", Tempo {tempo.x:F1}/{tempo.z:F1}, Entscheidung in {entscheidT:F1} s, ohne Sicht {ohneSicht:F0} s";

        readonly Fuehrung F;
        readonly bool jagt;
        readonly Vector3[] streife;
        readonly Vector3 heim;
        readonly float heimYaw;
        bool haelt, weiss;
        Vector3 zuletzt, flankeAb;
        float wunschYaw, sichtSeit, blickT, entscheidT, feuerT, reaktion, unterFeuer, trefferT, jagtT, flankeT, warteT;
        float spaehT, obenT, untenT, blindT, wurfT, wurfAb, ladeT, magT, offenT, druck, horchT;
        int salve, feuerstoss, blockiert, streifeI, magazin;
        float pendel;
        // Weg
        const int ECKEN = 48;
        Vector3[] weg = new Vector3[ECKEN], probe = new Vector3[ECKEN];
        int wegN, wegI, flankeK = -1;
        float planT, klemmt, probeWert;
        Vector3 wegZiel, wurfTempo, ankerOrt, fluchtZiel, suchZiel;
        float ankerT, fluchtBis, fluchtAb = -1, suchT;
        int suchN;
        bool flankeWeg, sucht, aufWeg, drangAlt;
        float weiterT, stehT;
        // Aufgeben
        Vector3 rausZiel, fernZiel;
        float gibtAufT, wuerfelAb, ergebenT, ungesehen, fernAb, fernT;
        bool beobachtet, kniet;
        int fernK;

        public Hirn(Fuehrung f, GegnerTyp typ, Vector3 ort, float yawGrad, in Aufstellung a, int nummer)
        {
            F = f;
            art = typ;
            this.typ = typ.id;
            this.nummer = nummer;
            this.ort = vorher = heim = ankerOrt = ort;
            yaw = yawVorher = wunschYaw = heimYaw = yawGrad * Mathf.Deg2Rad;
            hp = maxHp = f.basis.hp * f.stufe.hp * typ.hp;
            schildHp = typ.schild;
            haelt = a.halten;
            jagt = a.jagt;
            streife = a.streife;
            // Blicke und Entscheidungen versetzt, damit nie alle im selben Schritt rechnen
            blickT = nummer % 9 / 60f;
            entscheidT = nummer % 7 * .05f;
            feuerT = 1 + f.Z();
            pendel = f.Z() < .5f ? 1 : -1;
            magazin = Magazin;
        }
        int Magazin => typ == "schwer" ? 90 : 30;

        // ---------- Von außen ----------
        public void Merke(Vector3 p) { zuletzt = p; weiss = true; }

        /// Weiß jetzt vom Spieler; verzug < 0 = übliche Reaktionszeit
        public void Alarmiere(Vector3 p, float verzug)
        {
            if (!lebt || zustand == Zustand.Ergeben) return;
            Merke(p);
            trupp.gesehen = F.zeit; // ab hier weiß der Trupp, wo er suchen muss
            trupp.letzterOrt = p;
            if (zustand == Zustand.Suche) { zustand = Zustand.Kampf; entscheidT = 0; ohneSicht = Mathf.Min(ohneSicht, 4); return; }
            if (zustand != Zustand.Posten) return;
            zustand = Zustand.Alarm;
            ohneSicht = Mathf.Min(ohneSicht, 6);
            sucht = false;
            reaktion = verzug >= 0 ? verzug : F.basis.reaction * F.stufe.reaktion * (.7f + F.Z() * .6f);
            haelt = false;
            F.Rufe(this, "kontakt");
        }
        /// Ferner Lärm: nur hinsehen
        public void Horche(Vector3 p) { if (zustand == Zustand.Posten) { wunschYaw = Mathf.Atan2(p.x - ort.x, p.z - ort.z); horchT = 3; } }

        public void UnterFeuer(float sekunden)
        {
            if (!Zaeh) unterFeuer = Mathf.Max(unterFeuer, sekunden);
            Alarmiere(F.spieler.ort, .25f);
            if (zustand == Zustand.Kampf && !Zaeh) entscheidT = Mathf.Min(entscheidT, .25f + F.Z() * .3f);
        }

        /// Schaden nach Zone. Gibt zurück, was wirklich ankam (am Schild: was der Schild schluckte)
        public float Treffer(float schaden, Zone zone, bool vomSpieler, out bool schildBrach)
        {
            schildBrach = false;
            if (!lebt || schaden <= 0) return 0;
            if (zone == Zone.Schild && HatSchild)
            {
                float n = Mathf.Min(schaden, schildHp);
                schildHp -= schaden;
                druck += schaden;
                Alarmiere(F.spieler.ort, .2f);
                if (schildHp <= 0) { schildHp = 0; offenT = 0; schildBrach = true; F.Rufe(this, "schild"); }
                else if (druck > 155) { druck = 0; offenT = .8f; } // viel in kurzer Zeit drückt den Schild auf
                return n;
            }
            schaden *= ZonenFaktor(zone);
            float vor = hp;
            hp -= schaden;
            trefferT = .3f;
            if (!Zaeh) unterFeuer = Mathf.Max(unterFeuer, 1.5f);
            if (vomSpieler)
            {
                Alarmiere(F.spieler.ort, .2f);
                if (zustand == Zustand.Alarm) { zustand = Zustand.Kampf; entscheidT = .4f; }
            }
            // Getroffen im Freien: gleich neu entscheiden, nicht stehen bleiben
            if (zustand == Zustand.Kampf && !Zaeh) entscheidT = Mathf.Min(entscheidT, .12f + F.Z() * .2f);
            if (hp <= 0) Stirb();
            else Erwaege(true);
            return Mathf.Min(vor, schaden);
        }
        public static float ZonenFaktor(Zone z) => z switch { Zone.Kopf => 2, Zone.Bein => .8f, _ => 1 };

        void Stirb()
        {
            lebt = false;
            zustand = Zustand.Tot;
            blitz = blind = 0;
            Loslassen();
            F.Gefallen(this);
        }

        public void Loslassen() { if (deckung != null && deckung.besetzt == this) deckung.besetzt = null; deckung = null; }

        public void NeueRolle(Rolle neu, float mitteX, float mitteZ)
        {
            rolle = neu;
            entscheidT = Mathf.Min(entscheidT, .2f + F.Z() * .3f);
            if (neu == Rolle.Feuer) F.Rufe(this, "feuer");
            else if (neu == Rolle.Halten) F.Rufe(this, "halten");
            else if (neu == Rolle.Vor && trupp.kaempfer.Count > 1) F.Rufe(this, "vor");
            if (neu != Rolle.Flanke) return;
            // Ziel 11 m seitlich des Spielers, auf der Seite, auf der dieser Gegner schon steht
            var s = F.spieler.ort;
            float dx = s.x - ort.x, dz = s.z - ort.z, l = Mathf.Max(.1f, Laenge(dx, dz));
            float seite = (ort.x - mitteX) * -dz + (ort.z - mitteZ) * dx >= 0 ? 1 : -1;
            flankeAb = new Vector3(-dz / l * 11 * seite, 0, dx / l * 11 * seite);
            flankeT = 14;
            flankeK = 0;
            flankeWeg = false;
            wegN = 0;
            F.Rufe(this, "flanke");
        }

        // ---------- Ein Schritt ----------
        public void Schritt(float dt)
        {
            vorher = ort;
            yawVorher = yaw;
            if (!lebt) return;
            var S = F.spieler;
            var B = F.basis;
            trefferT -= dt;
            blindT -= dt;
            magT -= dt;
            unterFeuer = Mathf.Max(0, unterFeuer - dt);
            if (gibtAufT > 0 && (gibtAufT -= dt) <= 0) GibAuf();
            if (zustand == Zustand.Ergeben) { Aufgegeben(dt, S); return; }
            float dx = S.ort.x - ort.x, dz = S.ort.z - ort.z, dist = Laenge(dx, dz), zumSpieler = Mathf.Atan2(dx, dz);
            bool blickSchritt = Sehen(dt, S, dist, zumSpieler);
            // unterwegs zum Einsatzort
            bool weit = !sieht && weiss && Flach(zuletzt, ort) > 12;
            if (flieht.HasValue && (zustand == Zustand.Posten || zustand == Zustand.Alarm)) { zustand = Zustand.Kampf; haelt = false; }

            Vector3? ziel = null, schau = null;
            float speed = 0;
            aufWeg = false;
            bool ducken = false, eilt = false, festgenagelt = false, spaeht = false, frei = true;
            // Weicht einer Granate aus: geht allem anderen vor
            bool weicht = Ausweichen(ref ziel, ref speed, ref schau);
            if (weicht) { eilt = ziel.HasValue; if (zustand == Zustand.Deckung) { Loslassen(); zustand = Zustand.Kampf; entscheidT = 1; } }
            else if (zustand == Zustand.Posten) PostenHalten(dt, ref ziel, ref speed);
            else if (zustand == Zustand.Alarm)
            {
                schau = zuletzt;
                reaktion -= dt;
                if (reaktion <= 0) { zustand = Zustand.Kampf; entscheidT = Mathf.Min(entscheidT, F.Z() * .2f); feuerT = .15f + F.Z() * .3f; }
            }
            else if (zustand == Zustand.Suche) Suchen(dt, ref ziel, ref speed, ref schau);
            else
            {
                schau = weiss ? zuletzt : S.ort;
                flankeT -= dt;
                var fz = zuletzt + flankeAb;
                bool flankt = rolle == Rolle.Flanke && flankeT > 0 && weiss && Flach(fz, ort) > 4;
                if (rolle == Rolle.Flanke && !flankt) flankeT = 0;
                Entscheide(dt, dist, flankt, weit);
                if (zustand == Zustand.Suche) return;
                if (flieht.HasValue)
                {
                    if (Flach(flieht.Value, ort) > 1.5f) { ziel = Geh(flieht.Value, dt); speed = B.speed * 1.35f; eilt = true; }
                }
                else if (wurfT > 0)
                {   // stehen bleiben, zum Ziel drehen, dann fliegt die Granate
                    schau = null;
                    frei = false;
                    if ((wurfT -= dt) <= 0) F.hand.Wirf(this, WurfHand(), wurfTempo);
                }
                else if (zustand == Zustand.Deckung && deckung != null) InDeckung(dt, S, blickSchritt, ref ziel, ref speed, ref ducken, ref festgenagelt, ref spaeht);
                else if (weiss) Offen(dt, S, flankt, fz, weit, ref ziel, ref speed, ref eilt);
                if (eilt && (!sieht || dist > 14)) schau = null; // im Lauf nach vorn schauen
                if (!flieht.HasValue && wurfT <= 0 && blickSchritt && ohneSicht < 6) PruefeWurf(S, dist);
                if (wurfT <= 0) Schiessen(dt, S, dist, zumSpieler, ducken, festgenagelt, eilt, ref speed);
            }
            if (!frei) speed = 0;
            Bewegen(dt, ziel, speed, ducken, eilt, S);
            Drehen(dt, schau, weit, S);
            // Bilder für den Körper
            hocke = Sanft(hocke, ducken ? 1 : 0, 8, dt);
            int s0 = deckung != null ? deckung.seite : 0;
            bool draussen = zustand == Zustand.Deckung && s0 != 0 && !ducken && Flach(ort, deckung.heraus) < .6f;
            float lehnt = spaeht ? (s0 != 0 ? s0 : pendel) * .7f : draussen ? s0 : 0;
            lehnen = Sanft(lehnen, lehnt, 7, dt);
            blind = Sanft(blind, blindT > 0 ? 1 : 0, 9, dt);
            blitz = ladeT > 0 ? 1 - ladeT / art.vorlauf * .5f : 0;
            offenT -= dt;
            druck = Mathf.Max(0, druck - dt * 70);
            offen = art.schild > 0 ? Mathf.Clamp01(offen + (offenT > 0 ? dt * 4 : -dt * 3)) : 0;
            blickZiel = zustand == Zustand.Posten || zustand == Zustand.Suche && !sieht || rennt ? null : new Vector3(schau?.x ?? S.ort.x, (schau?.y ?? S.ort.y) + (S.geduckt ? .8f : 1.25f), schau?.z ?? S.ort.z);
        }

        // Alle 0,15 s; true in dem Schritt, in dem neu geschaut wurde
        bool Sehen(float dt, SpielerBild S, float dist, float zumSpieler)
        {
            bool neu = false;
            blickT -= dt;
            if (blickT <= 0)
            {
                blickT = .15f;
                neu = true;
                float winkel = Mathf.Abs(Wickle(zumSpieler - yaw));
                bool imBlick = S.lebt && dist < F.basis.sight * (S.geduckt ? .75f : 1) && (winkel < 1.15f || dist < 7 || zustand != Zustand.Posten);
                var auge = Auge;
                sieht = imBlick && (F.welt.Sicht(auge, S.auge) || F.welt.Sicht(auge, S.ort + new Vector3(0, .9f, 0)));
            }
            if (sieht)
            {
                sichtSeit += dt;
                Merke(S.ort);
                ohneSicht = 0;
                trupp.gesehen = F.zeit;
                trupp.letzterOrt = S.ort;
                trupp.letztesTempo = S.tempo;
            }
            else
            {
                sichtSeit = 0;
                ohneSicht += dt;
                if (ohneSicht > 3) { salve = 0; F.GibZielrecht(this); } // beim nächsten Mal muss er sich wieder einschießen
                if (jagt && zustand != Zustand.Posten && (jagtT -= dt) <= 0) { jagtT = 3 + F.Z() * 2; Merke(S.ort); }
            }
            return neu;
        }
        public Vector3 Auge => new(ort.x, ort.y + (geduckt ? 1.05f : 1.6f), ort.z);

        void PostenHalten(float dt, ref Vector3? ziel, ref float speed)
        {
            if (sieht && sichtSeit > .12f) Alarmiere(F.spieler.ort, -1);
            horchT -= dt;
            if (sucht)
            {   // nach der Suche zurück auf den alten Platz
                if (Flach(heim, ort) < .8f) { sucht = false; wunschYaw = heimYaw; }
                else { ziel = Geh(heim, dt); speed = 1.45f; }
            }
            else if (!haelt && streife != null && streife.Length > 0)
            {
                var t = streife[streifeI % streife.Length];
                if (Flach(t, ort) < .8f) { streifeI++; warteT = 1 + F.Z() * 2; }
                else if ((warteT -= dt) <= 0) { ziel = Geh(t, dt); speed = 1.45f; }
            }
            else if (horchT <= 0 && F.Z() < dt * .3f) wunschYaw = heimYaw + (F.Z() - .5f) * 2;
        }

        // ---------- Entscheiden: in Deckung, vorrücken, flankieren, suchen ----------
        void Entscheide(float dt, float dist, bool flankt, bool weit)
        {
            entscheidT -= dt;
            if (flieht.HasValue) { Loslassen(); zustand = Zustand.Kampf; return; }
            if (entscheidT > 0) return;
            // Spur verloren: Niemand im Trupp sieht ihn, und an der letzten Stelle ist er nicht
            if (!jagt && F.zeit - trupp.gesehen > 7 && ohneSicht > 7 && unterFeuer <= 0 && (!weit || ohneSicht > 25)) { BeginneSuche(); return; }
            bool zurueck = rolle == Rolle.Halten && !HatSchild, derb = Zaeh || Nah;
            float neu = 1.8f + F.Z() * 2;
            if (flankt) { Loslassen(); zustand = Zustand.Kampf; entscheidT = 1; return; }
            // erst hinlaufen, dann kämpfen
            if (weit && unterFeuer <= 0 && !zurueck) { Loslassen(); zustand = Zustand.Kampf; entscheidT = .6f; return; }
            // Jäger rücken ohne Beschuss zügig heran
            if (jagt && dist > 16 && unterFeuer <= 0 && !zurueck && hp >= maxHp * .75f) { Loslassen(); zustand = Zustand.Kampf; entscheidT = .8f; return; }
            bool will = !HatSchild && F.basis.cover && (zurueck || rolle == Rolle.Vor && !derb || !derb && hp < maxHp * .75f || unterFeuer > 0
                || F.Z() < (derb ? .25f : art.fern ? .85f : .65f));
            if (will)
            {
                if (!F.DarfSuchen()) { entscheidT = .02f; return; } // nächster Schritt
                var alt = deckung;
                var d = SucheDeckung(rolle);
                if (d != null)
                {
                    if (d != alt) { Loslassen(); deckung = d; d.besetzt = this; wegN = 0; spaehT = 1.2f + F.Z(); }
                    zustand = Zustand.Deckung;
                    // vorrücken: kurz halten, dann zur nächsten Deckung
                    entscheidT = zurueck ? 6 + F.Z() * 3 : rolle == Rolle.Vor ? 2.6f + F.Z() * 1.6f : 4 + F.Z() * 3;
                    return;
                }
            }
            Loslassen();
            zustand = Zustand.Kampf;
            entscheidT = neu;
            if (F.Z() < .5f) pendel = -pendel;
        }

        static readonly Deckungspunkt[] kand = new Deckungspunkt[12];
        static readonly float[] kandWert = new float[12];
        /// Die zwölf besten Punkte der Umgebung nach Wert, dann erst Sichtprüfungen
        Deckungspunkt SucheDeckung(Rolle r)
        {
            var sp = weiss && !sieht ? zuletzt : F.spieler.ort;
            int n = 0, cx = DeckungsRaster.Zelle(ort.x), cz = DeckungsRaster.Zelle(ort.z);
            for (int a = cx - 2; a <= cx + 2; a++) for (int b = cz - 2; b <= cz + 2; b++)
            {
                var l = F.deckung.In(a, b);
                for (int i = 0; i < l.Count; i++)
                {
                    float w = DeckungsWert(l[i], ort, sp, this, F.zeit, r == Rolle.Vor, r == Rolle.Halten);
                    if (w == NIE || n == 12 && w <= kandWert[11]) continue;
                    int p = n < 12 ? n++ : 11;
                    while (p > 0 && kandWert[p - 1] < w) { kand[p] = kand[p - 1]; kandWert[p] = kandWert[p - 1]; p--; }
                    kand[p] = l[i];
                    kandWert[p] = w;
                }
            }
            for (int i = 0; i < n; i++)
            {
                var c = kand[i];
                float unten = c.Knien ? Mathf.Min(1, c.hoehe - .12f) : 1.5f;
                if (F.welt.Sicht(c.ort + new Vector3(0, unten, 0), sp + new Vector3(0, 1.45f, 0))) continue;   // hier muss er verdeckt sein
                if (!F.welt.Sicht(c.heraus + new Vector3(0, 1.4f, 0), sp + new Vector3(0, 1.25f, 0))) continue; // von hier muss er schießen können
                return c;
            }
            return null;
        }

        // Unten bleiben, kurz herausschauen, schießen, wieder runter
        void InDeckung(float dt, SpielerBild S, bool blickSchritt, ref Vector3? ziel, ref float speed, ref bool ducken, ref bool festgenagelt, ref bool spaeht)
        {
            var c = deckung;
            bool ecke = c.seite != 0;
            float d = Flach(c.ort, ort);
            if (d > (ecke ? 1.3f : .45f))
            {
                ziel = d > 2 ? Geh(c.ort, dt) : c.ort;
                speed = F.basis.speed * 1.1f;
                return;
            }
            spaehT -= dt;
            obenT = Mathf.Max(0, obenT - dt);
            // unter Beschuss unten bleiben, aber höchstens gut 2 s am Stück, dann kurz hoch und zurückschießen
            festgenagelt = unterFeuer > .4f && obenT <= 0;
            if (festgenagelt) { untenT += dt; if (untenT > 2.2f) { untenT = 0; obenT = 1.2f + F.Z() * .5f; } }
            else untenT = Mathf.Max(0, untenT - dt);
            bool drin = spaehT > 0 && obenT <= 0 || festgenagelt;
            ducken = drin && c.Knien;
            spaeht = drin && !festgenagelt && spaehT < .45f;
            var platz = drin ? c.ort : c.heraus;
            if (Flach(platz, ort) > .12f) { ziel = platz; speed = drin ? 3 : 2.6f; }
            if (spaehT < (art.fern ? -2.6f : ecke ? -1.7f : -1.3f) - F.Z() * .4f && ladeT <= 0) spaehT = 1 + F.Z() * 1.5f;
            // Aufgeflogen: Der Spieler sieht ihn trotz Deckung (umgangen) → schnell etwas anderes suchen
            if (blickSchritt && drin && Flach(platz, ort) < .3f && geduckt == c.Knien && sieht && entscheidT > .35f)
            {
                c.gesperrtBis = F.zeit + 6;
                entscheidT = .15f + F.Z() * .2f;
            }
        }

        // Ohne Deckung: flankieren, zur letzten Stelle laufen, Abstand halten und seitwärts pendeln
        void Offen(float dt, SpielerBild S, bool flankt, Vector3 fz, bool weit, ref Vector3? ziel, ref float speed, ref bool eilt)
        {
            const float nahGrenze = 6;
            float v = F.basis.speed, lx = zuletzt.x - ort.x, lz = zuletzt.z - ort.z, ld = Mathf.Max(.1f, Laenge(lx, lz));
            if (flankt) { ziel = GehVerdeckt(fz, dt); speed = v * 1.3f; eilt = true; return; }
            // Kaum hat er Sicht, geht er noch einen Schritt weiter, sonst pendelt er an der Hausecke zwischen sehen und nicht sehen
            if (!sieht) weiterT = .55f; else weiterT -= dt;
            if ((!sieht || weiterT > 0 && ohneSicht < .1f && wegI < wegN && ld > nahGrenze) && (ld > 3 || Mathf.Abs(zuletzt.y - ort.y) > 1.5f) && !(rolle == Rolle.Feuer && ohneSicht < 6)) // wer niederhält, bleibt erst stehen
            {
                ziel = Geh(zuletzt, dt);
                speed = v * (weit ? 1.25f : 1);
                eilt = weit;
                return;
            }
            // Stürmer bis 9 m, wer vorrückt oder jagt bis 12 m, sonst 22 m. Weit draußen zügig heran, kaum seitwärts
            float nah = art.fern ? 34 : Nah ? 9 : rolle == Rolle.Vor || jagt ? 12 : 22;
            float will = ld > nah ? 1 : ld < (art.fern ? 16 : Nah ? 4 : 9) ? -1 : 0;
            float vor = rolle == Rolle.Feuer ? 0 : will;
            bool drang = vor > 0 && ld > nah + (drangAlt ? 2 : 4);
            drangAlt = drang;
            speed = v * (rolle == Rolle.Feuer ? .35f : drang ? 1 : .6f);
            if (drang) { ziel = Geh(zuletzt, dt); return; }
            // Kein Platz mehr zur Seite: kurz stehen und schießen statt hin und her zu zittern
            if ((stehT -= dt) > 0) { speed = 0; return; }
            float seit = pendel * 3;
            ziel = new Vector3(ort.x - lz / ld * seit + lx / ld * vor * 3, ort.y, ort.z + lx / ld * seit + lz / ld * vor * 3);
        }

        // ---------- Suchen ----------
        void BeginneSuche()
        {
            Loslassen();
            zustand = Zustand.Suche;
            rolle = Rolle.Keine;
            suchN = 0;
            suchT = 0;
            NaechsterSuchort();
            F.Rufe(this, "weglos");
        }
        void NaechsterSuchort()
        {
            // Dort weitersuchen, wohin er lief, jeder in seinem Abschnitt, nie zweimal am selben Fleck
            var mitte = weiss ? zuletzt : ort;
            var lauf = trupp.letztesTempo;
            float haupt = Laenge(lauf.x, lauf.z) > 1 ? Mathf.Atan2(lauf.x, lauf.z) : Mathf.Atan2(mitte.x - ort.x, mitte.z - ort.z);
            float best = NIE;
            suchZiel = mitte;
            for (int k = 0; k < 7; k++)
            {
                float w = haupt + (nummer % 5 - 2) * .7f + (F.Z() - .5f) * 2.2f, r = 6 + suchN * 3 + F.Z() * 7;
                if (!F.welt.Boden(mitte + new Vector3(Mathf.Sin(w) * r, 0, Mathf.Cos(w) * r), 2, out var p)) continue;
                float wert = -Mathf.Abs(Wickle(w - haupt)) * 2 - Flach(p, ort) * .15f;
                for (int i = 0; i < Mathf.Min(8, trupp.besuche); i++) if (Flach(trupp.besucht[i], p) < 5) wert -= 6;
                if (F.welt.Sicht(Auge, p + new Vector3(0, 1.2f, 0))) wert -= 5; // was man sieht, muss man nicht ablaufen
                if (wert > best) { best = wert; suchZiel = p; }
            }
            trupp.besucht[trupp.besuche++ % 8] = suchZiel;
            suchN++;
        }
        void Suchen(float dt, ref Vector3? ziel, ref float speed, ref Vector3? schau)
        {
            if (sieht && sichtSeit > .1f)
            {   // wiedergefunden: kurze Schrecksekunde, dann wieder von vorn einschießen
                zustand = Zustand.Alarm;
                reaktion = F.basis.reaction * F.stufe.reaktion * .6f;
                salve = 0;
                F.Rufe(this, "kontakt");
                return;
            }
            if (F.zeit - trupp.gesehen < 1.5f) { Merke(trupp.letzterOrt); zustand = Zustand.Kampf; entscheidT = 0; return; }
            suchT -= dt;
            if (Flach(suchZiel, ort) > 1)
            {
                if (suchT < -14) suchT = 0; // kommt nicht hin
                else { ziel = Geh(suchZiel, dt); speed = F.basis.speed * .75f; return; }
            }
            else if (suchT <= -.01f) { suchT = 1.6f + F.Z(); warteT = yaw; }
            if (suchT > 0) { wunschYaw = warteT + Mathf.Sin(suchT * 2.4f) * 1.1f; return; } // umsehen
            if (suchN < 3) { NaechsterSuchort(); suchT = -.02f; return; }
            zustand = Zustand.Posten;
            sucht = true;
            trupp.besuche = 0;
            F.Rufe(this, "frei");
        }

        // ---------- Aufgeben (nur wenn Fuehrung.aufgebenErlaubt) ----------
        /// Schwere nie, Schildträger erst ohne Schild, wer flieht, flieht
        bool KannAufgeben => ImGefecht && !Zaeh && !HatSchild && !flieht.HasValue;

        /// Ein Kamerad ist gefallen oder er selbst wurde getroffen: Reicht es ihm jetzt?
        public void Erwaege(bool getroffen)
        {
            if (!F.aufgebenErlaubt || gibtAufT > 0 || F.zeit < wuerfelAb || !KannAufgeben || !F.DarfAufgeben(this)) return;
            wuerfelAb = F.zeit + .4f; // eine Schrotladung ist ein Schreck, nicht acht
            if (F.Z() >= Aufgebechance(getroffen)) return;
            // Erst begreifen, dann loslassen: Wer in derselben Salve fällt, hatte noch nicht aufgegeben
            gibtAufT = .3f + F.Z() * .4f;
            F.PlantAufgeben(this);
        }
        float Aufgebechance(bool getroffen)
        {
            int andere = 0;
            foreach (var h in trupp.alle) if (h != this && h.lebt && !h.Ergeben) andere++;
            float p = getroffen ? .05f : .035f;
            if (trupp.groesse >= 2 && andere <= 1 && andere < trupp.groesse - 1) p += .26f; // der Trupp ist weg
            if (hp < maxHp * .4f) p += .28f;
            if (F.spieler.lebt && Flach(F.spieler.ort, ort) < 12) p += .16f;
            if (magT > 0) p += .16f;
            return p;
        }
        void GibAuf()
        {
            gibtAufT = 0;
            if (!KannAufgeben || !F.DarfAufgeben(this)) { F.PlantAufgeben(null); return; }
            LassFallen();
        }
        /// Nur für Bilder und Prüfungen: sofort, ohne Würfel
        public void GibSofortAuf() { if (lebt && zustand != Zustand.Ergeben) LassFallen(); }
        void LassFallen()
        {
            rausZiel = deckung != null && Flach(deckung.ort, ort) < 2 ? deckung.heraus : ort;
            Loslassen();
            zustand = Zustand.Ergeben;
            hatAufgegeben = true;
            rolle = Rolle.Keine;
            sieht = false;
            wurfT = ladeT = blindT = offenT = 0;
            wegN = wegI = 0;
            fluchtBis = 0;
            fluchtAb = -1;
            ergebenT = ungesehen = blickT = 0;
            F.HatAufgegeben(this);
        }
        /// Tritt aus der Deckung, kniet sich hin und bleibt dort. Ist der Spieler fort, steht er auf und läuft davon
        void Aufgegeben(float dt, SpielerBild S)
        {
            ergebenT += dt;
            if ((blickT -= dt) <= 0)
            {
                blickT = .2f;
                beobachtet = S.lebt && Sichtbar(S, ort, kniet);
            }
            ungesehen = beobachtet ? 0 : ungesehen + dt;
            Vector3? ziel = null;
            float speed = 0;
            aufWeg = false;
            if (entkommt)
            {
                fernT -= dt;
                bool da = Flach(fernZiel, ort) < 1.2f;
                if (da && !beobachtet) entkommen = true;
                else if (da || fernT <= 0) SucheFerne(S);
                else { ziel = Geh(fernZiel, dt); speed = F.basis.speed * 1.2f; }
            }
            else if (ergebenT < 3.5f)
            {
                if (Flach(rausZiel, ort) > .15f) { ziel = rausZiel; speed = 1.7f; }
                else if (ergebenT < 2 && !kniet && !Sichtbar(S, ort, true) && InsFreie(S, out var p)) { ziel = rausZiel = p; speed = 1.7f; }
            }
            else if (ergebenT > 6 && S.lebt && (ungesehen > 25 || Flach(S.ort, ort) > 30)) SucheFerne(S);

            if (ziel.HasValue || entkommt)
            {
                kniet = false;
                Bewegen(dt, ziel, speed, false, entkommt, S);
            }
            else
            {   // kniet: Niemand schiebt ihn mehr weg
                if (!kniet) { kniet = true; Versetze(new Vector3(ort.x, F.welt.Hoehe(ort), ort.z)); }
                versatz *= Mathf.Exp(-4 * dt);
                tempo = default;
                geduckt = true;
                rennt = false;
            }
            if (entkommt) Drehen(dt, null, false, S);
            else if (S.lebt) yaw = Wickle(yaw + Mathf.Clamp(Wickle(Mathf.Atan2(S.ort.x - ort.x, S.ort.z - ort.z) - yaw) * 3 * dt, -1.3f * dt, 1.3f * dt));
            hocke = Sanft(hocke, kniet ? 1 : 0, 5, dt);
            lehnen = Sanft(lehnen, 0, 7, dt);
            blind = Sanft(blind, 0, 9, dt);
            blitz = offen = 0;
            blickZiel = entkommt || !S.lebt ? null : S.auge;
        }
        bool Sichtbar(SpielerBild S, Vector3 p, bool kniend) => F.welt.Sicht(S.auge, p + new Vector3(0, kniend ? .7f : .9f, 0)) || F.welt.Sicht(S.auge, p + new Vector3(0, kniend ? 1.05f : 1.6f, 0));
        /// Hinter einer niedrigen Mauer sähe ihn kniend niemand: ein paar Schritte daneben, wo der Spieler ihn sieht
        bool InsFreie(SpielerBild S, out Vector3 p)
        {
            p = ort;
            if (!S.lebt) return false;
            for (float r = 1.4f; r < 4; r += 1.1f) for (int k = 0; k < 8; k++)
            {
                float w = k * Mathf.PI / 4;
                if (F.welt.Rand(ort, ort + new Vector3(Mathf.Sin(w) * r, 0, Mathf.Cos(w) * r), out p, out _) || Flach(p, S.ort) < 2.5f) continue;
                if (Sichtbar(S, p, true)) return true;
            }
            p = ort;
            return false;
        }
        /// Ein ferner Platz weg vom Spieler, nicht an ihm vorbei und möglichst außer Sicht. Ein Versuch je Schritt
        void SucheFerne(SpielerBild S)
        {
            if (F.zeit < fernAb || !F.DarfPlanen()) return;
            int k = fernK++ % 9, runde = (fernK - 1) / 9;
            if (fernK >= 27) { fernK = 0; fernAb = F.zeit + 4; }
            float w = Mathf.Atan2(ort.x - S.ort.x, ort.z - S.ort.z) + (k + 1) / 2 * .4f * (k % 2 == 0 ? 1 : -1), r = runde == 0 ? 55 : runde == 1 ? 38 : 22, dist = Flach(S.ort, ort);
            if (!F.welt.Boden(ort + new Vector3(Mathf.Sin(w) * r, 0, Mathf.Cos(w) * r), 6, out var p) || Flach(p, S.ort) < dist + 6) return;
            if (runde < 2 && Sichtbar(S, p, false)) return;
            if (!F.welt.Weg(ort, p, probe, out int n) || n == 0 || Flach(probe[n - 1], p) > 3) return;
            var a = ort;
            for (int i = 0; i < n; a = probe[i++])
            {
                float rx = probe[i].x - a.x, rz = probe[i].z - a.z, t = Mathf.Clamp01(((S.ort.x - a.x) * rx + (S.ort.z - a.z) * rz) / Mathf.Max(.01f, rx * rx + rz * rz));
                if (Laenge(a.x + rx * t - S.ort.x, a.z + rz * t - S.ort.z) < Mathf.Min(8, dist * .7f)) return;
            }
            (weg, probe) = (probe, weg);
            wegN = n;
            wegI = 0;
            wegZiel = fernZiel = p;
            planT = .6f;
            fernK = 0;
            fernT = 45;
            entkommt = true;
        }

        // ---------- Granaten ----------
        bool Ausweichen(ref Vector3? ziel, ref float speed, ref Vector3? schau)
        {
            if (F.zeit < fluchtBis) { ziel = fluchtZiel; speed = F.basis.speed * 1.45f; if (Flach(fluchtZiel, ort) < .5f) ziel = null; return true; }
            if (F.Gefahrlos(ort, out var g)) { fluchtAb = -1; return false; }
            if (fluchtAb < 0) { fluchtAb = F.zeit + .3f + F.Z() * .35f; return false; } // erst erkennen
            if (F.zeit < fluchtAb) return false;
            if (HatSchild) { schau = g; return true; } // Schild davor statt weglaufen
            float best = -1, w0 = Mathf.Atan2(ort.x - g.x, ort.z - g.z);
            for (int k = 0; k < 5; k++)
            {   // geradeaus weg, sonst schräg: Wo kommt er am weitesten?
                float w = w0 + (k == 0 ? 0 : (k + 1) / 2 * .7f * (k % 2 == 0 ? 1 : -1));
                F.welt.Rand(ort, ort + new Vector3(Mathf.Sin(w) * 8, 0, Mathf.Cos(w) * 8), out var p, out _);
                float d = Flach(p, g) + (F.welt.Sicht(g + new Vector3(0, .3f, 0), p + new Vector3(0, .8f, 0)) ? 0 : 4);
                if (d > best) { best = d; fluchtZiel = p; }
            }
            fluchtBis = F.zeit + 1.7f;
            wegN = 0;
            F.Rufe(this, "weg");
            return false;
        }

        Vector3 WurfHand() => new(ort.x + Mathf.Sin(yaw) * .5f, ort.y + 1.75f, ort.z + Mathf.Cos(yaw) * .5f);
        void PruefeWurf(SpielerBild S, float dist)
        {
            if (F.zeit < wurfAb || !F.granatenErlaubt) return;
            wurfAb = F.zeit + 1.2f;
            if (F.GranateGesperrt(this) || Nah || F.sekInDeckung <= 4 || dist < 8 || dist > 30) return;
            float T = Mathf.Clamp(dist / 12, .9f, 1.7f), w = Mathf.Atan2(F.sitz.x - ort.x, F.sitz.z - ort.z);
            var ab = new Vector3(ort.x + Mathf.Sin(w) * .5f, ort.y + 1.75f, ort.z + Mathf.Cos(w) * .5f);
            var zu = new Vector3(F.sitz.x + (F.Z() - .5f) * 2.4f, S.ort.y + .2f, F.sitz.z + (F.Z() - .5f) * 2.4f);
            // Nicht auf die eigenen Leute
            foreach (var h in F.alle) if (h != this && h.lebt && Flach(h.ort, zu) < 6) return;
            var v = Wurf(zu - ab, T);
            var scheitel = ab + v * (T / 2) - new Vector3(0, .5f * FALL * T * T / 4, 0);
            bool bahn = F.welt.Sicht(ab, scheitel) && F.welt.Sicht(scheitel, zu + new Vector3(0, .4f, 0));
            if (!WillGranate(F.sekInDeckung, dist, bahn, false)) return;
            F.SperreGranaten(this);
            wurfT = .3f;
            wurfTempo = v;
            wunschYaw = w;
            feuerT = Mathf.Max(feuerT, .9f);
            F.hand.HoltAus(this, .3f);
            F.Rufe(this, "granate");
        }

        // ---------- Schießen in Salven ----------
        void Schiessen(float dt, SpielerBild S, float dist, float zumSpieler, bool ducken, bool festgenagelt, bool eilt, ref float speed)
        {
            feuerT -= dt;
            if (gibtAufT > 0) return; // die Waffe ist schon halb unten
            // Nach Sichtverlust ein paar ungezielte Feuerstöße auf die letzte Stelle (treffen nie). Wer niederhält, bleibt länger dran.
            // Festgenagelt in der Deckung: blind über die Kante. Auf der Flucht nur blind
            bool ueber = festgenagelt && weiss;
            bool ungezielt = !art.fern && !HatSchild && (ueber || flieht.HasValue && sieht || !sieht && weiss && ohneSicht < (rolle == Rolle.Feuer ? 6 : 3.5f));
            float richtung = ungezielt ? Mathf.Atan2(zuletzt.x - ort.x, zuletzt.z - ort.z) : zumSpieler;
            bool zielt = sieht && S.lebt && !ducken && !eilt && Mathf.Abs(Wickle(zumSpieler - yaw)) < .35f;
            if (art.fern)
            {   // erst eine Sekunde aufblitzen, dann ein Schuss; ohne Sicht bricht er ab
                if (!zielt) ladeT = 0;
                else if (ladeT > 0)
                {
                    speed = 0;
                    ladeT -= dt;
                    feuerT = ladeT <= 0 ? 0 : .01f;
                }
                else if (feuerT <= 0) { ladeT = art.vorlauf; feuerT = .01f; }
            }
            else if (HatSchild && zielt && feuerT <= 0)
            {   // Schild zur Seite, dann erst schießen
                offenT = Mathf.Max(offenT, .42f);
                if (offen < .85f) feuerT = .01f;
            }
            if (!sieht && !ungezielt || !S.lebt || ducken && !ueber || feuerT > 0 || magT > 0) return;
            if (Mathf.Abs(Wickle(richtung - yaw)) >= (eilt ? .9f : .35f)) return;
            if (ueber) blindT = .6f;
            var von = Muendung;
            bool brust = true, kopf = true;
            var brustOrt = S.ort + new Vector3(0, S.geduckt ? .8f : 1.25f, 0);
            if (!ungezielt)
            {   // Mündung hinter Dach oder Mauer? Nicht ins eigene Versteck schießen, sondern besser hinstellen
                brust = F.welt.Sicht(von, brustOrt);
                kopf = F.welt.Sicht(von, S.auge);
                if (!brust && !kopf || F.KameradImWeg(this, von, brustOrt)) { Verstellt(brust || kopf); return; }
            }
            else if (F.KameradImWeg(this, von, zuletzt + new Vector3(0, 1.2f, 0))) { feuerT = .3f; return; }
            blockiert = 0;
            Feuere(S, von, brustOrt, dist, ungezielt, (brust && kopf ? 0 : .6f) + (S.geduckt ? .25f : 0));
            feuerstoss++;
            magazin--;
            if (art.fern) { feuerstoss = 0; salve++; feuerT = 2.3f + F.Z() * 1.4f; return; }
            if (feuerstoss < (ueber ? 3 : F.basis.burst * art.salve) + Mathf.Floor(F.Z() * 3)) { feuerT = .11f + F.Z() * .05f; return; }
            feuerstoss = 0;
            if (!ungezielt) salve++;
            feuerT = (ungezielt ? 1.1f : HatSchild ? 1.4f : .7f) + F.Z() * .9f;
            if (magazin > 0) return;
            magazin = Magazin;
            magT = 1.7f;
            F.hand.Lade(this, magT);
            F.Rufe(this, "laden");
        }
        void Verstellt(bool kamerad)
        {
            feuerT = .2f;
            if (++blockiert <= 4) return;
            blockiert = 0;
            pendel = -pendel;
            if (kamerad) { entscheidT = Mathf.Min(entscheidT, .3f); return; }
            if (deckung != null) deckung.gesperrtBis = F.zeit + 10;
            Loslassen();
            zustand = Zustand.Kampf;
            entscheidT = .9f;
        }
        /// Gerechnet wird ab Schulterhöhe, gezeigt wird die Leuchtspur ab der echten Mündung
        public Vector3 Muendung
        {
            get
            {
                float s = Mathf.Sin(yaw), c = Mathf.Cos(yaw), y = ort.y + (blindT > 0 ? 1.4f : geduckt ? .95f : 1.4f);
                return new Vector3(ort.x + .08f * c + .5f * s, y, ort.z - .08f * s + .5f * c);
            }
        }
        void Feuere(SpielerBild S, Vector3 von, Vector3 brust, float dist, bool ungezielt, float verdeckt)
        {
            bool trifft = false;
            if (!ungezielt && F.DarfZielen(this))
            {
                float quer = dist > .5f ? Mathf.Abs(S.tempo.x * (S.ort.z - ort.z) - S.tempo.z * (S.ort.x - ort.x)) / dist : 0;
                trifft = F.Z() < Trefferchance(dist, quer, verdeckt, unterFeuer > 0, F.basis.accuracy * F.stufe.genau * art.ziel, salve);
            }
            var ziel = ungezielt ? zuletzt + new Vector3(0, 1.25f, 0) : brust;
            if (!trifft)
            {   // sichtbar daneben: quer zur Schusslinie am Körper vorbei, seitlich oder darüber
                float w = -.26f + F.Z() * 3.66f, r = .8f + F.Z() * 1.1f;
                float rx = ziel.z - von.z, rz = -(ziel.x - von.x), l = Mathf.Max(.01f, Laenge(rx, rz));
                ziel += new Vector3(rx / l * Mathf.Cos(w) * r, Mathf.Sin(w) * r * .8f, rz / l * Mathf.Cos(w) * r);
            }
            schuesse++;
            F.hand.Schiesse(this, von, ziel, trifft);
        }

        // ---------- Wege ----------
        /// Nächster Punkt auf dem Weg zum Ziel. Neu geplant wird je Gegner höchstens alle 0,6 s, insgesamt zweimal je Schritt
        Vector3? Geh(Vector3 zu, float dt)
        {
            planT -= dt;
            flankeWeg = false;
            if ((wegN == 0 || Flach(wegZiel, zu) > 3 || Mathf.Abs(wegZiel.y - zu.y) > 1.5f) && planT <= 0 && F.DarfPlanen())
            {
                planT = .6f + F.Z() * .3f;
                wegZiel = zu;
                wegI = 0;
                if (!F.welt.Weg(ort, zu, weg, out wegN)) { wegN = 0; planT = 1.5f; }
            }
            return Folge() ?? (Flach(zu, ort) < 2 ? zu : (Vector3?)null);
        }
        Vector3? Folge()
        {
            while (wegI < wegN && Flach(weg[wegI], ort) < (wegI == wegN - 1 ? .3f : .4f)) wegI++;
            aufWeg = wegI < wegN;
            return aufWeg ? weg[wegI] : (Vector3?)null;
        }
        /// Weg in die Flanke: direkt oder in zwei Bögen außen herum; Strecken in Sicht des Spielers zählen vierfach.
        /// Je Schritt wird ein Weg geprüft, der beste gewinnt
        Vector3? GehVerdeckt(Vector3 zu, float dt)
        {
            planT -= dt;
            if (flankeK < 0 && planT <= 0 && (!flankeWeg || Flach(wegZiel, zu) > 5)) flankeK = 0;
            if (flankeK >= 0 && F.DarfPlanen())
            {
                if (flankeK == 0) { probeWert = float.PositiveInfinity; wegZiel = zu; }
                PruefeBogen(zu, flankeK);
                if (++flankeK > 2) { flankeK = -1; planT = 1.2f; }
            }
            return Folge() ?? (Flach(zu, ort) < 2 ? zu : (Vector3?)null);
        }
        void PruefeBogen(Vector3 zu, int k)
        {
            var S = F.spieler;
            int n;
            if (k == 0) { if (!F.welt.Weg(ort, zu, probe, out n)) return; }
            else
            {
                float l = Mathf.Max(.1f, Laenge(flankeAb.x, flankeAb.z)), aussen = k == 1 ? 12 : 26;
                var bogen = (ort + zu) * .5f + new Vector3(flankeAb.x / l * aussen, 0, flankeAb.z / l * aussen);
                if (!F.welt.Boden(bogen, 6, out bogen) || !F.welt.Weg(ort, bogen, probe, out int a) || a >= ECKEN - 1) return;
                if (!F.welt.Weg(bogen, zu, rest, out int b)) return;
                n = a;
                for (int i = 1; i < b && n < ECKEN; i++) probe[n++] = rest[i];
            }
            float wert = 0;
            var auge = S.ort + new Vector3(0, 1.5f, 0);
            var alt = ort;
            for (int i = 0, geprueft = 0; i < n; i++)
            {
                float lang = Flach(alt, probe[i]);
                int teile = Mathf.CeilToInt(lang / 5);
                for (int j = 1; j <= teile && geprueft < 24; j++, geprueft++)
                {
                    var p = alt + (probe[i] - alt) * (j / (float)teile);
                    if (F.welt.Sicht(p + new Vector3(0, 1.2f, 0), auge)) wert += lang / teile * 3;
                }
                wert += lang;
                alt = probe[i];
            }
            if (wert >= probeWert || wert > 160) return;
            probeWert = wert;
            (weg, probe) = (probe, weg);
            wegN = n;
            wegI = 0;
            flankeWeg = true;
        }
        static readonly Vector3[] rest = new Vector3[ECKEN];

        // ---------- Bewegen ----------
        void Bewegen(float dt, Vector3? ziel, float speed, bool ducken, bool eilt, SpielerBild S)
        {
            speed *= art.schild > 0 && !HatSchild ? 1 : art.tempo;
            if (offenT > 0) speed *= .5f;
            if (trefferT > .15f && !Zaeh) speed *= .2f; // Treffer: kurz ins Stocken
            geduckt = ducken;
            float vx = 0, vz = 0;
            if (ziel.HasValue && speed > 0)
            {
                float gx = ziel.Value.x - ort.x, gz = ziel.Value.z - ort.z, gl = Laenge(gx, gz);
                if (gl > .06f)
                {
                    // die letzten Zentimeter weich auslaufen, sonst zittert er um den Punkt
                    float v = zustand == Zustand.Deckung ? Mathf.Min(speed, gl * 7) : speed;
                    vx = gx / gl * v;
                    vz = gz / gl * v;
                }
            }
            float soll = Laenge(vx, vz);
            // Abstand: Kameraden und Spieler nicht durchdringen
            bool platzgebunden = zustand == Zustand.Deckung && soll < .5f;
            if (!platzgebunden)
                for (int i = 0; i < F.alle.Count; i++)
                {
                    var o = F.alle[i];
                    if (o != this && o.lebt) Schiebe(o.ort, .95f, ref vx, ref vz, o.nummer < nummer);
                }
            if (S.lebt) Schiebe(S.ort, 1, ref vx, ref vz, true);
            float v2 = Laenge(vx, vz);
            if (v2 > MAX_TEMPO) { vx *= MAX_TEMPO / v2; vz *= MAX_TEMPO / v2; }
            tempo = new Vector3(Sanft(tempo.x, vx, 8, dt), 0, Sanft(tempo.z, vz, 8, dt));
            versatz *= Mathf.Exp(-4 * dt);
            var neu = ort;
            float weite = Laenge(tempo.x, tempo.z) * dt;
            if (weite > 1e-4f)
            {
                if (F.welt.Rand(ort, ort + tempo * dt, out neu, out var n))
                {   // an der Kante entlanggleiten
                    float rein = tempo.x * n.x + tempo.z * n.z;
                    if (rein < 0) tempo = new Vector3(tempo.x - n.x * rein, 0, tempo.z - n.z * rein);
                    F.welt.Rand(neu, neu + tempo * dt, out neu, out _);
                    if (Flach(neu, ort) < weite * .3f && zustand == Zustand.Kampf && !aufWeg && stehT <= 0) { pendel = -pendel; stehT = .9f + F.Z(); }
                }
                neu.y = F.welt.Hoehe(neu);
                neu.y = Mathf.Abs(neu.y - ort.y) > 1 ? neu.y : Sanft(ort.y, neu.y, 14, dt);
            }
            float schritt = Flach(neu, ort) / dt;
            if (schritt > MAX_TEMPO) Versetze(neu); else ort = neu;
            rennt = eilt && schritt > 2.5f;
            // Klemmt er? neu planen, dann anders entscheiden, zuletzt auf freien Boden rücken
            if (soll > .5f && schritt < Mathf.Min(speed, soll) * .3f && trefferT <= 0)
            {
                klemmt += dt;
                if (klemmt > .7f) Klemmt();
            }
            else klemmt = Mathf.Max(0, klemmt - dt * 2);
            if (soll > .5f && trefferT <= 0 && aufWeg)
            {
                ankerT += dt;
                if (Flach(ankerOrt, ort) > 1) { ankerOrt = ort; ankerT = 0; }
                else if (ankerT > 4) { ankerT = 0; haenger++; letzte = Spur; Klemmt(); }
            }
            else { ankerT = 0; ankerOrt = ort; }
        }
        void Klemmt()
        {
            klemmt = 0;
            pendel = -pendel;
            entscheidT = 0;
            wegN = 0;
            planT = 0;
            flankeK = -1;
            fluchtBis = 0;
            if (zustand == Zustand.Posten) streifeI++;
            if (zustand == Zustand.Suche) suchT = -15;
            if (deckung != null) { deckung.gesperrtBis = F.zeit + 12; Loslassen(); zustand = Zustand.Kampf; }
            if (F.welt.Boden(ort, 2, out var p) && Flach(p, ort) < 1) Versetze(p);
        }
        const float MAX_TEMPO = 8.2f;
        void Versetze(Vector3 p) { versatz += ort - p; vorher += p - ort; ort = p; }
        void Schiebe(Vector3 o, float ab, ref float vx, ref float vz, bool weiche)
        {
            float dx = ort.x - o.x, dz = ort.z - o.z, d2 = dx * dx + dz * dz;
            if (d2 > ab * ab || Mathf.Abs(o.y - ort.y) > 1.5f) return;
            float d = Mathf.Sqrt(d2);
            if (d < .01f) { dx = nummer % 2 == 0 ? .01f : -.01f; dz = .01f; d = .014f; }
            float k = (1 - d / ab) * (weiche ? 4.5f : 2.5f);
            vx += dx / d * k;
            vz += dz / d * k;
        }

        void Drehen(float dt, Vector3? schau, bool weit, SpielerBild S)
        {
            float lauf = Laenge(tempo.x, tempo.z);
            if (schau.HasValue && !(weit && ohneSicht > 3.5f && lauf > .5f)) wunschYaw = Mathf.Atan2(schau.Value.x - ort.x, schau.Value.z - ort.z);
            else if (lauf > .5f && wurfT <= 0 && !(zustand == Zustand.Suche && suchT > 0)) wunschYaw = Mathf.Atan2(tempo.x, tempo.z);
            float max = HatSchild ? art.dreh : 5, rest = Wickle(wunschYaw - yaw);
            yaw = Wickle(yaw + Mathf.Clamp(rest * 9 * dt, -max * dt, max * dt));
        }
    }
}
