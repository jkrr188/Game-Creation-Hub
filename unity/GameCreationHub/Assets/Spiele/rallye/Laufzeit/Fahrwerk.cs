using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rallye
{
    /// Stellwerte wie im Browser-Spiel (games/rallye, tune). kopf, sicht und stimme wirken nur auf Bild und Ton
    [Serializable] public class WagenWerte
    {
        public float spitze = 170 / 3.6f, haftung = 5, stabil = .55f, lenkung = 1, kopf = 1, sicht = 62, stimme = 1;
        public WagenWerte Kopie() => (WagenWerte)MemberwiseClone();
        /// Zählt die Zeit als Bestzeit? Nur mit unveränderten Fahrwerten
        public bool Wertung { get { var w = new WagenWerte(); static bool Gleich(float a, float b) => Mathf.Abs(a - b) < .002f * b; return Gleich(spitze, w.spitze) && Gleich(haftung, w.haftung) && Gleich(stabil, w.stabil) && Gleich(lenkung, w.lenkung); } }
    }

    /// Eingabe: gas −1…1 (− = Bremse, im Stand rückwärts), lenken −1 links … 1 rechts. taste = kommt von einer Taste (0 oder 1), wird dann sanft aufgezogen
    public struct Steuer { public float gas, lenken; public bool handbremse, zuruecksetzen, taste; }

    /// Reifen auf einem Belag: ab welchem Schräglauf (rad) und Längsschlupf die Haftung am größten ist, und wie weit sie danach abfällt (form)
    public struct Reifen { public float quer, laengs, form; }

    /// Fahrphysik: starrer Körper auf vier gefederten Rädern, Reifen mit gemeinsamem Schlupf längs und quer, Allrad mit Sperren.
    /// Schritt() rechnet genau 1/60 s, innen in acht Teilschritten. Ohne Unity-Physik, damit sich alles außerhalb testen lässt.
    public class Fahrwerk
    {
        public const float DT = 1 / 60f, G = 9.81f, MASSE = 1240, SCHWERPUNKT = .44f, EINFEDERN = .15f, AUSFEDERN = .12f; const int TEILE = 8;
        const float FEDER = 30000, DRUCK = 2700, ZUG = 3500, STABI_V = 13000, STABI_H = 15000, RADTRAEGHEIT = 1.7f, MOMENT = 345;
        static readonly Vector3 TRAEGHEIT = new(1550, 1700, 520);
        /// Gesamtübersetzung je Gang, passend zu den Gangtempi der Browser-Version (10, 17, 24, 32, 41, 53 m/s bei 7300/min)
        static readonly float[] GANG = { 24.8f, 24.8f, 14.6f, 10.4f, 7.8f, 6.1f, 4.7f }; public const float BEGRENZER = 7600, LEERLAUF = 950;

        public readonly Strecke T; public WagenWerte B;
        public Vector3 com, v, w; public Quaternion q = Quaternion.identity;
        public readonly float[] weg = new float[4], dreh = new float[4], winkel = new float[4], schlupf = new float[4], last = new float[4]; readonly float[] wegAlt = new float[4]; readonly Vector3[] normal = new Vector3[4];
        public float lenk, gas, bremse, drehzahl = LEERLAUF, schaltet, ladedruck; public int gang = 1; public bool luft, hand; float rueckUhr, taste;
        /// driftSoll = gewünschter Driftwinkel (rad), handNach = Handbremse, klingt nach dem Loslassen langsam aus. ohneAnstoss nur für Messungen
        float driftSoll, handNach; public bool ohneAnstoss;

        // Stand der Wertung
        public float s, quer, prog, zeit, strafe, schaden, luftZeit, letzterFlug, weiteFlug; public int kontakte, resets; public readonly List<float> zwischen = new(); public bool imZiel; float ruhe, liegt, weit, flugS;
        public Action<float> Kontakt; public Action<float> Landung; public Action<int, float> Sektor; public Action Ziel; public Action<string> Zurueck;

        public Vector3 Vorn => q * new Vector3(0, 0, 1); public Vector3 Oben => q * new Vector3(0, 1, 0); public Vector3 Rechts => q * new Vector3(1, 0, 0);
        public float Tempo => Vector3.Dot(v, Vorn); public float Quertempo => Vector3.Dot(v, Rechts); public float Gier => w.y; public Vector3 beschl;
        /// Driftwinkel in rad: Fahrtrichtung gegen Wagenrichtung, + = rutscht nach rechts
        public float Drift => Tempo > 3 ? Mathf.Atan2(Quertempo, Tempo) : 0;
        public float Gesamtzeit => zeit + strafe;
        public readonly Reifen reifen; public float Mu => T.Haftung * (.55f + .09f * B.haftung);

        public Fahrwerk(Strecke t, WagenWerte b)
        {
            T = t; B = b; reifen = t.variante switch { 0 => new Reifen { quer = .19f, laengs = .17f, form = 1.30f }, 1 => new Reifen { quer = .125f, laengs = .11f, form = 1.42f }, _ => new Reifen { quer = .21f, laengs = .20f, form = 1.26f } };
            foreach (var h in t.Hindernisse) { int k = (int)(h.x / 16) * 4096 + (int)(h.z / 16); if (!nahe.TryGetValue(k, out var l)) nahe[k] = l = new List<Hindernis>(); l.Add(h); }
            Neustart();
        }
        readonly Dictionary<int, List<Hindernis>> nahe = new();

        public void Neustart() { zeit = strafe = schaden = 0; kontakte = resets = 0; zwischen.Clear(); imZiel = false; prog = T.Start; Setze(T.Start, 0); }
        /// Zurück auf die Bahnmitte. Kostet 3 Sekunden
        public void Zuruecksetzen(string warum) { resets++; strafe += 3; Setze(Mathf.Max(T.Start, prog - 3), 5); Zurueck?.Invoke(warum); }

        public void Setze(float ort, float tempo)
        {
            var p = T.Bei(ort); s = prog = ort; quer = 0; var fuss = T.Ort(ort, 0, out float yaw);
            q = Quaternion.AngleAxis(yaw * Mathf.Rad2Deg, new Vector3(0, 1, 0)) * Quaternion.AngleAxis(-Mathf.Atan(p.steigung) * Mathf.Rad2Deg, new Vector3(1, 0, 0)) * Quaternion.AngleAxis(Mathf.Atan(p.neigung) * Mathf.Rad2Deg, new Vector3(0, 0, 1));
            com = fuss + Oben * (SCHWERPUNKT + .01f); v = Vorn * tempo; w = default; driftSoll = handNach = 0; lenk = gas = bremse = taste = ruhe = liegt = weit = luftZeit = schaltet = rueckUhr = ladedruck = 0; luft = false; gang = 1; drehzahl = LEERLAUF; beschl = default;
            for (int i = 0; i < 4; i++) { weg[i] = wegAlt[i] = schlupf[i] = 0; dreh[i] = tempo / Masse.RAD; last[i] = MASSE * G / 4; normal[i] = new Vector3(0, 1, 0); }
        }

        static float K(float x, float a, float b) => Mathf.Clamp(x, a, b);
        static float Geh(float a, float b, float d) => a + Mathf.Clamp(b - a, -d, d);

        /// Ein fester Schritt von 1/60 s
        public void Schritt(Steuer e)
        {
            if (e.zuruecksetzen && !imZiel) { Zuruecksetzen("Zurück auf der Strecke"); return; }
            if (!imZiel) zeit += DT; Pedale(ref e); Lenkung(e); Getriebe(e);
            for (int i = 0; i < 4; i++) { var p = Radort(i); float h = T.Hoch(p.x, p.z); normal[i] = new Vector3(h - T.Hoch(p.x + .35f, p.z), .35f, h - T.Hoch(p.x, p.z + .35f)).normalized; }
            var vorher = v; bool warLuft = luft; float fall = -Vector3.Dot(v, normal[0]); for (int i = 0; i < TEILE; i++) Teil(DT / TEILE);
            beschl += ((v - vorher) * (1 / DT) - beschl) * .16f; Flug(warLuft, fall); Anstossen(); Ordnen();
        }

        Vector3 Radort(int i) { var m = Masse.Radmitte(i); m.y -= SCHWERPUNKT; return com + q * m; }

        /// Pedale: Eine Taste zieht das Gas in 0,2 s auf und die Bremse in 0,1 s. Antippen gibt also halbes Gas
        void Pedale(ref Steuer e)
        {
            float g = K(e.gas, -1, 1), tempo = Tempo; bool rueckwaerts = tempo < -.3f; hand = e.handbremse;
            float willGas = rueckwaerts ? Mathf.Max(0, -g) : Mathf.Max(0, g), willBremse = rueckwaerts ? Mathf.Max(0, g) : Mathf.Max(0, -g);
            // Im Stand erst 0,35 s bremsen, dann rückwärts
            rueckUhr = g < 0 && tempo < .5f ? rueckUhr + DT : 0; bool rueck = rueckUhr > .35f || rueckwaerts && g < 0; if (rueck) { willGas = -g * .6f; willBremse = 0; gang = -1; } else if (gang < 0 && g >= 0 && tempo > -.5f) gang = 1;
            gas = Geh(gas, willGas, DT * (willGas > gas ? e.taste ? 4.8f : 14 : 11)); bremse = Geh(bremse, willBremse, DT * (willBremse > bremse ? e.taste ? 9 : 20 : 12));
        }

        /// Voller Einschlag = so viel, wie die Vorderreifen bei diesem Tempo tragen. Dadurch fühlt sich die Taste wie ein Lenkrad an.
        /// Die Räder zeigen dabei von selbst in Fahrtrichtung, der Spieler lenkt also immer die Bahn, auch quer.
        /// Lenkung, Gas, Bremse und Handbremse bestimmen zusammen, wie quer der Wagen stehen soll (driftSoll), Teil() führt ihn dorthin
        void Lenkung(Steuer e)
        {
            float tempo = Tempo, u = Mathf.Max(Mathf.Abs(tempo), 1), stick = K(e.lenken, -1, 1);
            if (e.taste) { bool weg = Mathf.Abs(stick) < Mathf.Abs(taste) || stick * taste < 0; taste = Geh(taste, stick, DT * (weg ? 8 : 4.8f / (1 + u / 45))); stick = taste; } else taste = stick;
            handNach = Geh(handNach, hand ? 1 : 0, DT * (hand ? 9 : 1.8f)); float mitGas = T.variante switch { 0 => .65f, 1 => .25f, _ => .60f };
            float quer = -stick * B.lenkung * (reifen.quer * (.65f + mitGas * gas + .3f * bremse) * Mathf.Lerp(1, .6f, (u - 20) / 25) + .38f * handNach); driftSoll += (quer - driftSoll) * (Mathf.Abs(quer) > Mathf.Abs(driftSoll) ? .20f : .12f);
            float halt = Mu * G, bogen = Mathf.Atan(Masse.RADSTAND * halt * 1.02f / (u * u)), grenze = Mathf.Min(.58f, bogen + reifen.quer * Mathf.Lerp(.95f, .72f, u / 35) + .10f * handNach) * B.lenkung;
            float gegen = K(Drift * (.3f + B.stabil * .6f), -.55f, .55f) * K((tempo - 4) / 5, 0, 1); // Räder in Fahrtrichtung drehen
            float ziel = K(stick * grenze + gegen, -.62f, .62f); bool zurueck = Mathf.Abs(ziel) < Mathf.Abs(lenk) || ziel * lenk < 0;
            lenk = Geh(lenk, ziel, DT * (3.2f / (1 + u / 30)) * (zurueck ? 2 : 1) * Mathf.Max(.7f, B.lenkung));
        }

        void Getriebe(Steuer e)
        {
            schaltet = Mathf.Max(0, schaltet - DT); float rad = (dreh[0] + dreh[1] + dreh[2] + dreh[3]) / 4, boden = Mathf.Abs(Tempo) / Masse.RAD, sicht = Mathf.Min(Mathf.Abs(rad), boden + 14);
            if (gang > 0 && schaltet <= 0 && !luft)
            {
                float n = sicht * GANG[gang] * 9.549f, hoch = Mathf.Lerp(6400, 7150, gas), dazu = bremse > .1f ? 9999 : 0; // beim Bremsen nie hochschalten
                if (gang < 6 && boden * GANG[gang] * 9.549f > hoch + dazu) { gang++; schaltet = .12f; } else if (gang > 1 && n * GANG[gang - 1] / GANG[gang] < Mathf.Lerp(3300, 5500, Mathf.Max(gas, bremse * .7f))) { gang--; schaltet = .09f; }
            }
            float dreht = Mathf.Abs(rad) * GANG[Mathf.Max(1, gang)] * 9.549f, kupplung = LEERLAUF + gas * 3200 * (1 - K(Mathf.Abs(Tempo) / 9, 0, 1)), soll = K(Mathf.Max(dreht, kupplung), LEERLAUF, BEGRENZER + 100);
            drehzahl += (soll - drehzahl) * (schaltet > 0 ? .22f : .4f); ladedruck += ((gas > .3f ? gas * K((drehzahl - 1800) / 2200, 0, 1) : 0) - ladedruck) * (gas > .3f ? .09f : .2f);
        }
        /// Drehmoment des Turbomotors: unten schwach, ab 3000/min voll, oben fällt es ab
        float Motor() { float n = drehzahl; return MOMENT * K(.62f + (n - 1500) / 4000, .55f, 1) * (1 - .28f * K((n - 5600) / 2000, 0, 1)) * (.8f + .2f * ladedruck) * (n > BEGRENZER ? 0 : 1); }

        void Teil(float dt)
        {
            Vector3 oben = Oben, vorn = Vorn, rechts = Rechts, F = new(0, -MASSE * G, 0), M = default; float tempo = Vector3.Dot(v, vorn), betrag = v.magnitude; F -= v * (.42f * betrag); int boden = 0;
            for (int i = 0; i < 4; i++)
            {
                var p = Radort(i); float h = T.Hoch(p.x, p.z) + T.Rau(p.x, p.z), f = oben.y > .35f ? (h + Masse.RAD - p.y) / oben.y : -1; wegAlt[i] = weg[i]; weg[i] = K(f, -AUSFEDERN, .24f);
            }
            float kraft = gang < 0 ? -MOMENT * .5f * GANG[1] * gas * K(1 + tempo / 7, 0, 1) : schaltet > 0 ? 0 : (Motor() * gas - (gas < .05f ? MOMENT * .11f * K(drehzahl / 5000, 0, 1) * Mathf.Sign(tempo) * K(Mathf.Abs(tempo) / 4, 0, 1) : 0)) * GANG[Mathf.Max(1, gang)];
            kraft *= (1 - schaden * .002f) * K((B.spitze - tempo) / 2.5f, 0, 1); if (hand) kraft *= .35f; float mittel = (dreh[0] + dreh[1] + dreh[2] + dreh[3]) / 4;
            for (int i = 0; i < 4; i++)
            {
                bool vorderrad = i < 2; float ruhelast = MASSE * G * (vorderrad ? Masse.HINTEN : Masse.VORN) / Masse.RADSTAND / 2, f = weg[i], df = K((f - wegAlt[i]) / dt, -5, 5), N = 0;
                if (f > -AUSFEDERN + 1e-4f)
                {
                    float stabi = (vorderrad ? STABI_V : STABI_H) * (f - weg[i ^ 1]); N = ruhelast + FEDER * f + (df > 0 ? DRUCK : ZUG) * df + stabi + (f > EINFEDERN ? 170000 * (f - EINFEDERN) : 0); N = K(N, 0, 26000);
                }
                last[i] = N; var n = normal[i]; float einschlag = vorderrad ? lenk : 0, co = Mathf.Cos(einschlag), si = Mathf.Sin(einschlag); var kopf = vorn * co + rechts * si; kopf = (kopf - n * Vector3.Dot(kopf, n)).normalized; var seite = Vector3.Cross(n, kopf);
                var p = Radort(i) - oben * (Masse.RAD - f); var r = p - com; var vp = v + Vector3.Cross(w, r); float vl = Vector3.Dot(vp, kopf), vq = Vector3.Dot(vp, seite), bezug = Mathf.Max(Mathf.Abs(vl), 3);

                // Antrieb 45:55, Sperren gleichen die Raddrehzahlen an. Mit Handbremse ist die Hinterachse abgekuppelt
                float antrieb = kraft * (vorderrad ? .225f : .275f), sperre = hand ? 0 : 55 * (mittel - dreh[i]) + 40 * (dreh[i ^ 1] - dreh[i]); float kappa = (dreh[i] * Masse.RAD - vl) / bezug;
                // Schlupfregler: Voll gedrückte Tasten sollen weder durchdrehen noch blockieren
                float hilfe = .35f + .65f * B.stabil, zuviel = Mathf.Abs(kappa) / reifen.laengs - 1.15f + (kappa * antrieb > 0 ? .8f * B.stabil * K(Mathf.Abs(vq) / bezug / reifen.quer, 0, 1) : 0); // in voller Kurvenfahrt bleibt Haftung zum Lenken übrig
                if (kappa * antrieb > 0 && zuviel > 0) antrieb *= 1 - hilfe * K(zuviel * 1.2f, 0, 1);
                float stopp = bremse * (vorderrad ? 1950 : 1150); if (kappa * tempo < 0 && zuviel > 0) stopp *= 1 - K(zuviel * 2.5f, 0, .92f); if (hand && !vorderrad) stopp = 2600;

                float mu = Mu * Untergrund(p, out float bremst) * (1.06f - .06f * N / Mathf.Max(1, ruhelast)), a = Mathf.Atan2(vq, bezug), x = kappa / reifen.laengs, y = a / reifen.quer, sigma = Mathf.Sqrt(x * x + y * y);
                float haft = mu * N * Mathf.Sin(reifen.form * Mathf.Atan(Mathf.Tan(Mathf.PI / 2 / reifen.form) * sigma)), je = sigma > 1e-4f ? haft / sigma : 0, Fl = je * x, Fq = -je * y;
                // Raddrehung halb implizit: Bei wenig Tempo wären die Reifen sonst zu steif für den Zeitschritt
                float steif = (sigma > .02f ? haft / sigma : mu * N * 1.6f) / reifen.laengs / bezug * Masse.RAD * Masse.RAD; dreh[i] += dt * (antrieb + sperre - Fl * Masse.RAD) / RADTRAEGHEIT / (1 + dt * (steif + 95) / RADTRAEGHEIT);
                float halt = dt * stopp / RADTRAEGHEIT / (1 + dt * steif / RADTRAEGHEIT); dreh[i] = Mathf.Abs(dreh[i]) <= halt ? 0 : dreh[i] - Mathf.Sign(dreh[i]) * halt;
                winkel[i] = Mathf.Repeat(winkel[i] + dreh[i] * dt * Mathf.Rad2Deg, 360); schlupf[i] += ((N > 50 ? K((sigma - .75f) / 2.2f, 0, 1) * K(betrag / 3, 0, 1) : 0) - schlupf[i]) * .06f;
                if (N <= 0) continue; boden++; float roll = N * .012f + bremst * MASSE / 4; Fl -= roll * K(vl, -1, 1);
                // Die Reifenkraft greift etwas über dem Boden an: Der Wagen legt sich spürbar, kippt aber nicht
                var R = n * N; F += R; M += Vector3.Cross(r, R); var Q = kopf * Fl + seite * Fq; F += Q; M += Vector3.Cross(r + oben * .13f, Q);
            }
            luft = boden == 0;
            // Fahrhilfe: Der Wagen dreht so schnell wie seine Bahn, dazu so viel mehr oder weniger, dass er auf driftSoll kommt und dort ruhig bleibt.
            // Zurück geht es langsamer als hinein, sonst schnappt das Heck. Bei wenig Tempo gilt einfach der Lenkeinschlag
            if (boden > 1 && tempo > 4)
            {
                float meist = Mu * G / tempo, rollt = K(tempo * Mathf.Tan(lenk) / Masse.RADSTAND, -meist, meist), flach = Mathf.Max(1, Mathf.Sqrt(v.x * v.x + v.z * v.z)), bahn = K((beschl.x * v.z - beschl.z * v.x) / (flach * flach), -meist, meist);
                float beta = Drift, zuviel = beta - driftSoll, eile = zuviel * beta <= 0 ? 4.5f : beta * driftSoll < -.003f ? 3.6f : 1.5f + 6 * Mathf.Max(0, Mathf.Abs(beta) - .4f); // hinein flott, beim Umlegen zügig, beim Loslassen weich
                float soll = Mathf.Lerp(rollt, K(bahn + eile * zuviel, -1.8f, 1.8f), Mathf.Max(handNach, (tempo - 7) / 7)); M += oben * (TRAEGHEIT.y * (soll - w.y) * (1.5f + 8.7f * B.stabil) * boden / 4);
            }
            if (luft) { var auf = Vector3.Cross(oben, normal[0] * .6f + new Vector3(0, .4f, 0)); M += auf * 2600 - new Vector3(w.x, 0, w.z) * 900 + oben * (TRAEGHEIT.y * (.5f + B.stabil) * (4.5f * K(Drift, -.6f, .6f) - 2.6f * w.y)); } // in der Luft dreht sich die Nase ruhig in Flugrichtung und Hang
            Rumpf(ref F, ref M, oben);
            v += F * (dt / MASSE); com += v * dt; var inv = Quaternion.Inverse(q); var m = inv * M; var o = inv * w; var Io = new Vector3(TRAEGHEIT.x * o.x, TRAEGHEIT.y * o.y, TRAEGHEIT.z * o.z); m -= Vector3.Cross(o, Io);
            o += new Vector3(m.x / TRAEGHEIT.x, m.y / TRAEGHEIT.y, m.z / TRAEGHEIT.z) * dt; w = q * o; float e = w.magnitude; if (e > 9) w *= 9 / e;
            var d = new Quaternion(w.x, w.y, w.z, 0) * q; float half = dt * .5f; q = new Quaternion(q.x + d.x * half, q.y + d.y * half, q.z + d.z * half, q.w + d.w * half).normalized;
        }

        /// Haftung und Rollwiderstand (m/s²) neben der Fahrbahn
        float Untergrund(Vector3 p, out float bremst)
        {
            float d = Mathf.Abs(quer + Vector3.Dot(p - com, Bahnquer)), W = T.pts[0].breite / 2, lose = Strecke.Weich(W + .1f, W + 1.5f, d); bremst = lose * (T.variante switch { 0 => 1.5f, 1 => 1.7f, _ => 2.2f }); return 1 - lose * (T.variante switch { 0 => .22f, 1 => .30f, _ => .15f });
        }
        Vector3 Bahnquer = new(1, 0, 0);

        static readonly Vector3[] ECKEN = { new(-.86f, .24f, 1.95f), new(.86f, .24f, 1.95f), new(-.86f, .24f, -1.95f), new(.86f, .24f, -1.95f), new(-.6f, 1.32f, .5f), new(.6f, 1.32f, .5f), new(-.6f, 1.32f, -1.1f), new(.6f, 1.32f, -1.1f) };
        /// Unterboden, Stoßstangen und Dach auf dem Boden (Aufsetzen, Überschlag)
        void Rumpf(ref Vector3 F, ref Vector3 M, Vector3 oben)
        {
            int ab = oben.y > .8f ? 4 : 8; for (int i = 0; i < ab; i++)
            {
                var l = ECKEN[i]; l.y -= SCHWERPUNKT; var r = q * l; var p = com + r; float tief = T.Hoch(p.x, p.z) - p.y; if (tief <= 0) continue;
                var vp = v + Vector3.Cross(w, r); var n = normal[i & 3]; float vn = Vector3.Dot(vp, n), N = K(tief * 65000 - vn * 5200, 0, 42000); var gleit = vp - n * vn; float g = gleit.magnitude; var R = n * N - gleit * (N * .35f / Mathf.Max(g, .8f)); F += R; M += Vector3.Cross(r, R);
            }
        }

        void Flug(bool war, float fall)
        {
            if (luft) { if (luftZeit == 0) flugS = s; luftZeit += DT; } else if (luftZeit > 0) { if (luftZeit > .16f) { letzterFlug = luftZeit; weiteFlug = s - flugS; Landung?.Invoke(Mathf.Max(0, fall)); } luftZeit = 0; }
        }

        // ---------- Leitplanken, Bäume, Felsen ----------
        void Anstossen()
        {
            ruhe = Mathf.Max(0, ruhe - DT); var p = T.Bei(s); Bahnquer = new Vector3(Mathf.Cos(p.yaw), 0, -Mathf.Sin(p.yaw)); if (ohneAnstoss) return; float grenze = Strecke.PlankeQuer(p);
            foreach (var l in T.Planken) if (s > l.von && s < l.bis) for (int i = 0; i < 4; i++)
            {
                var r = q * new Vector3(ECKEN[i].x, ECKEN[i].y - SCHWERPUNKT, ECKEN[i].z); float a = (quer + Vector3.Dot(r, Bahnquer)) * l.seite; if (a > grenze && a < grenze + 1.6f && Mathf.Abs(quer) < grenze) Stoss(r, Bahnquer * -l.seite, a - grenze, .22f);
            }
            int cx = (int)(com.x / 16), cz = (int)(com.z / 16); for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++) if (nahe.TryGetValue((cx + j) * 4096 + cz + k, out var liste)) foreach (var h in liste)
            {
                float dx = h.x - com.x, dz = h.z - com.z; if (dx * dx + dz * dz > 14 || com.y - h.y > 5) continue; Vector3 vorn = Vorn, rechts = Rechts; float zl = K(dx * vorn.x + dz * vorn.z, -2.02f, 2.02f), xl = K(dx * rechts.x + dz * rechts.z, -.9f, .9f);
                var r = new Vector3(vorn.x * zl + rechts.x * xl, 0, vorn.z * zl + rechts.z * xl); float ox = r.x - dx, oz = r.z - dz, d = Mathf.Sqrt(ox * ox + oz * oz); if (d >= h.r) continue;
                var n = d > .01f ? new Vector3(ox / d, 0, oz / d) : new Vector3(-dx, 0, -dz).normalized; Stoss(r, n, h.r - d, .3f);
            }
        }
        /// Kraftstoß am Punkt r in Richtung n (weg vom Hindernis). Nur der Anteil quer zur Planke wird abgefangen, der Wagen schrammt weiter
        void Stoss(Vector3 r, Vector3 n, float tiefe, float reibung)
        {
            com += n * Mathf.Min(tiefe, .25f); r.y *= .3f; var vp = v + Vector3.Cross(w, r); float vn = Vector3.Dot(vp, n); if (vn >= 0) return;
            var rn = Vector3.Cross(r, n); float je = -(1.12f) * vn / (1 / MASSE + rn.sqrMagnitude / 2600); var gleit = vp - n * vn; float g = gleit.magnitude; var J = n * je - (g > .1f ? gleit * (Mathf.Min(je * reibung, g * MASSE * .25f) / g) : default);
            v += J * (1 / MASSE); float dreht = Vector3.Cross(r, J).y * .4f / TRAEGHEIT.y; w.y = K(w.y + dreht, Mathf.Min(w.y, -1.1f), Mathf.Max(w.y, 1.1f)); // dreht längs zur Planke, schleudert aber nicht herum
            if (-vn < 2 || ruhe > 0 || imZiel) return;
            ruhe = .65f; kontakte++; schaden = Mathf.Min(100, schaden - vn * 1.25f); Kontakt?.Invoke(-vn);
        }

        /// Fortschritt, Zwischenzeiten, Ziel und die Fälle, in denen der Wagen von selbst zurückgesetzt wird
        void Ordnen()
        {
            float alt = s; (s, quer) = T.Lage(com.x, com.z); float ds = s - alt; if (Mathf.Abs(s - prog) < 45) prog = s; else if (!imZiel && (Mathf.Abs(ds) > 15 || Mathf.Abs(s - prog) > 60)) { Zuruecksetzen("Abkürzung zählt nicht"); return; }
            if (float.IsNaN(com.x + com.y + v.x + q.x)) { Setze(prog, 0); return; }
            if (imZiel) return; // hinter dem Ziel ändert sich die Wertung nicht mehr
            liegt = Oben.y < .45f && v.magnitude < 6 ? liegt + DT : 0; weit = Mathf.Abs(quer) > 17 ? weit + DT : 0; if (com.y < T.Hoch(com.x, com.z) - 1.5f) weit = 9;
            if (liegt > 1.1f) { Zuruecksetzen("Überschlag"); return; } if (weit > .9f) { Zuruecksetzen("Von der Strecke abgekommen"); return; }
            float lang = T.Ziel - T.Start; if (zwischen.Count < 2 && s >= T.Start + lang * (zwischen.Count + 1) / 3) { zwischen.Add(Gesamtzeit); Sektor?.Invoke(zwischen.Count, Gesamtzeit); }
            if (s >= T.Ziel) { imZiel = true; Ziel?.Invoke(); }
        }

        /// Kopie der Lage für Bild und Geist
        public void Schreibe(ref Stand o)
        {
            o.haltung = q; o.ort = com - Oben * SCHWERPUNKT; o.tempo = Tempo; o.lenk = lenk * Mathf.Rad2Deg; o.gas = gas; o.bremse = bremse; o.drehzahl = drehzahl; o.gang = gang; o.luft = luft; o.handbremse = hand;
            for (int i = 0; i < 4; i++) { o.federweg[i] = K(weg[i], -AUSFEDERN, .2f); o.raddreh[i] = winkel[i]; o.schlupf[i] = schlupf[i]; }
        }
    }
}
