using UnityEngine;

namespace Falllinie
{
    /// Bewegt das Downhill-Rad: Räder, Gabel und Hinterbau federn, die Wippe dreht mit, der Dämpfer wird gestaucht, die Kette folgt.
    /// Gebaut von Editor/FalllinieRad.cs mit denselben Maßen. Ursprung = Boden, mittig zwischen den Rädern; z nach vorn
    public class Rad : MonoBehaviour
    {
        // ---------- Maße (Meter, ausgefedert) ----------
        public const float RAD_VORN = .372f, RAD_HINTEN = .360f, KURBEL = .165f, KETTENBLATT = .068f, RITZEL = .034f;
        public static readonly Vector3 VORN = new(0, .372f, .64f), HINTEN = new(0, .360f, -.62f);
        /// Lenkachse (63°) nach oben hinten, und die Richtung quer davor
        public static readonly Vector3 LENKACHSE = new(0, .891f, -.454f), LENKVOR = new(0, .454f, .891f);
        /// Punkt auf der Lenkachse neben der Vorderachse (46 mm Vorlauf)
        public static readonly Vector3 GABELFUSS = VORN - LENKVOR * .046f, STEUER = GABELFUSS + LENKACHSE * .69f;
        public static readonly Vector3 TRETLAGER = new(0, .345f, -.165f), HAUPTLAGER = new(0, .425f, -.175f), STREBENLAGER = new(0, .395f, -.585f);
        public static readonly Vector3 WIPPENLAGER = new(0, .620f, -.240f), WIPPE_HINTEN = new(0, .655f, -.425f), WIPPE_VORN = new(0, .645f, -.165f);
        public static readonly Vector3 DAEMPFER_UNTEN = new(0, .420f, -.105f), ROLLE = new(0, .218f, -.592f);
        /// Rechte Lenkerhälfte von der Mitte nach außen
        public static readonly Vector3[] LENKER =
        {
            new(0, 1.073f, .288f), new(.055f, 1.073f, .288f), new(.120f, 1.089f, .286f), new(.200f, 1.106f, .278f), new(.392f, 1.113f, .245f),
        };
        const float SCHWERPUNKT = .75f, RADSTAND = 1.26f;

        /// Mitte des Griffs (außen = Meter weiter zum Lenkerende), Rad in Ruhe
        public static Vector3 GriffOrt(int s, float aussen = 0)
        {
            var a = LENKER[3];
            var b = LENKER[4];
            var p = b + (a - b).normalized * (.068f - aussen);
            return new Vector3(p.x * s, p.y, p.z);
        }

        public Transform kippe, koerper, strebe, sitzstrebe, wippe, daempferOben, daempferUnten, feder, lenkung, gabel, vorderrad, hinterrad;
        public Transform kurbel, pedalL, pedalR, ketteOben, ketteUnten;
        public Reiter reiter;
        /// Kamera für die Sicht aus dem Helm: einfach Ort und Drehung übernehmen
        public Transform Auge;
        /// Lenkausschlag in Grad, wie er gerade zu sehen ist
        [System.NonSerialized] public float lenkwinkel;
        float schwebe, pedalwinkel;
        bool neu = true;

        /// Alles in Ruhestellung (nach dem Bauen, damit es auch im Editor richtig steht)
        public void Ruhe()
        {
            Federn(0, 0);
            Lenken(0, 0);
            Treten(0);
            reiter.Zeige(new Stand { haltung = Quaternion.identity, raddreh = new float[2] }, false, 0);
        }

        public void Zeige(Stand s, bool ego, float dt)
        {
            if (neu) dt = 0;
            // In der Luft dreht es sich um den Schwerpunkt statt um die Reifen: So schwingt beim Whip das Heck heraus
            float zSchwebe = s.luft ? 1 : 0;
            schwebe = neu ? zSchwebe : schwebe + (zSchwebe - schwebe) * (1 - Mathf.Exp(-9 * dt));
            var vor = s.haltung * Vector3.forward;
            var aufrecht = Quaternion.LookRotation(vor) * Vector3.up;
            transform.localPosition = s.ort + (aufrecht - s.haltung * Vector3.up) * (SCHWERPUNKT * schwebe);
            transform.localRotation = s.haltung;

            float ziel = s.lenk * Mathf.Lerp(30, 9, Mathf.Abs(s.tempo) / 16) + (s.luft ? s.whip * 24 : 0);
            lenkwinkel = neu ? ziel : lenkwinkel + (ziel - lenkwinkel) * (1 - Mathf.Exp(-14 * dt));
            Federn(s.gabel, s.daempfer);
            Lenken(lenkwinkel, s.gabel);
            Treten(s.kurbel * Mathf.Rad2Deg);
            if (s.raddreh is { Length: > 1 })
            {
                vorderrad.localRotation = Quaternion.Euler(s.raddreh[0] * Mathf.Rad2Deg % 360, 0, 0);
                hinterrad.localRotation = Quaternion.Euler(s.raddreh[1] * Mathf.Rad2Deg % 360, 0, 0);
            }
            reiter.Zeige(s, ego, dt);
            neu = false;
        }

        void Lenken(float grad, float einfederung)
        {
            lenkung.localPosition = STEUER;
            lenkung.localRotation = Quaternion.AngleAxis(grad, LENKACHSE);
            gabel.localPosition = LENKACHSE * (einfederung / LENKACHSE.y);
            vorderrad.localPosition = VORN - STEUER;
        }

        /// Räder bleiben am Boden, der Rahmen sinkt. Der Hinterbau ist ein echtes Viergelenk: Strebe, Sitzstrebe, Wippe, Rahmen
        void Federn(float f, float r)
        {
            f = Mathf.Clamp(f, -.01f, .2f);
            r = Mathf.Clamp(r, -.01f, .2f);
            kippe.localPosition = Vector3.zero;
            koerper.localPosition = new Vector3(0, -(f + r) / 2, 0);
            koerper.localRotation = Quaternion.Euler(Mathf.Atan((f - r) / RADSTAND) * Mathf.Rad2Deg, 0, 0);

            // Strebe dreht ums Hauptlager, bis die Achse r höher steht
            var arm = HINTEN - HAUPTLAGER;
            float lang = arm.magnitude, w0 = Mathf.Asin(arm.y / lang), w1 = Mathf.Asin(Mathf.Clamp((arm.y + r) / lang, -.95f, .95f));
            strebe.localPosition = HAUPTLAGER;
            strebe.localRotation = Quaternion.Euler((w1 - w0) * Mathf.Rad2Deg, 0, 0);
            hinterrad.localPosition = arm;
            var gelenk = HAUPTLAGER + strebe.localRotation * (STREBENLAGER - HAUPTLAGER);

            // Schnittpunkt von Sitzstrebe und Wippe
            var hinten = Schnitt(gelenk, (WIPPE_HINTEN - STREBENLAGER).magnitude, WIPPENLAGER, (WIPPE_HINTEN - WIPPENLAGER).magnitude);
            sitzstrebe.localPosition = gelenk;
            sitzstrebe.localRotation = Quaternion.FromToRotation(WIPPE_HINTEN - STREBENLAGER, hinten - gelenk);
            wippe.localPosition = WIPPENLAGER;
            wippe.localRotation = Quaternion.FromToRotation(WIPPE_HINTEN - WIPPENLAGER, hinten - WIPPENLAGER);

            // Dämpfer zwischen Wippe und Unterrohr
            var oben = WIPPENLAGER + wippe.localRotation * (WIPPE_VORN - WIPPENLAGER);
            var lauf = oben - DAEMPFER_UNTEN;
            var dreh = Quaternion.LookRotation(Vector3.Cross(Vector3.right, lauf), lauf);
            daempferOben.localPosition = oben;
            daempferUnten.localPosition = feder.localPosition = DAEMPFER_UNTEN;
            daempferOben.localRotation = daempferUnten.localRotation = feder.localRotation = dreh;
            // Feder liegt zwischen den Tellern (19 mm über dem unteren, 36 mm unter dem oberen Auge)
            feder.localPosition = DAEMPFER_UNTEN + lauf.normalized * .023f;
            feder.localScale = new Vector3(1, Mathf.Max(.05f, lauf.magnitude - .063f), 1);

            // Kette zwischen Kettenblatt, Ritzel und Schaltrolle
            var achse = HAUPTLAGER + strebe.localRotation * arm;
            var rolle = HAUPTLAGER + strebe.localRotation * (ROLLE - HAUPTLAGER);
            Spanne(ketteOben, TRETLAGER + new Vector3(.0535f, KETTENBLATT, -.004f), achse + new Vector3(.050f, RITZEL + .002f, .004f));
            Spanne(ketteUnten, TRETLAGER + new Vector3(.0535f, -KETTENBLATT, -.004f), rolle + new Vector3(.062f, -.019f, .002f));
        }

        static void Spanne(Transform t, Vector3 von, Vector3 nach)
        {
            t.localPosition = von;
            t.localRotation = Quaternion.LookRotation(nach - von);
            t.localScale = new Vector3(1, 1, (nach - von).magnitude);
        }

        /// Schnittpunkt zweier Kreise in der Seitenansicht, der obere von beiden
        static Vector3 Schnitt(Vector3 a, float ra, Vector3 b, float rb)
        {
            var d = b - a;
            float l = Mathf.Max(.01f, d.magnitude), x = Mathf.Clamp((ra * ra - rb * rb + l * l) / (2 * l), -ra, ra), h = Mathf.Sqrt(Mathf.Max(0, ra * ra - x * x));
            var u = d / l;
            var quer = new Vector3(0, u.z, -u.y);
            if (quer.y < 0) quer = -quer;
            return a + u * x + quer * h;
        }

        void Treten(float grad)
        {
            pedalwinkel = grad;
            kurbel.localPosition = TRETLAGER;
            kurbel.localRotation = Quaternion.Euler(grad, 0, 0);
            pedalL.localPosition = new Vector3(-.152f, 0, -KURBEL);
            pedalR.localPosition = new Vector3(.152f, 0, KURBEL);
            pedalL.localRotation = pedalR.localRotation = Quaternion.Euler(-grad, 0, 0); // Pedale bleiben waagrecht
        }

        /// Oberseite des Pedals, bezogen auf den Rahmen
        public Vector3 PedalOrt(int s)
        {
            float w = pedalwinkel * Mathf.Deg2Rad;
            var arm = Quaternion.Euler(w * Mathf.Rad2Deg, 0, 0) * new Vector3(0, 0, s * KURBEL);
            return TRETLAGER + arm + new Vector3(s * .152f, .010f, 0);
        }

        /// Griffmitte und Griffachse (nach rechts), bezogen auf den Rahmen
        public Vector3 Griff(int s, out Vector3 achse)
        {
            var q = lenkung.localRotation;
            achse = q * ((GriffOrt(1, .05f) - GriffOrt(1, -.05f)).normalized is var a && s > 0 ? a : new Vector3(a.x, -a.y, -a.z));
            return lenkung.localPosition + q * (GriffOrt(s) - STEUER);
        }
    }
}
