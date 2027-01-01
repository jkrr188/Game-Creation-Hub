using System.Collections.Generic;
using UnityEngine;

namespace Mx
{
    /// Verfolgerkamera, Ego-Sicht (Helmsicht) und die ruhige Fahrt um das Motorrad im Menü
    public class Kameramann
    {
        // ---- Zum Nachstellen in Unity ----
        /// Abstand hinter und Höhe über dem Motorrad (Meter), auf der Strecke und auf engen Trails
        const float AB = 3.2f, AB_ENG = 2.75f, HOCH = 1.46f, HOCH_ENG = 1.32f;
        /// In der Luft geht sie so viel weiter weg, bei hohen Sprüngen noch einmal weiter. Aufwärts schaut sie von unten (man sieht, wie hoch es geht), abwärts von oben auf den Landepunkt
        const float FLUG_WEG = .6f, FLUG_TIEF = .5f, FLUG_UEBER = .42f, HOCH_WEG = .9f;
        /// Das Motorrad zieht ihr beim Gasgeben davon und sie läuft beim Bremsen auf (Meter je m/s², höchstens so weit) · an der Kante bleibt sie mit so viel Schwung zurück (m/s)
        const float ZIEHT = .075f, LAEUFT_AUF = .038f, ZUG_MAX = .65f, KANTE = 2.6f, SPUERT = 9;
        /// In der Rampe drückt es sie so viel tiefer und näher heran (Meter)
        const float RAMPE_TIEF = .34f, RAMPE_NAH = .30f;
        /// Landung: So viel Schwung nach unten je m/s Aufprall, höchstens, danach federt sie so schnell und schwingt einmal nach · sie nickt dabei mit (Grad je Meter)
        const float WUCHT = .36f, WUCHT_MAX = 4.6f, FEDER = 8.5f, FEDERT = .38f, NICKT = 5;
        /// Im Sprung schwebt sie so weit zur Seite (Meter), sonst verdeckt das Motorrad den Landepunkt. Liegt es im Whip quer, noch etwas weiter und höher
        const float NEBEN = 1.25f, NEBEN_WHIP = .35f, UEBER_WHIP = .8f;
        /// Sichtfeld: Stoß bei einem gelungenen Moment (Grad bei vollem Schwung), dazu je m/s² Schub
        const float STOSS = 5.5f, SCHUBFELD = .16f;
        /// Sichtfeld im Stand, Zuwachs bei Vollgas (34 m/s). Beim Aufziehen rückt sie etwas nach, damit das Motorrad nicht schrumpft
        const float FELD_RUHE = 56, FELD_TEMPO = 18, NACHRUECKEN = .55f;
        /// Masse der Kamera: so schnell folgt sie der Höhe (1/s) und so wenig schwingt sie nach. Nach einer Landung taucht sie damit kurz ein
        const float MASSE = 8, NACHSCHWINGEN = .72f;
        /// Kurvenlage in Grad je Bogenmaß Schräglage, höchstens so viel · mehr Nicken als so (Grad) macht der Horizont nie mit, und nie schneller (Grad/s)
        const float LAGE = 11, LAGE_MAX = 8.5f, NICK_AUF = 11, NICK_AB = -20, NICKT_MAX = 50;
        /// Mindestabstand zum Boden
        const float BODEN = .55f;
        /// Sturz in der Ego-Sicht: So schnell fährt die Kamera aus dem Helm nach hinten (1/s) · Blende vor und nach dem Zurücksetzen (Sekunden)
        const float HERAUS = 8, ZU = .12f, AUF = .28f;

        public readonly Helmsicht helm;
        public readonly Tempobild linse;
        public bool ego;
        /// Wackeln nach Landung und Sturz, 0…1 und mehr
        public float wackel;
        /// Schwung nach einem gelungenen Moment 0…1 (Fahrwerk.kick, setzt MotocrossAuge)
        public float kick;
        readonly Camera kamera;
        readonly Motorrad rad;
        readonly Strecke T;
        readonly MotorradWerte werte;
        /// Bäume und Felsen (x, y, z, w = Halbmesser), dieselbe Liste wie Fahrwerk.baeume. Darf fehlen
        public List<Vector4> baeume;
        bool warEgo;
        float yaw, menueZeit;
        /// heraus = so viel Helmsicht steckt noch im Bild (1 … 0), dazu der Abstand zu ihr
        float heraus, blende;
        bool lagImBild;
        Vector3 helmWeg;
        Quaternion helmDreh = Quaternion.identity;
        Traeger hoehe, nick;
        /// flug = in der Luft, hochweg = hoch über dem Boden, liegt = Blick auf den gestürzten Fahrer (alle 0…1, weich) · gehoben = Meter höher wegen Hang oder Boden
        float flug, hochweg, liegt, sturzZeit, rollen, kurvenblick, gehoben, feld;
        // ---- Was sie vom Motorrad spürt (Messe) ----
        /// zug = Meter hinterher (+) oder aufgelaufen (−) · wucht = Meter durchgesackt nach der Landung
        Traeger zug, wucht;
        Vector3 ortAlt, fahrt;
        float tempoAlt, schub, steigt, rampe, stoss, abdruck, springtZiel, bildNick, neben, quer, flugSeite = 1;
        bool warLuft;
        /// Auf dieser Seite steht sie im Sprung neben dem Motorrad (−1, 1)
        public float FlugSeite => flugSeite;
        /// Wo das Motorrad aufkommt, wenn nichts mehr passiert, und wie sehr das zählt (0…1, erst bei Sprüngen ab einer halben Sekunde)
        public Vector3 Landepunkt { get; private set; }
        public float Springt { get; private set; }
        public float FlugRest { get; private set; }

        public Kameramann(Camera kamera, Motorrad rad, Strecke T, MotorradWerte werte, Transform wurzel)
        {
            this.kamera = kamera;
            this.rad = rad;
            this.T = T;
            this.werte = werte;
            helm = new Helmsicht();
            linse = new Tempobild(wurzel);
        }

        /// Hart hinter das Motorrad setzen
        public void Springe(Lage l, float blick) { yaw = blick; Zeige(l, 1, true); }
        /// Gelandet: aufprall in m/s, guete 0…1. Eine saubere Landung federt weich durch, eine schlechte staucht
        public void Landung(float aufprall, float guete) => wucht.tempo -= Mathf.Min(Mathf.Max(0, aufprall - 1) * WUCHT * Mathf.Lerp(1.3f, .85f, guete), WUCHT_MAX) * Einstellungen.Wackeln.Zahl * Kraft;
        /// Gut abgedrückt (0…1): Das Motorrad schießt ihr an der Kante weiter davon
        public void Abdruck(float guete) => abdruck = guete;
        /// „Tempo-Effekte“: 0 = Kamera fährt ohne jede eigene Bewegung mit
        float Kraft => Mathf.Clamp01(werte.effekte / .6f);

        /// Beschleunigung, Steigen und Landepunkt aus der gezeigten Lage. Alles ist geglättet, denn sie bewegt das Bild
        void Messe(Lage l, float dt, bool sofort)
        {
            if (sofort || (l.ort - ortAlt).sqrMagnitude > 16)
            {
                zug.Setze(0); wucht.Setze(0);
                schub = steigt = rampe = stoss = abdruck = springtZiel = Springt = FlugRest = 0;
                fahrt = default;
                tempoAlt = l.tempo;
                warLuft = l.luft;
                Landepunkt = l.ort;
            }
            else if (dt > 1e-4f)
            {
                float F(float k) => 1 - Mathf.Exp(-dt * k);
                bool fliegt = l.luft && !l.sturz, ruhig = l.sturz;
                fahrt = Vector3.Lerp(fahrt, (l.ort - ortAlt) / dt, F(fliegt && !warLuft ? 60 : 22));
                steigt = Mathf.Lerp(steigt, fahrt.y, F(12));
                // Ableitung des geglätteten Tempos: unabhängig davon, wie viele Bilder auf einen Rechenschritt kommen
                tempoAlt = ruhig || fliegt ? Mathf.Lerp(tempoAlt, l.tempo, F(20)) : Mathf.Lerp(tempoAlt, l.tempo, F(SPUERT));
                schub = Mathf.Lerp(schub, ruhig || fliegt ? 0 : Mathf.Clamp((l.tempo - tempoAlt) * SPUERT, -22, 14), F(20));
                rampe = Mathf.Lerp(rampe, fliegt || ruhig ? 0 : Mathf.InverseLerp(1.2f, 6, steigt), F(fliegt ? 5 : 9));
                stoss = Mathf.Lerp(stoss, ruhig ? 0 : kick, F(kick > stoss ? 11 : 4));
                if (fliegt && !warLuft && steigt > 1.5f) { zug.tempo += (KANTE * Mathf.Clamp01(steigt / 7) + abdruck) * Kraft; abdruck = 0; }
                warLuft = fliegt;
                zug.Folge(Mathf.Clamp(schub * (schub > 0 ? ZIEHT : LAEUFT_AUF), -ZUG_MAX, ZUG_MAX) * Kraft, 6, .75f, dt);
                wucht.Folge(0, FEDER, FEDERT, dt);
                FlugRest = 0;
                if (fliegt)
                {
                    // Wurfbahn bis zum Boden, in groben Schritten, das letzte Stück dazwischen
                    float g = werte.schwerkraft, vorher = l.ort.y - T.Sicht(l.ort.x, l.ort.z);
                    for (float t = .08f; t < 5; t += .08f)
                    {
                        var p = l.ort + fahrt * t;
                        float h = T.Sicht(p.x, p.z), frei = p.y - g * t * t / 2 - h;
                        if (frei <= 0)
                        {
                            FlugRest = t - .08f * Mathf.Clamp01(-frei / Mathf.Max(.01f, vorher - frei));
                            p = l.ort + fahrt * FlugRest;
                            p.y = T.Sicht(p.x, p.z);
                            Landepunkt = Springt < .02f ? p : Vector3.Lerp(Landepunkt, p, F(14));
                            break;
                        }
                        vorher = frei;
                    }
                }
                Springt = Mathf.Lerp(Springt, springtZiel = fliegt ? Mathf.Max(springtZiel, Mathf.InverseLerp(.3f, .7f, FlugRest)) : 0, F(fliegt ? 5 : 9));
            }
            if (sofort || dt <= 1e-4f) tempoAlt = l.tempo;
            ortAlt = l.ort;
        }

        public void Beruhige(float dt) => wackel = Mathf.Max(0, wackel - dt * 2.5f);

        public void Zeige(Lage l, float dt, bool sofort)
        {
            float F(float k) => sofort ? 1 : 1 - Mathf.Exp(-dt * k);
            float v = Mathf.Abs(l.tempo);
            float ziel = l.sturz ? yaw * Mathf.Rad2Deg : (l.yaw - l.whip) * Mathf.Rad2Deg;
            if (lagImBild && !l.sturz) yaw = ziel * Mathf.Deg2Rad; // wieder aufgestanden: gleich richtig dahinter, solange das Bild noch dunkel ist
            yaw = Mathf.LerpAngle(yaw * Mathf.Rad2Deg, ziel, F(6.5f + 2 * l.enge)) * Mathf.Deg2Rad;
            sturzZeit = l.sturz ? sturzZeit + dt : 0;
            liegt = l.sturz ? Mathf.Lerp(liegt, 1, F(4)) : 0;
            float hoch = l.sturz ? Mathf.Lerp(l.ort.y, l.fahrer.y - .3f, liegt) : l.ort.y;
            bool ruck = sofort || Mathf.Abs(hoch - hoehe.wert) > 6; // zurückgesetzt
            if (ruck) hoehe.Setze(hoch); else hoehe.Folge(hoch, l.sturz ? 5 : MASSE, l.sturz ? 1 : NACHSCHWINGEN, dt);
            var vorn = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            var rauf = Vector3.up;
            // Im Sturz zählt nur der erste Schlag, danach bleibt das Bild ruhig
            float stark = Einstellungen.Wackeln.Zahl * wackel * wackel * .16f * (1 - Mathf.SmoothStep(0, 1, sturzZeit / .4f));
            var zittern = new Vector3(Mathf.PerlinNoise(Time.time * 19, 1) - .5f, Mathf.PerlinNoise(2, Time.time * 23) - .5f, 0) * stark;

            helm.effekte = werte.effekte;
            helm.wackeln = Einstellungen.Wackeln.Zahl;
            helm.winkel = werte.sicht;
            Messe(l, dt, sofort);
            linse.Fahrt(l.sturz ? 0 : v, werte.effekte, ego && !l.sturz, Springt);
            // Zurückgesetzt wird mit einem Lidschlag statt mit einem harten Schnitt
            if (sofort) blende = 0;
            else if (l.sturz) blende = Mathf.Clamp01(1 - l.sturzRest / ZU);
            else blende = lagImBild ? Mathf.Max(blende, .7f) : Mathf.Max(0, blende - dt / AUF);
            lagImBild = l.sturz;
            linse.Blende(blende);
            if (ego && !l.sturz)
            {
                heraus = 0;
                (helm.landung, helm.springt, helm.stoss) = (Landepunkt, Springt, stoss);
                helm.Zeige(rad.koerper, l, kamera, dt, sofort || !warEgo);
                warEgo = true;
                return;
            }
            bool neu = sofort || warEgo, geworfen = warEgo && l.sturz && !sofort;
            var (helmOrt, helmBlick) = (kamera.transform.position, kamera.transform.rotation);
            warEgo = false;

            bool fliegt = l.luft && !l.sturz;
            float kraft = Kraft;
            flug = Mathf.Lerp(flug, fliegt ? 1 : 0, F(fliegt ? 5 : 3.5f));
            hochweg = Mathf.Lerp(hochweg, fliegt ? Mathf.InverseLerp(2, 9, l.ort.y - T.Sicht(l.ort.x, l.ort.z)) : 0, F(2.4f));
            kurvenblick = Mathf.Lerp(kurvenblick, l.luft ? 0 : l.lenk * Mathf.Lerp(4, 17, l.enge), F(5));
            rollen = Mathf.Lerp(rollen, l.luft || Einstellungen.Horizont.An ? 0 : Mathf.Clamp(l.kipp * Mathf.Lerp(5.5f, LAGE, kraft), -LAGE_MAX, LAGE_MAX), F(6)); // im Anlieger legt sie sich mit
            v *= 1 - liegt;
            float schnell = Mathf.SmoothStep(0, 1, v / 32) * kraft; // Tempo-Effekte aus: Das Sichtfeld bleibt stehen

            float ab = Mathf.Lerp(AB, AB_ENG, l.enge) + v * .007f - NACHRUECKEN * schnell + flug * FLUG_WEG + hochweg * HOCH_WEG + liegt * .8f + (zug.wert - rampe * RAMPE_NAH * kraft) * (1 - liegt);
            float ueber = Mathf.Lerp(HOCH, HOCH_ENG, l.enge) - l.ducken * .12f - flug * Mathf.Lerp(FLUG_TIEF, -FLUG_UEBER, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(3, -7, steigt)) * kraft) + hochweg * .25f + liegt * .3f
                - rampe * RAMPE_TIEF * kraft * (1 - liegt);
            float fern = Einstellungen.Abstand.Zahl; // Wahl des Spielers
            ab *= fern;
            ueber *= Mathf.Lerp(1, fern, .55f);
            var fuss = new Vector3(l.ort.x, hoehe.wert, l.ort.z);
            if (l.sturz)
            {
                fuss.x = Mathf.Lerp(fuss.x, l.fahrer.x, liegt);
                fuss.z = Mathf.Lerp(fuss.z, l.fahrer.z, liegt);
            }
            if (Springt < .05f && Mathf.Abs(kurvenblick) > 2) flugSeite = Mathf.Sign(kurvenblick); // je Sprung eine Seite, kein Pendeln
            quer = Mathf.Lerp(quer, Springt * Mathf.Clamp01(Mathf.Abs(l.whip) / 1.1f), F(4));
            neben = sofort ? 0 : Mathf.Lerp(neben, Springt * flugSeite * (NEBEN + NEBEN_WHIP * quer) * kraft * (1 - liegt), F(4));
            ueber += quer * UEBER_WHIP * kraft;
            float herum = -Mathf.Atan(neben / ab) * Mathf.Rad2Deg;
            vorn = Quaternion.AngleAxis(herum, rauf) * vorn;
            WeicheAus(fuss, ref vorn, ref ab, ueber, dt, sofort);
            var rechts = new Vector3(vorn.z, 0, -vorn.x);
            float schlingert = Mathf.Clamp01(l.wackeln) * (1 - liegt);
            zittern += (rechts * (Mathf.Sin(l.wackelPhase) * .012f) + rauf * ((Mathf.PerlinNoise(Time.time * 17, 4) - .5f) * .03f)) * schlingert * Einstellungen.Wackeln.Zahl;
            var ort = fuss - vorn * ab + rauf * (ueber + wucht.wert * (1 - liegt));
            // Boden unter der Kamera oder ein Hang zwischen ihr und dem Motorrad: höher gehen, schnell hinauf und langsam zurück
            float noetig = Mathf.Max(0, T.Sicht(ort.x, ort.z) + BODEN - ort.y);
            for (int i = 1; i < 6; i++)
            {
                var q = Vector3.Lerp(fuss + rauf * 1.2f, ort, i / 6f);
                float h = T.Sicht(q.x, q.z) + .35f - q.y;
                if (h > 0) noetig = Mathf.Max(noetig, h * 6f / i);
            }
            gehoben = Mathf.Lerp(gehoben, noetig, neu ? 1 : F(noetig > gehoben ? 16 : 3));
            ort.y = Mathf.Max(ort.y + gehoben, T.Sicht(ort.x, ort.z) + .35f);
            var voraus = Quaternion.AngleAxis(kurvenblick - herum, rauf) * vorn; // schaut in die Kurve hinein
            var blick = fuss + voraus * Mathf.Lerp(2.5f + v * .12f, .2f, liegt) + rauf * (Mathf.Lerp(1.12f, .5f, liegt) - l.ducken * .06f);
            // In der Luft schaut sie dem Motorrad nach, aber der Horizont kippt nur langsam und nie weit
            blick.y = Mathf.Lerp(blick.y, l.ort.y + 1.0f, flug * .6f);
            var weg = blick - ort;
            float flach = Mathf.Sqrt(weg.x * weg.x + weg.z * weg.z), neigt = Mathf.Atan2(weg.y, Mathf.Max(.1f, flach)) * Mathf.Rad2Deg;
            if (liegt <= 0) neigt = Mathf.Clamp(neigt, NICK_AB, NICK_AUF);
            neigt += wucht.wert * NICKT * (1 - liegt);
            if (Springt > .01f)
            {   // Der Landepunkt bleibt im Bild, auch bei sehr hohen Sprüngen
                var hin = Landepunkt - ort;
                float runter = Mathf.Atan2(hin.y, Mathf.Max(1, Mathf.Sqrt(hin.x * hin.x + hin.z * hin.z))) * Mathf.Rad2Deg;
                neigt = Mathf.Lerp(neigt, Mathf.Min(neigt, runter + feld * .34f), Springt);
            }
            if (neu || ruck) nick.Setze(neigt); else nick.Folge(neigt, 7, 1, dt);
            bildNick = neu || ruck || liegt > 0 ? nick.wert : bildNick + Mathf.Clamp(nick.wert - bildNick, -NICKT_MAX * dt, NICKT_MAX * dt);
            kamera.transform.position = ort + zittern;
            float seite = Mathf.Atan2(weg.x, weg.z) * Mathf.Rad2Deg;
            kamera.transform.rotation = Quaternion.Euler(-bildNick - zittern.y * 14, seite + zittern.x * 14, rollen);
            if (geworfen)
            {   // .8: gleich hinter den Helm, sonst sähe man ihn von innen
                heraus = .8f;
                helmWeg = helmOrt - kamera.transform.position;
                helmDreh = helmBlick * Quaternion.Inverse(kamera.transform.rotation);
            }
            if (heraus > .002f)
            {
                kamera.transform.position += helmWeg * heraus;
                kamera.transform.rotation = Quaternion.Slerp(Quaternion.identity, helmDreh, heraus) * kamera.transform.rotation;
                heraus = sofort ? 0 : heraus * Mathf.Exp(-dt * HERAUS);
            }
            float feldZiel = FELD_RUHE + FELD_TEMPO * schnell + 3 * flug + Einstellungen.Sichtfeld.Zahl;
            feld = neu ? feldZiel : Mathf.Lerp(feld, feldZiel, F(3.5f));
            kamera.fieldOfView = feld + (STOSS * stoss + SCHUBFELD * Mathf.Max(0, schub)) * kraft;
            kamera.nearClipPlane = .12f;
        }

        // ---- Freie Sicht: Steht ein Stamm zwischen Kamera und Motorrad, schwenkt sie seitlich vorbei oder rückt davor ----
        const float FELD = 8, DICK = 3.5f; // Kantenlänge eines Rasterfelds, dickstes Hindernis
        static readonly float[] SCHWENK = { 0, 9, 18, 28 };
        List<Vector4> rasterVon;
        int rasterZahl, breit;
        int[] erster, naechster;
        float schwenk, schwenkZiel, naeher = 1, naeherZiel = 1, bleibt;

        /// Tausende Bäume: einmal nach Feldern sortiert, neu nur, wenn die Liste sich ändert
        void Raster()
        {
            if (rasterVon == baeume && rasterZahl == baeume.Count) return;
            rasterVon = baeume;
            rasterZahl = baeume.Count;
            breit = Mathf.CeilToInt(T.weit / FELD) + 1;
            erster = new int[breit * breit];
            naechster = new int[rasterZahl];
            System.Array.Fill(erster, -1);
            for (int i = 0; i < rasterZahl; i++)
            {
                int f = Spalte(baeume[i].z - T.z0) * breit + Spalte(baeume[i].x - T.x0);
                naechster[i] = erster[f];
                erster[f] = i;
            }
        }
        int Spalte(float a) => Mathf.Clamp(Mathf.FloorToInt(a / FELD), 0, breit - 1);

        /// Wie weit man von a (Motorrad) nach c (Kamera) kommt, bevor ein Stamm im Weg steht: 1 = ganz frei
        float Frei(Vector3 a, Vector3 c, float rand)
        {
            float dx = c.x - a.x, dz = c.z - a.z, lang = Mathf.Sqrt(dx * dx + dz * dz), frei = 1;
            if (lang < .1f) return 1;
            dx /= lang;
            dz /= lang;
            int x0 = Spalte(Mathf.Min(a.x, c.x) - DICK - T.x0), x1 = Spalte(Mathf.Max(a.x, c.x) + DICK - T.x0);
            int z0 = Spalte(Mathf.Min(a.z, c.z) - DICK - T.z0), z1 = Spalte(Mathf.Max(a.z, c.z) + DICK - T.z0);
            for (int j = z0; j <= z1; j++)
                for (int i = x0; i <= x1; i++)
                    for (int n = erster[j * breit + i]; n >= 0; n = naechster[n])
                    {
                        var b = baeume[n];
                        float rx = b.x - a.x, rz = b.z - a.z, r = Mathf.Max(.15f, b.w - .3f) + rand; // in w steckt die Lenkerbreite
                        float quer = rx * dz - rz * dx;
                        if (Mathf.Abs(quer) >= r) continue;
                        float vor = rx * dx + rz * dz - Mathf.Sqrt(r * r - quer * quer);
                        if (vor < .4f || vor > lang + .25f) continue; // direkt neben dem Motorrad oder erst hinter der Kamera
                        if (Mathf.Lerp(a.y, c.y, vor / lang) > b.y + 4) continue; // darüber hinweg
                        frei = Mathf.Min(frei, (vor - .2f) / lang);
                    }
            return frei;
        }

        void WeicheAus(Vector3 fuss, ref Vector3 vorn, ref float ab, float ueber, float dt, bool sofort)
        {
            float bestes = 1, winkel = 0;
            if (baeume != null && baeume.Count > 0)
            {
                Raster();
                var a = fuss + Vector3.up * .9f;
                bestes = -1;
                float seite = schwenkZiel < 0 ? -1 : 1;
                // Kleinster Schwenk mit freier Sicht, zuerst auf der Seite, auf der die Kamera schon ist
                for (int k = 0; k < SCHWENK.Length * 2 - 1 && bestes < 1; k++)
                {
                    float w = SCHWENK[(k + 1) / 2] * (k % 2 == 1 ? seite : -seite);
                    var c = fuss - Quaternion.AngleAxis(w, Vector3.up) * vorn * ab + Vector3.up * ueber;
                    float frei = Frei(a, c, w == 0 ? .3f : .2f);
                    if (frei > bestes + .02f) { bestes = frei; winkel = w; }
                }
            }
            // Einen Moment dort bleiben, sonst pendelt sie zwischen zwei Stämmen
            if (winkel != 0 || bestes < 1)
            {
                schwenkZiel = winkel;
                naeherZiel = bestes;
                bleibt = .35f;
            }
            else if ((bleibt -= dt) <= 0)
            {
                schwenkZiel = 0;
                naeherZiel = 1;
            }
            float F(float k) => sofort ? 1 : 1 - Mathf.Exp(-dt * k);
            schwenk = Mathf.Lerp(schwenk, schwenkZiel, F(schwenkZiel == 0 ? 2.5f : 6));
            naeher = Mathf.Lerp(naeher, naeherZiel, F(naeherZiel < naeher ? 11 : 2.5f));
            vorn = Quaternion.AngleAxis(schwenk, Vector3.up) * vorn;
            ab = Mathf.Max(Mathf.Min(ab, 1.7f), ab * naeher);
        }

        /// Feste Ansicht neben dem Motorrad: ab = rechts, hoch, vorn (für Bilder)
        public void Fest(Lage l, Vector3 ab, float winkel)
        {
            linse.Still();
            var q = Quaternion.Euler(0, (l.yaw - l.whip) * Mathf.Rad2Deg, 0);
            Stelle(l.ort + q * ab, l.ort + Vector3.up * .85f, winkel);
        }
        /// Steil auf den Boden 2 m vor dem Vorderrad, um seine Schärfe zu beurteilen
        public void Boden(Lage l)
        {
            var vorn = Quaternion.Euler(0, l.yaw * Mathf.Rad2Deg, 0) * Vector3.forward; var p = l.ort + vorn * 2.75f; p.y = T.Sicht(p.x, p.z);
            Stelle(p - vorn * 1.3f + Vector3.up * .8f, p, 60);
        }
        void Stelle(Vector3 ort, Vector3 ziel, float winkel)
        {
            ort.y = Mathf.Max(ort.y, T.Sicht(ort.x, ort.z) + .3f);
            kamera.transform.SetPositionAndRotation(ort, Quaternion.LookRotation(ziel - ort));
            kamera.fieldOfView = winkel;
            kamera.nearClipPlane = .12f;
        }

        /// Menü: pendelt langsam vor dem stehenden Motorrad, das rechts im Bild steht, weil links das Menü liegt
        public void Menue(Lage l, float dt)
        {
            warEgo = false;
            linse.Schau(4.3f);
            menueZeit += dt;
            float winkel = l.yaw * Mathf.Rad2Deg + 38 + 16 * Mathf.Sin(menueZeit * .11f);
            var weg = Quaternion.Euler(0, winkel, 0) * Vector3.forward;
            var ort = l.ort + weg * 4.3f + Vector3.up * (1.15f + .15f * Mathf.Sin(menueZeit * .17f));
            var rechts = Vector3.Cross(Vector3.up, -weg).normalized;
            Stelle(ort, l.ort + Vector3.up * 1.0f - rechts * 1.15f, 44);
        }
        // ---- Werkstatt, zum Nachstellen in Unity ----
        /// Je Ansicht: Ziel am Bike (rechts, hoch, vorn in Metern) · Winkel um das Bike (0 = von vorn, 90 = von rechts, −90 = von links) · Abstand · Höhe über dem Ziel · Sichtfeld · pendelt so weit hin und her (Grad)
        static (Vector3 ziel, float winkel, float ab, float hoch, float feld, float pendel) Ansicht(Blick b) => b switch
        {
            Blick.Motor => (new(.05f, .56f, .05f), 80, 1.9f, .22f, 34, 7),
            Blick.Auspuff => (new(.09f, .76f, -.60f), 116, 1.9f, .22f, 34, 7),
            Blick.Kette => (new(-.06f, .40f, -.62f), -108, 1.8f, .22f, 34, 7),
            Blick.Fahrwerk => (new(0, .66f, .50f), 46, 2.4f, .12f, 34, 8),
            Blick.Reifen => (new(0, .36f, .58f), 48, 2.3f, .16f, 34, 8),
            Blick.Bremse => (new(-.06f, .36f, .72f), -80, 1.5f, .14f, 34, 6),
            Blick.Lenker => (new(0, 1.10f, .24f), 158, 1.5f, .42f, 36, 8),
            Blick.Schutz => (new(0, .78f, .34f), 34, 3.1f, .15f, 36, 8),
            Blick.Fahrer => (new(0, .92f, .02f), 48, 5.0f, .20f, 38, 0),
            _ => (new(0, .62f, .08f), 66, 4.6f, .38f, 38, 20),
        };
        /// So schnell fährt sie zur nächsten Stelle (1/s) · beim Outfit dreht sie so schnell um den Fahrer (Grad/s), nach dem Drehen von Hand wartet sie kurz
        const float ZUR_STELLE = 3.6f, UMLAUF = 13, WARTET = 2.5f;
        /// Hintergrund wird ab so viel Metern hinter dem Bike weich und ist nach so vielen ganz unscharf
        const float SCHARF = 1.1f, WEICH = 11;
        Blick garageBlick;
        Vector3 gZiel;
        float gWinkel, gAb, gHoch, gFeld, gDreh, gRuhe;

        /// mitte und breite = wo neben der Tafel Platz ist (Anteil der Bildbreite) · ziehen = von Hand gedreht in Grad
        public void Garage(Lage l, Blick blick, float ziehen, float mitte, float breite, float dt, bool neu)
        {
            warEgo = false;
            menueZeit += dt;
            if (neu || blick != garageBlick)
            {
                // Was von Hand gedreht war, geht in den Weg zur neuen Stelle über. Nie mehr als eine halbe Drehung
                gWinkel = Mathf.DeltaAngle(0, gWinkel + gDreh);
                gDreh = 0;
                gRuhe = 0;
                garageBlick = blick;
            }
            var (ziel, winkel, ab, hoch, feld, pendel) = Ansicht(blick);
            gRuhe -= dt;
            if (Mathf.Abs(ziehen) > .001f) { gDreh += ziehen; gRuhe = WARTET; }
            else if (blick == Blick.Fahrer && gRuhe <= 0) gDreh += UMLAUF * dt;
            // Schmaler Platz: weiter weg, sonst ragt das Bike hinter die Tafel
            ab *= Mathf.Clamp(.45f / Mathf.Max(.1f, breite), 1, 1.6f);
            float k = neu ? 1 : 1 - Mathf.Exp(-dt * ZUR_STELLE);
            gZiel = Vector3.Lerp(gZiel, ziel, k);
            gWinkel = Mathf.Lerp(gWinkel, winkel, k);
            gAb = Mathf.Lerp(gAb, ab, k);
            gHoch = Mathf.Lerp(gHoch, hoch, k);
            gFeld = Mathf.Lerp(gFeld, feld, k);
            float rund = l.yaw * Mathf.Rad2Deg + gWinkel + gDreh + pendel * Mathf.Sin(menueZeit * .3f);
            var weg = Quaternion.Euler(0, rund, 0) * Vector3.forward;
            var mittig = l.ort + Quaternion.Euler(-l.neig * Mathf.Rad2Deg, l.yaw * Mathf.Rad2Deg, l.kipp * Mathf.Rad2Deg) * gZiel;
            var rechts = Vector3.Cross(Vector3.up, -weg).normalized;
            // Neben die Tafel rücken: Kamera und Ziel gemeinsam, so bleibt das Bike unverzerrt
            var schieb = rechts * ((2 * mitte - 1) * Mathf.Tan(gFeld * .5f * Mathf.Deg2Rad) * kamera.aspect * gAb);
            linse.Schau(gAb - 2.2f + SCHARF, WEICH);
            Stelle(mittig + weg * gAb + Vector3.up * gHoch - schieb, mittig - schieb, gFeld);
        }
        /// Sturmfront am Start: erst der Blick zurück auf die Wand, dann hinter das Motorrad. t = 0 … 1
        public void BlickZurueck(Lage l, float t)
        {
            linse.Still();
            float weich = Mathf.SmoothStep(0, 1, t);
            var vorn = new Vector3(Mathf.Sin(l.yaw), 0, Mathf.Cos(l.yaw));
            var seite = new Vector3(vorn.z, 0, -vorn.x);
            var ort = l.ort + vorn * Mathf.Lerp(5.5f, 3.2f, weich) + seite * Mathf.Lerp(1.6f, 3.4f, weich) + Vector3.up * 1.5f;
            Stelle(ort, l.ort + Vector3.up * 1.6f - vorn * 6, 58);
        }
    }
}
