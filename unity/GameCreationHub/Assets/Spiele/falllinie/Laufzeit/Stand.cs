using UnityEngine;

namespace Falllinie
{
    /// Alles, was Rad, Fahrer und Kamera für ein Bild wissen müssen (Meter, m/s, Bogenmaß)
    public struct Stand
    {
        /// Aufstandspunkt mittig zwischen den Rädern, am Boden
        public Vector3 ort;
        /// Nicken, Fahrtrichtung und Schräglage zusammen (Quaternion.Euler(-Nase hoch, Richtung, Schräglage))
        public Quaternion haltung;
        /// lenk −1 links … 1 rechts · bremse, pedal 0…1 · kurbel = Winkel (steht beim Rollen still) · kipp + = links
        public float tempo, lenk, bremse, pedal, kurbel, whip, kipp;
        /// Einfederung in Metern (0 = ausgefedert stehend, bis 0,2)
        public float gabel, daempfer;
        /// Drehwinkel der Räder: 0 = vorn, 1 = hinten
        public float[] raddreh;
        public bool luft, sturz;
        /// gewicht −1 vorn … 1 hinten · gewichtQuer −1 links … 1 rechts · hocke 0 = steht locker … 1 = tief (pumpen, Absprung laden)
        public float gewicht, gewichtQuer, hocke;
        /// Beim Sturz: Ort des Fahrers und wie weit er sich überschlagen hat
        public Vector3 fahrer;
        public float fahrerRoll;
        /// Kamera-Wackeln, 0 = aus … 1 (Regler „Kameraeffekte“)
        public float effekte;

        public static Stand Zwischen(Stand a, Stand b, float t)
        {
            if ((a.ort - b.ort).sqrMagnitude > 9 || a.sturz != b.sturz || a.raddreh == null) return b;
            var r = b;
            r.ort = Vector3.Lerp(a.ort, b.ort, t);
            r.haltung = Quaternion.Slerp(a.haltung, b.haltung, t);
            r.fahrer = Vector3.Lerp(a.fahrer, b.fahrer, t);
            r.lenk = Mathf.Lerp(a.lenk, b.lenk, t);
            r.kurbel = Mathf.Lerp(a.kurbel, b.kurbel, t);
            r.whip = Mathf.Lerp(a.whip, b.whip, t);
            r.kipp = Mathf.Lerp(a.kipp, b.kipp, t);
            r.gabel = Mathf.Lerp(a.gabel, b.gabel, t);
            r.daempfer = Mathf.Lerp(a.daempfer, b.daempfer, t);
            r.hocke = Mathf.Lerp(a.hocke, b.hocke, t);
            r.gewicht = Mathf.Lerp(a.gewicht, b.gewicht, t);
            r.raddreh = new[] { Mathf.Lerp(a.raddreh[0], b.raddreh[0], t), Mathf.Lerp(a.raddreh[1], b.raddreh[1], t) };
            return r;
        }
    }
}
