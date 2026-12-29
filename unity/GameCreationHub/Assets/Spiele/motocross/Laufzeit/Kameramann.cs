using System.Collections.Generic;
using UnityEngine;

namespace Mx
{
    /// Verfolgerkamera, Ego-Sicht (Helmsicht) und die ruhige Fahrt um das Motorrad im Menü
    public class Kameramann
    {
        public readonly Helmsicht helm;
        public bool ego;
        /// Wackeln nach Landung und Sturz, 0…1 und mehr
        public float wackel;
        readonly Camera kamera;
        readonly Motorrad rad;
        readonly Strecke T;
        readonly MotorradWerte werte;
        /// Bäume und Felsen (x, y, z, w = Halbmesser), dieselbe Liste wie Fahrwerk.baeume. Darf fehlen
        public List<Vector4> baeume;
        bool warEgo;
        float yaw, hoehe, menueZeit;
        /// flug = in der Luft, hochweg = hoch über dem Boden, liegt = Blick auf den gestürzten Fahrer (alle 0…1, weich)
        float flug, hochweg, liegt, sturzZeit, rollen, kurvenblick;

        public Kameramann(Camera kamera, Motorrad rad, Strecke T, MotorradWerte werte, Transform wurzel)
        {
            this.kamera = kamera;
            this.rad = rad;
            this.T = T;
            this.werte = werte;
            helm = new Helmsicht(wurzel);
        }

        /// Hart hinter das Motorrad setzen
        public void Springe(Lage l, float blick) { yaw = blick; Zeige(l, 1, true); }
        public void Beruhige(float dt) => wackel = Mathf.Max(0, wackel - dt * 2.5f);

        public void Zeige(Lage l, float dt, bool sofort)
        {
            float F(float k) => sofort ? 1 : 1 - Mathf.Exp(-dt * k);
            float v = Mathf.Abs(l.tempo);
            float ziel = l.sturz ? yaw * Mathf.Rad2Deg : (l.yaw - l.whip) * Mathf.Rad2Deg;
            yaw = Mathf.LerpAngle(yaw * Mathf.Rad2Deg, ziel, F(6.5f + 2 * l.enge)) * Mathf.Deg2Rad;
            sturzZeit = l.sturz ? sturzZeit + dt : 0;
            liegt = l.sturz ? Mathf.Lerp(liegt, 1, F(4)) : 0;
            float hoch = l.sturz ? Mathf.Lerp(l.ort.y, l.fahrer.y - .3f, liegt) : l.ort.y;
            hoehe = sofort ? hoch : Mathf.Lerp(hoehe, hoch, F(l.sturz ? 5 : l.luft ? 7 : 11));
            var vorn = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            var rauf = Vector3.up;
            // Im Sturz zählt nur der erste Schlag, danach bleibt das Bild ruhig
            float stark = wackel * wackel * .22f * (1 - Mathf.SmoothStep(0, 1, sturzZeit / .4f));
            var zittern = new Vector3(Mathf.PerlinNoise(Time.time * 23, 1) - .5f, Mathf.PerlinNoise(2, Time.time * 27) - .5f, 0) * stark;

            helm.effekte = werte.effekte;
            helm.winkel = werte.sicht;
            if (ego && !l.sturz)
            {
                helm.Zeige(rad.koerper, l, kamera, dt, sofort || !warEgo);
                warEgo = true;
                return;
            }
            if (warEgo)
            {
                warEgo = false;
                helm.Aus();
                kamera.fieldOfView = 58 + v * .5f;
            }

            bool fliegt = l.luft && !l.sturz;
            flug = Mathf.Lerp(flug, fliegt ? 1 : 0, F(6));
            hochweg = Mathf.Lerp(hochweg, fliegt ? Mathf.InverseLerp(2.5f, 9, l.ort.y - T.Sicht(l.ort.x, l.ort.z)) : 0, F(2.2f));
            kurvenblick = Mathf.Lerp(kurvenblick, l.luft ? 0 : l.lenk * Mathf.Lerp(3, 17, l.enge), F(5));
            rollen = Mathf.Lerp(rollen, l.luft ? 0 : l.kipp * 10, F(9));
            v *= 1 - liegt;

            // Auf dem Trail dicht und tief dahinter, bei großen Sprüngen weiter weg
            float ab = Mathf.Lerp(4.1f + v * .035f, 3.1f + v * .02f, l.enge) + flug * .5f + hochweg * 1.5f + liegt * .5f;
            float ueber = Mathf.Lerp(1.75f, 1.5f, l.enge) - l.ducken * .14f + hochweg * .3f;
            var fuss = new Vector3(l.ort.x, hoehe, l.ort.z);
            if (l.sturz)
            {
                fuss.x = Mathf.Lerp(fuss.x, l.fahrer.x, liegt);
                fuss.z = Mathf.Lerp(fuss.z, l.fahrer.z, liegt);
            }
            WeicheAus(fuss, ref vorn, ref ab, ueber, dt, sofort);
            var rechts = new Vector3(vorn.z, 0, -vorn.x);
            float schlingert = Mathf.Clamp01(l.wackeln) * (1 - liegt);
            zittern += (rechts * (Mathf.Sin(l.wackelPhase) * .012f) + rauf * ((Mathf.PerlinNoise(Time.time * 17, 4) - .5f) * .03f)) * schlingert;
            var ort = fuss - vorn * ab + rauf * ueber;
            float boden = T.Sicht(ort.x, ort.z) + .7f;
            if (ort.y < boden) ort.y = boden;
            // Steht ein Hang zwischen Kamera und Motorrad, geht sie höher
            for (int i = 1; i < 6; i++)
            {
                var q = Vector3.Lerp(fuss + rauf * 1.2f, ort, i / 6f);
                float h = T.Sicht(q.x, q.z) + .35f - q.y;
                if (h > 0) ort.y += h * 6f / i;
            }
            var voraus = Quaternion.AngleAxis(kurvenblick, rauf) * vorn; // schaut in die Kurve hinein
            var blick = fuss + voraus * Mathf.Lerp(2.5f + v * .12f, .2f, liegt) + rauf * (Mathf.Lerp(1.05f, .5f, liegt) - l.ducken * .06f);
            kamera.transform.position = ort + zittern;
            var oben = Quaternion.AngleAxis(rollen, vorn) * Vector3.up;
            kamera.transform.rotation = Quaternion.LookRotation(blick + zittern * .5f - kamera.transform.position, oben);
            kamera.fieldOfView = Mathf.Lerp(kamera.fieldOfView, 58 + v * .5f, F(4));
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
        }

        /// Menü: pendelt langsam vor dem stehenden Motorrad, das rechts im Bild steht, weil links das Menü liegt
        public void Menue(Lage l, float dt)
        {
            if (warEgo) { warEgo = false; helm.Aus(); }
            menueZeit += dt;
            float winkel = l.yaw * Mathf.Rad2Deg + 38 + 16 * Mathf.Sin(menueZeit * .11f);
            var weg = Quaternion.Euler(0, winkel, 0) * Vector3.forward;
            var ort = l.ort + weg * 4.3f + Vector3.up * (1.15f + .15f * Mathf.Sin(menueZeit * .17f));
            var rechts = Vector3.Cross(Vector3.up, -weg).normalized;
            Stelle(ort, l.ort + Vector3.up * 1.0f - rechts * 1.15f, 44);
        }
        /// Garage: näher und tiefer, von der Seite mit Motor und Auspuff
        public void Garage(Lage l, float dt)
        {
            if (warEgo) { warEgo = false; helm.Aus(); }
            menueZeit += dt;
            float winkel = l.yaw * Mathf.Rad2Deg + 66 + 24 * Mathf.Sin(menueZeit * .22f);
            var weg = Quaternion.Euler(0, winkel, 0) * Vector3.forward;
            var rechts = Vector3.Cross(Vector3.up, -weg).normalized;
            Stelle(l.ort + weg * 3.5f + Vector3.up * .95f, l.ort + Vector3.up * .62f - rechts * .88f, 42);
        }
        /// Sturmfront am Start: erst der Blick zurück auf die Wand, dann hinter das Motorrad. t = 0 … 1
        public void BlickZurueck(Lage l, float t)
        {
            float weich = Mathf.SmoothStep(0, 1, t);
            var vorn = new Vector3(Mathf.Sin(l.yaw), 0, Mathf.Cos(l.yaw));
            var seite = new Vector3(vorn.z, 0, -vorn.x);
            var ort = l.ort + vorn * Mathf.Lerp(5.5f, 3.2f, weich) + seite * Mathf.Lerp(1.6f, 3.4f, weich) + Vector3.up * 1.5f;
            Stelle(ort, l.ort + Vector3.up * 1.6f - vorn * 6, 58);
        }
    }
}
