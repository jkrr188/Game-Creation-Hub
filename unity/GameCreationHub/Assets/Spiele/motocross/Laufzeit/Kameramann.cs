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
        bool warEgo;
        float yaw, hoehe, menueZeit;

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
            yaw = Mathf.LerpAngle(yaw * Mathf.Rad2Deg, ziel, F(6.5f)) * Mathf.Deg2Rad;
            hoehe = sofort ? l.ort.y : Mathf.Lerp(hoehe, l.ort.y, F(l.luft ? 7 : 11));
            var vorn = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            var rauf = Vector3.up;
            float stark = wackel * wackel * .22f;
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

            float ab = 4.1f + v * .035f + (l.luft ? .5f : 0);
            var fuss = new Vector3(l.ort.x, hoehe, l.ort.z);
            if (l.sturz) fuss = Vector3.Lerp(fuss, l.fahrer, .5f);
            var ort = fuss - vorn * ab + rauf * 1.75f;
            float boden = T.Sicht(ort.x, ort.z) + .7f;
            if (ort.y < boden) ort.y = boden;
            // Steht ein Hang zwischen Kamera und Motorrad, geht sie höher
            for (int i = 1; i < 6; i++)
            {
                var q = Vector3.Lerp(fuss + rauf * 1.2f, ort, i / 6f);
                float h = T.Sicht(q.x, q.z) + .35f - q.y;
                if (h > 0) ort.y += h * 6f / i;
            }
            var blick = fuss + vorn * (2.5f + v * .12f) + rauf * 1.05f;
            kamera.transform.position = ort + zittern;
            var oben = Quaternion.Euler(0, 0, l.luft ? 0 : l.kipp * 10) * Vector3.up;
            kamera.transform.rotation = Quaternion.LookRotation(blick + zittern * .5f - kamera.transform.position, oben);
            kamera.fieldOfView = Mathf.Lerp(kamera.fieldOfView, 58 + v * .5f, F(4));
        }

        /// Feste Ansicht neben dem Motorrad: ab = rechts, hoch, vorn (für Bilder)
        public void Fest(Lage l, Vector3 ab, float winkel)
        {
            var q = Quaternion.Euler(0, (l.yaw - l.whip) * Mathf.Rad2Deg, 0);
            Stelle(l.ort + q * ab, l.ort + Vector3.up * .85f, winkel);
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
