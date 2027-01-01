using UnityEngine;

namespace Rallye
{
    /// Bewegt das sichtbare Rallye-Auto nach dem Stand der Fahrphysik: Räder, Federung, Lenkrad mit Händen und Armen, Anzeigen,
    /// Bremslicht und Schmutz. Gebaut von Editor/RallyeAuto.cs. Staub, Schnee und Reifenspuren macht Umgebung.cs aus „stand“.
    public class Wagen : MonoBehaviour
    {
        /// Lagen im Aufbau (Unity-Achsen: x rechts, y hoch, z vorn), Gegenstück zu unity/werkzeuge/rallye/rallye-auto.py
        public const float VERSATZ = -.068f, NEIG = 20, TAFEL = 16, AUSSEN = .045f;
        // Aufbau gegen Schwerpunkt; Lenkrad und Tafel gekippt; Räder stehen etwas weiter außen als die Physik
        public static readonly Vector3 LENKRAD = new(-.35f, .945f, .29f), BLENDE = new(-.35f, .957f, .438f), ZEIGER = new(-.088f, -.004f, -.006f), AUGE = new(-.35f,
            1.18f, -.25f), HAUBE = new(0, 1.18f, .80f);
        const float OBERARM = .29f, UNTERARM = .27f, HANDWINKEL = 14;
        static readonly Vector3 HANDGELENK = new(.225f, -.023f, -.160f), SCHULTER = new(.19f, .965f, -.34f);

        public Transform aufbau, lenkrad, haende, zeiger, auge, haube;
        public Transform[] naben = new Transform[4], raeder = new Transform[4], oberarme = new Transform[2], unterarme = new Transform[2];
        public GameObject fahrer;
        public MeshRenderer karosse;
        public MeshRenderer[] leds = new MeshRenderer[0];
        public MeshFilter[] tempo = new MeshFilter[3];
        public MeshFilter gang;
        public Mesh[] tempoBilder = new Mesh[0], gangBilder = new Mesh[0];
        /// Lack je Schmutzstufe (0 = frisch gewaschen), Rücklicht aus und an, Schaltblitze: aus, grün, gelb, rot
        public Material[] lack = new Material[0], ruecklicht = new Material[2], blitz = new Material[4];
        /// Auspuffflamme (vier Lagen) und Rauch für Wageneffekte.cs, angelegt von Editor/WageneffekteBau.cs. Leer = ohne Flammen
        public Material[] flammenStoff = new Material[0];
        public Material rauchStoff;
        public int lackNr, ruecklichtNr;
        /// Schmutz 0 … 1. Er wächst mit den gefahrenen Metern, weg = Meter bis ganz dreckig
        public float schmutz, weg = 5200;
        [System.NonSerialized] public Stand stand;
        [System.NonSerialized] public bool innen, gezeigt;

        float lenk, nadel;
        int altStufe = -1, altBrems = -1, altLed = -1, altTempo = -1, altGang = -9;
        bool echt;
        Material[] satz;
        Wageneffekte effekte;

        void Awake()
        {
            // Der Geist trägt nur ein durchscheinendes Material: Dort wird nichts getauscht
            if (!karosse) return;
            satz = karosse.sharedMaterials;
            echt = lack.Length > 0 && lackNr < satz.Length && satz[lackNr] == lack[0];
            if (echt) (effekte = gameObject.AddComponent<Wageneffekte>()).Richte(this);
        }

        public void Zeige(Stand s, bool innen, float dt)
        {
            stand = s;
            this.innen = innen;
            gezeigt = true;
            transform.SetPositionAndRotation(s.ort, s.haltung);
            if (fahrer && fahrer.activeSelf == innen) fahrer.SetActive(!innen);
            for (int i = 0; i < 4; i++)
            {
                if (!naben[i]) continue;
                var p = Masse.Radmitte(i);
                p.x += (i & 1) == 0 ? -AUSSEN : AUSSEN;
                p.y += s.federweg != null ? Mathf.Clamp(s.federweg[i], -.16f, .13f) : 0;
                naben[i].localPosition = p;
                naben[i].localRotation = Quaternion.Euler(0, i < 2 ? s.lenk : 0, 0);
                if (raeder[i]) raeder[i].localRotation = Quaternion.Euler(s.raddreh != null ? s.raddreh[i] : 0, 0, 0) * Quaternion.Euler(0, (i & 1) == 0 ? 0 : 180, 0);
            }
            Lenke(s.lenk, dt);
            Anzeigen(s, dt);
            schmutz = Mathf.Clamp01(schmutz + Mathf.Abs(s.tempo) * dt / Mathf.Max(100, weg));
            Stoffe(s);
            if (effekte) effekte.Schritt(s, innen, dt);
        }

        // ---------- Fahrer ----------
        /// Das Lenkrad dreht viereinhalbmal so weit wie die Räder. Die Hände wandern bis gut 30 Grad mit, danach läuft der Kranz durch die Handschuhe
        void Lenke(float ziel, float dt)
        {
            lenk = dt <= 0 ? ziel : Mathf.Lerp(lenk, ziel, 1 - Mathf.Exp(-dt * 22));
            float rad = Mathf.Clamp(lenk * 4.5f, -118, 118), hand = 34 * (float)System.Math.Tanh(rad / 48);
            if (!lenkrad || !haende) return;
            lenkrad.localRotation = Quaternion.Euler(NEIG, 0, 0) * Quaternion.Euler(0, 0, -rad);
            haende.localRotation = Quaternion.Euler(NEIG, 0, 0) * Quaternion.Euler(0, 0, -hand);
            for (int i = 0; i < 2; i++)
            {
                if (!oberarme[i] || !unterarme[i]) continue;
                float seite = i == 0 ? -1 : 1;
                var griff = Quaternion.Euler(0, 0, seite * HANDWINKEL) * new Vector3(seite * HANDGELENK.x, HANDGELENK.y, HANDGELENK.z);
                Vector3 h = haende.localPosition + haende.localRotation * griff, a = new(LENKRAD.x + seite * SCHULTER.x, SCHULTER.y, SCHULTER.z), d = h - a;
                float l = Mathf.Min(d.magnitude, OBERARM + UNTERARM - .004f);
                d = d.normalized;
                float x = (OBERARM * OBERARM - UNTERARM * UNTERARM + l * l) / (2 * l), hoch = Mathf.Sqrt(Mathf.Max(0, OBERARM * OBERARM - x * x));
                var knick = new Vector3(seite * .75f, -.65f, -.1f);
                knick = (knick - d * Vector3.Dot(knick, d)).normalized;
                var e = a + d * x + knick * hoch;
                oberarme[i].localPosition = a;
                oberarme[i].localRotation = Quaternion.FromToRotation(Vector3.up, e - a);
                unterarme[i].localPosition = e;
                unterarme[i].localRotation = Quaternion.FromToRotation(Vector3.up, h - e);
            }
        }

        // ---------- Anzeigen ----------
        void Anzeigen(in Stand s, float dt)
        {
            nadel = dt <= 0 ? s.drehzahl : Mathf.Lerp(nadel, s.drehzahl, 1 - Mathf.Exp(-dt * 18));
            if (zeiger) zeiger.localRotation = Quaternion.Euler(0, 0, 135 - 270 * Mathf.Clamp(nadel, 0, 8200) / 8000);
            int km = Mathf.Min(999, Mathf.RoundToInt(Mathf.Abs(s.tempo) * 3.6f));
            if (km != altTempo && tempoBilder.Length >= 13 * 3)
            {
                altTempo = km;
                int[] z = { km / 100, km / 10 % 10, km % 10 };
                if (km < 100) z[0] = 12;
                if (km < 10) z[1] = 12;
                // Bild 12 ist leer
                for (int i = 0; i < 3; i++) if (tempo[i]) tempo[i].sharedMesh = tempoBilder[i * 13 + z[i]];
            }
            int g = s.gang < 0 ? 10 : s.gang == 0 ? 11 : Mathf.Min(9, s.gang);
            if (g != altGang && gang && g < gangBilder.Length)
            {
                altGang = g;
                gang.sharedMesh = gangBilder[g];
            }
        }

        void Stoffe(in Stand s)
        {
            if (!echt) return;
            int an = Mathf.Clamp(Mathf.CeilToInt((s.drehzahl - 4400) / 300), 0, 10);
            if (an == 10 && Time.time * 14 % 2 < 1) an = 0;
            // am Begrenzer blinkt alles
            if (an != altLed)
            {
                altLed = an;
                for (int i = 0; i < leds.Length; i++) if (leds[i]) leds[i].sharedMaterial = Stil.Schalter.Stoff(blitz[i >= an ? 0 : i < 5 ? 1 : i < 8 ? 2 : 3]);
            }
            int stufe = Mathf.Clamp((int)(schmutz * lack.Length), 0, lack.Length - 1), brems = s.bremse > .05f || s.handbremse ? 1 : 0;
            if (stufe == altStufe && brems == altBrems) return;
            altStufe = stufe;
            altBrems = brems;
            satz[lackNr] = lack[stufe];
            if (ruecklichtNr >= 0 && ruecklichtNr < satz.Length) satz[ruecklichtNr] = ruecklicht[brems];
            karosse.sharedMaterials = satz;
            // Im Retro-Stil gleich wieder tauschen, sonst blitzt bei jedem Bremsen der normale Lack auf
            Stil.Schalter.Melde(karosse.gameObject);
        }
    }
}
