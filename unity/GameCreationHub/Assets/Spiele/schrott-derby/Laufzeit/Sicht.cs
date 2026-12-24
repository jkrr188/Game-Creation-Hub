using UnityEngine;

namespace Derby
{
    public enum Blick { Verfolger, Cockpit, Oben }

    /// Kamera: Verfolger (schwenkt mit dem Ziel mit), Cockpit, von oben. Dazu Wackeln, Stöße und Tempo-Weite
    public sealed class Sicht
    {
        public static readonly string[] NAMEN = { "Verfolger", "Cockpit", "Von oben" };
        public Blick blick;
        /// Regler
        public float weite = 1, wackeln = 1;
        float zittern, kipp, stossZeit, yaw, fov = 60, tempoWeich;
        Vector3 stoss, stossV, ort;
        bool neu = true;

        public void Neu() => neu = true;
        public void Stoss(Vector3 richtung, float staerke)
        {
            stossV += richtung * (staerke * .16f * wackeln);
            zittern = Mathf.Min(1, zittern + staerke * .03f * wackeln);
        }
        public void Beben(float staerke) => zittern = Mathf.Min(1.2f, zittern + staerke * wackeln);

        public void Zeige(Camera k, in Stand s, Vector3 v, WagenbildVertrag bild, float zielWinkel, Feld F, float dt)
        {
            float echt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            zittern = Mathf.Max(0, zittern - echt * 2.2f);
            stossV += (stoss * -260 - stossV * 22) * echt;
            stoss += stossV * echt;
            float z = zittern * zittern, t = Time.unscaledTime * 23;
            var wild = new Vector3(Mathf.PerlinNoise(t, 0) - .5f, Mathf.PerlinNoise(0, t) - .5f, Mathf.PerlinNoise(t, t) - .5f);

            var vorn = s.haltung * Vector3.forward;
            float kurs = Mathf.Atan2(vorn.x, vorn.z) * Mathf.Rad2Deg, tempo = Mathf.Max(0, s.tempo);
            tempoWeich = Mathf.Lerp(tempoWeich, tempo, 1 - Mathf.Exp(-4 * dt));
            Quaternion q;
            float fovSoll, nah = .12f;
            if (blick == Blick.Cockpit)
            {
                var auge = bild && bild.auge ? bild.auge.position : s.ort + s.haltung * new Vector3(0, 1.12f, .15f);
                ort = auge;
                // Der Kopf hält den Horizont etwas ruhiger als der Wagen
                var gerade = Quaternion.Euler(0, kurs, 0);
                q = Quaternion.Slerp(gerade, s.haltung, .75f) * Quaternion.Euler(0, Mathf.Clamp(zielWinkel, -100, 100) * .9f, 0);
                fovSoll = 74 + tempoWeich * .22f;
                nah = .05f;
            }
            else if (blick == Blick.Oben)
            {
                var ziel = s.ort + new Vector3(v.x, 0, v.z) * .35f;
                var soll = ziel + new Vector3(0, 34 + tempoWeich * .25f, -13) * weite;
                ort = neu ? soll : Vector3.Lerp(ort, soll, 1 - Mathf.Exp(-5 * dt));
                q = Quaternion.LookRotation(new Vector3(0, -34, 13));
                fovSoll = 50;
            }
            else
            {
                // Zwischen Blickrichtung des Wagens und Fahrtrichtung: Drifts sind von der Seite zu sehen
                float ziel = kurs;
                var flach = new Vector3(v.x, 0, v.z);
                if (flach.sqrMagnitude > 25 && s.tempo > 0) ziel = Mathf.LerpAngle(kurs, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg, .45f);
                ziel += zielWinkel * .92f;
                yaw = neu ? ziel : Mathf.LerpAngle(yaw, ziel, 1 - Mathf.Exp(-(Mathf.Abs(zielWinkel) > 1 ? 14 : 5.5f) * dt));
                var hin = Quaternion.Euler(0, yaw, 0);
                float weg = (6.3f + tempoWeich * .055f) * weite;
                var blickpunkt = s.ort + Vector3.up * 1.55f + new Vector3(v.x, 0, v.z) * .03f;
                var soll = blickpunkt + hin * new Vector3(0, 1.25f * weite + .15f, -weg);
                // Nicht durch die Mauer und nicht in den Boden
                float r = Mathf.Sqrt(soll.x * soll.x + soll.z * soll.z), R = F.A.halbmesser - .6f;
                if (r > R) { soll.x *= R / r; soll.z *= R / r; soll.y += (r - R) * .25f; }
                soll.y = Mathf.Max(soll.y, F.Hoch(soll.x, soll.z) + .7f);
                float hoehe = neu ? soll.y : Mathf.Lerp(ort.y, soll.y, 1 - Mathf.Exp(-9 * dt));
                ort = new Vector3(soll.x, hoehe, soll.z);
                q = Quaternion.LookRotation(blickpunkt + hin * new Vector3(0, .35f, 6) - ort);
                fovSoll = 60 + tempoWeich * .42f;
            }
            float roll = Vector3.Dot(v, s.haltung * Vector3.right) * (blick == Blick.Oben ? 0 : .10f);
            kipp = Mathf.Lerp(kipp, Mathf.Clamp(roll, -3, 3), 1 - Mathf.Exp(-6 * dt));
            q *= Quaternion.Euler(wild.x * z * 7, wild.y * z * 7, wild.z * z * 9 + kipp);
            float teil = blick == Blick.Cockpit ? .12f : blick == Blick.Oben ? 1 : .7f;
            k.transform.SetPositionAndRotation(ort + stoss * teil + wild * (z * .35f * teil), q);
            fov = neu ? fovSoll : Mathf.Lerp(fov, fovSoll, 1 - Mathf.Exp(-5 * dt));
            k.fieldOfView = Mathf.Min(100, fov);
            k.nearClipPlane = nah;
            neu = false;
        }
    }
}
