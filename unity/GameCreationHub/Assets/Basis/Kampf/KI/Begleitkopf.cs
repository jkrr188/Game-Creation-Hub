using UnityEngine;
using static Kampf.Taktik;

namespace Kampf
{
    /// Der Kopf eines Begleiters (Geisel, Fahrer …): folgt mit gut 2 m Abstand, duckt sich unter Beschuss und geht in Deckung,
    /// kämpft nie. Zahlen aus src/kit/foot/ki.js („begleiter“). Kennt nur IUmwelt, läuft deshalb auch ohne Unity
    public class Begleitkopf
    {
        public enum Verhalten { Wartet, Folgt, Deckung }

        const float NAH = 2.2f, LOS = 2.9f, SUCHWEITE = 9, LEINE = 14, MAX_TEMPO = 6;
        const int ECKEN = 48;

        // ---------- Was der Körper zeigt ----------
        public Vector3 ort, vorher, tempo;
        /// Blick in Bogenmaß, 0 = Nord
        public float yaw, yawVorher;
        /// 0 steht … 1 hockt
        public float hocke;

        // ---------- Lage ----------
        public Verhalten lage = Verhalten.Wartet;
        /// Wem er folgt (null = bleibt, wo er ist)
        public Vector3? folgt;
        /// Sekunden, die er sich noch duckt
        public float unterFeuer;
        /// Zahlen für den Test: wie oft er festhing und neu gesetzt wurde
        public int haenger;

        readonly IUmwelt welt;
        readonly DeckungsRaster deckung;
        readonly Vector3[] weg = new Vector3[ECKEN];
        int wegN, wegI;
        float planT, suchT, klemmt, deckungT;
        bool laeuft;
        Vector3 wegZiel, gefahr;
        Deckungspunkt platz;

        public Begleitkopf(IUmwelt welt, DeckungsRaster deckung, Vector3 ort, float yawGrad)
        {
            this.welt = welt;
            this.deckung = deckung;
            this.ort = vorher = ort;
            yaw = yawVorher = yawGrad * Mathf.Deg2Rad;
        }

        /// Kugel knapp vorbei oder Treffer: ducken und Schutz vor dieser Richtung suchen
        public void Beschuss(Vector3 von, float sekunden)
        {
            if (unterFeuer <= 0) suchT = .15f; // eine Schrecksekunde
            unterFeuer = Mathf.Max(unterFeuer, sekunden);
            gefahr = von;
        }

        /// Genau einmal je 1/60 s
        public void Schritt(float dt)
        {
            vorher = ort;
            yawVorher = yaw;
            unterFeuer = Mathf.Max(0, unterFeuer - dt);
            Vector3? ziel = null, schau = null;
            float speed = 0;
            bool ducken = unterFeuer > 0;
            if (folgt is { } f)
            {
                float d = Flach(f, ort);
                bool andereEtage = Mathf.Abs(f.y - ort.y) > 1.5f;
                Deckungssuche(dt, f, d, andereEtage);
                if (platz != null)
                {
                    lage = Verhalten.Deckung;
                    float dp = Flach(platz.ort, ort);
                    if (dp > .25f) { ziel = Geh(platz.ort, dt); speed = 4.2f; ducken = dp < 1.5f; }
                    else { ducken = true; schau = gefahr; }
                }
                else
                {
                    lage = Verhalten.Folgt;
                    laeuft = andereEtage || d > (laeuft ? NAH : LOS);
                    if (laeuft)
                    {
                        ziel = Geh(f, dt);
                        speed = (d > 7 || andereEtage ? 5.4f : d > 3.6f ? 3.6f : 2.2f) * (ducken ? .6f : 1);
                        if (d > 7) ducken = false; // Anschluss halten geht vor
                    }
                    else { schau = f; wegN = 0; }
                }
            }
            else { lage = Verhalten.Wartet; laeuft = false; }
            Bewegen(dt, ziel, speed);
            Drehen(dt, schau);
            hocke = Sanft(hocke, ducken || lage == Verhalten.Wartet ? 1 : 0, 8, dt);
        }

        // ---------- Deckung ----------
        void Deckungssuche(float dt, Vector3 f, float d, bool andereEtage)
        {
            deckungT += dt;
            if (platz != null)
            {   // zurück zum Spieler: Es ist ruhig, er zieht weiter, oder der Platz ist zu lange nicht erreicht
                bool weg = Flach(platz.ort, f) > LEINE || andereEtage;
                bool ruhig = unterFeuer <= 0 && deckungT > 1.5f;
                bool nieDa = deckungT > 5 && Flach(platz.ort, ort) > .6f;
                if (weg || ruhig || nieDa) { platz = null; wegN = 0; suchT = 1; }
                return;
            }
            suchT -= dt;
            if (unterFeuer <= 0 || suchT > 0 || d > LEINE || deckung == null) return;
            suchT = .7f;
            platz = Suche(f);
            if (platz == null) return;
            deckungT = 0;
            wegN = 0;
            planT = 0;
        }
        Deckungspunkt Suche(Vector3 f)
        {
            Deckungspunkt best = null;
            float wert = 0;
            int zx = DeckungsRaster.Zelle(ort.x), zz = DeckungsRaster.Zelle(ort.z);
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++)
                foreach (var p in deckung.In(zx + i, zz + j))
                {
                    if (p.besetzt != null && p.besetzt.lebt || Mathf.Abs(p.ort.y - ort.y) > 1.2f) continue;
                    float de = Flach(p.ort, ort), df = Flach(p.ort, f), dg = Flach(p.ort, gefahr);
                    if (de > SUCHWEITE || df > LEINE - 2 || df < .9f || dg < 5) continue;
                    // Der Block muss zwischen ihm und der Gefahr liegen
                    float schutz = ((gefahr.x - p.ort.x) * -p.normale.x + (gefahr.z - p.ort.z) * -p.normale.z) / dg;
                    if (schutz < .55f) continue;
                    float w = 12 + schutz * 5 - de - df * .4f;
                    if (w > wert) { wert = w; best = p; }
                }
            return best;
        }

        // ---------- Wege ----------
        Vector3? Geh(Vector3 zu, float dt)
        {
            planT -= dt;
            bool neu = wegN == 0 || Flach(wegZiel, zu) > 1.5f || Mathf.Abs(wegZiel.y - zu.y) > 1.2f;
            if (neu && planT <= 0)
            {
                planT = .5f;
                wegZiel = zu;
                wegI = 0;
                if (!welt.Weg(ort, zu, weg, out wegN)) { wegN = 0; planT = 1; }
            }
            // Auf der Treppe liegen zwei Ecken fast übereinander: Höhe zählt mit
            while (wegI < wegN && Flach(weg[wegI], ort) < .4f && Mathf.Abs(weg[wegI].y - ort.y) < 1.2f) wegI++;
            return wegI < wegN ? weg[wegI] : zu;
        }

        // ---------- Bewegen ----------
        void Bewegen(float dt, Vector3? ziel, float speed)
        {
            float vx = 0, vz = 0;
            if (ziel is { } z && speed > 0)
            {
                float gx = z.x - ort.x, gz = z.z - ort.z, gl = Laenge(gx, gz);
                if (gl > .05f)
                {
                    float v = platz != null ? Mathf.Min(speed, gl * 7 + .2f) : speed;
                    vx = gx / gl * v;
                    vz = gz / gl * v;
                }
            }
            float soll = Laenge(vx, vz);
            // Dem Spieler ausweichen, damit er in Türen und auf Treppen nie festsitzt
            if (folgt is { } f && Mathf.Abs(f.y - ort.y) < 1.5f)
            {
                float dx = ort.x - f.x, dz = ort.z - f.z, d = Laenge(dx, dz);
                if (d < 1 && d > .01f) { float k = (1 - d) * 5 / d; vx += dx * k; vz += dz * k; }
            }
            float v2 = Laenge(vx, vz);
            if (v2 > MAX_TEMPO) { vx *= MAX_TEMPO / v2; vz *= MAX_TEMPO / v2; }
            tempo = new Vector3(Sanft(tempo.x, vx, 9, dt), 0, Sanft(tempo.z, vz, 9, dt));
            var neu = ort;
            float weite = Laenge(tempo.x, tempo.z) * dt;
            if (weite > 1e-4f)
            {
                if (welt.Rand(ort, ort + tempo * dt, out neu, out var n))
                {   // an der Kante entlanggleiten
                    float rein = tempo.x * n.x + tempo.z * n.z;
                    if (rein < 0) tempo = new Vector3(tempo.x - n.x * rein, 0, tempo.z - n.z * rein);
                    welt.Rand(neu, neu + tempo * dt, out neu, out _);
                }
                float hoehe = welt.Hoehe(neu);
                neu.y = Mathf.Abs(hoehe - ort.y) > 1 ? hoehe : Sanft(ort.y, hoehe, 14, dt);
            }
            float schritt = Flach(neu, ort) / dt;
            ort = neu;
            // Klemmt er: neu planen, danach auf den nächsten freien Platz
            klemmt = soll > .5f && schritt < soll * .25f ? klemmt + dt : Mathf.Max(0, klemmt - dt * 2);
            if (klemmt < .8f) return;
            klemmt = 0;
            haenger++;
            wegN = 0;
            planT = 0;
            platz = null;
            if (welt.Boden(ort, 2, out var p) && Flach(p, ort) < 1) ort = p;
        }
        void Drehen(float dt, Vector3? schau)
        {
            float wunsch = yaw;
            if (Laenge(tempo.x, tempo.z) > .5f) wunsch = Mathf.Atan2(tempo.x, tempo.z);
            else if (schau is { } s && Flach(s, ort) > .3f) wunsch = Mathf.Atan2(s.x - ort.x, s.z - ort.z);
            yaw = yaw + Wickle(wunsch - yaw) * (1 - Mathf.Exp(-dt * 7));
        }
    }
}
