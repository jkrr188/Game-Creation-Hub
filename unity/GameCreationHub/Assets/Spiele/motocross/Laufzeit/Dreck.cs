using Mx;
using UnityEngine;
using UnityEngine.Rendering;
using R = UnityEngine.Random;

/// Dreck, den man spürt: Das Hinterrad schleudert eine Fontäne aus echten Klumpen und Krümeln (Flugbahnen in Erdwurf.cs), dazwischen Schwärme feiner Erde,
/// dazu Staub, der in der Luft stehen bleibt. Auch Gegner werfen, und wer dahinter fährt, bekommt es ab. Spritzer auf der Brille mit Abreißfolie.
/// Gebaut von Editor/MotocrossDreck.cs. Motocross.cs ruft jedes Bild Zeige auf, dazu Aufprall und Sturz; FeldAnzeige.cs ruft Gegner
public class Dreck : MonoBehaviour
{
    // ---- Zum Nachstellen in Unity ----
    /// Obergrenzen: mehr lebt nie gleichzeitig. Weniger STAUB = sofort billiger, jede Wolke füllt bis zu ein Fünftel des Bildes
    public const int STAUB = 160, SCHWARM = 330, FAHNE = 70, SCHWEB = 60;
    /// Klumpen weiter weg als so (Meter) werden nicht gezeichnet · ab hier werfen sie keinen Schatten mehr: nur die der großen Netze
    const float SICHT = 75;
    /// Mengen: Klumpen aus Erdwurf.Klumpen mal diese Zahl · Schwärme und weiche Fahnen je Klumpen · Staubwolken je Sekunde bei vollem Aufruhr
    const float VIEL = 1.7f, SCHWARM_JE = 2.4f, FAHNE_JE = .42f, STAUB_VOLL = 38;
    /// Ab dieser Nässe spritzt es statt zu stauben · Spritzer je Sekunde bei 1 m/s auf ganz nassem Boden
    const float NASS_AB = .55f, SPRITZT = 4;
    /// Gegner werfen so viel weniger und nur bis zu dieser Entfernung
    const float GEGNER = .35f, GEGNER_WEIT = 45, GEGNER_STAUB_WEIT = 90;
    /// Stollen graben: So viel zählt der Schlupf (höchstens so viel m/s dazu) und so viel je m/s² Schub am Boden. Schub bestimmt den Start, Schlupf die Kurve und den Gasstoß
    const float GRABEN = 2.6f, GRABEN_BIS = 3, GRABEN_SCHUB = .35f;
    /// Nach einem Treffer (Fahrwerk.kick) greift das Hinterrad voll zu: so viel m/s mehr gräbt es · dasselbe am Kurvenausgang, wenn das Motorrad sich unter Gas aufrichtet
    const float GRABEN_KICK = 3.2f, GRABEN_AUSGANG = 2.6f;
    /// Die Räder schieben im Anlieger Erde über die Kante: Brocken je Sekunde bei vollem Druck
    const float KANTE = 26;
    /// Größe einer Staubwolke beim Entstehen und Lebensdauer (Sekunden). Sie wächst danach auf etwa das Dreifache
    const float WOLKE_AB = 1.1f, WOLKE_BIS = 1.9f, STEHT_AB = 2.6f, STEHT_BIS = 4.6f;
    const float HINTEN = .74f, WEIT = 11, HOCH = 3.2f; // Achse vor und hinter der Mitte, halbe Kantenlänge des Kastens mit Schwebstaub

    // ---- Vom Bau gesetzt ----
    public ParticleSystem staub, schwarm, fahne, schweb;
    /// Fünf Netze in der Reihenfolge von Erdwurf.PLATZ, alle mit Durchmesser 1
    public Mesh[] klumpen;
    public Material erde;
    public Texture2D tropfen;
    public Camera kamera;
    /// trocken 0 … 1,5 = wie viel Staub dieser Boden gibt · grob 0 … 1 = wie groß die Klumpen werden (Lehm viel, Staubpiste wenig)
    public float trocken = .8f, grob = .5f;

    // ---- Vom Spiel gesetzt ----
    /// ego = Sicht aus dem Helm. visier 0 … 1 = wie stark Dreck auf der Brille zu sehen ist, 0 = aus
    [System.NonSerialized] public bool ego;
    public float visier = .6f, menge = 1;
    /// 0 … 1: So fest drückt sich das Motorrad gerade in den Anlieger
    [System.NonSerialized] public float walken;
    /// 0 … 1: So viel Dreck eines Gegners trifft den Spieler gerade (für Klang und Vibration)
    public float Hagel { get; private set; }
    /// Zählt jede abgerissene Folie, damit man sie hören kann
    public int Folien { get; private set; }

    /// Was zwischen zwei Bildern je Motorrad gemerkt wird
    public sealed class Spur
    {
        public Vector3 hinten, vorn;
        public float staub, klumpen, schwarm, fahne, vorderrad, wasser;
        public bool da;
    }

    Fahrwerk b;
    Erdwurf wurf;
    Motorrad rad;
    readonly Spur meine = new();
    readonly Vector3 wind = new(.35f, 0, .22f);
    float restDunst, hagelZiel, inKurve, restKante;
    int gezeigt = -1;
    bool steht;

    static Vector3 Vorn(float yaw) => new(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
    static Vector3 Rechts(float yaw) => new(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
    /// Wie viel lose Erde liegt hier: 1 auf der Bahn, fast 0 im Gras
    static float Untergrund(Strecke T, float x, float z) => Mathf.Lerp(.05f, 1, Mathf.Clamp01(T.erde[T.Zelle(x, z)] * 1.4f - .2f));

    // ---------- Was die Räder mit dem Boden machen ----------
    /// So viel schneller (+) oder beim Bremsen langsamer (−) als der Boden läuft der Hinterreifen, gemessen am Fahrwerk (m/s). In der Luft 0
    static float Schlupf(Fahrwerk b) => b.radH.boden ? (b.radH.drehzahl * Motorrad.RAD - b.tempo) * (b.tempo < 0 ? -1 : 1) : 0;
    /// Wie stark das Rad gräbt (m/s): Stollen reißen schon bei wenig Schlupf viel Erde los, und je kräftiger das Rad schiebt, desto mehr
    public static float Ueberdreht(Fahrwerk b)
    {
        if (!b.radH.boden) return 0;
        float s = Mathf.Max(0, Schlupf(b));
        return Mathf.Min(s * GRABEN, s + GRABEN_BIS) + (GRABEN_SCHUB * Mathf.Max(0, b.schubJetzt) + GRABEN_KICK * b.kick) * Mathf.Clamp01(b.gas * 2);
    }
    /// Seitlich schrubbt das Heck so schnell über den Boden (m/s): vom Rutschen und schon vorher von der Seitenkraft in der Kurve
    static float Quer(Fahrwerk b) => Mathf.Abs(b.tempo * Mathf.Sin(b.schlupf)) + .11f * Mathf.Min(20, Mathf.Abs(b.quer));

    /// Erde vom Hinterrad: am eigenen Motorrad voll, bei Gegnern weniger. Gibt zurück, wie stark es gerade wirft (m/s Reibung mal lose Erde)
    float Hinterrad(Spur s, Fahrwerk f, Vector3 ort, float yaw, float kipp, float viel, float dt, float dazu = 0)
    {
        var T = f.T;
        float v = Mathf.Abs(f.tempo), ueber = Ueberdreht(f) + dazu, quer = Quer(f), blockiert = Mathf.Max(0, -Schlupf(f));
        float felge = Mathf.Max(0, v + ueber - blockiert), reibt = Mathf.Sqrt((ueber - blockiert) * (ueber - blockiert) + quer * quer);
        float lose = Untergrund(T, ort.x, ort.z), locker = f.relief != null ? Mathf.Max(.35f, f.relief.Locker(ort.x, ort.z)) : .6f;
        float stueck = Erdwurf.Klumpen(reibt, locker) * (.75f + v * .035f) * lose * viel * VIEL * menge; // schnell unterwegs reißt jeder Stollen auf mehr Weg Erde los
        s.klumpen += stueck * dt;
        if (s.klumpen < 1) return stueck;

        var vorn = Vorn(yaw);
        var rechts = Rechts(yaw);
        vorn.y = Mathf.Tan(f.neig); // die Fontäne steht mit dem Hang schräg
        var fahrt = new Vector3(f.vx, f.vy, f.vz);
        var auf = Vector3.up * Mathf.Cos(kipp) - rechts * Mathf.Sin(kipp); // kipp − = rechts
        for (; s.klumpen >= 1; s.klumpen--)
        {
            var o = Vector3.Lerp(s.hinten, ort, wurf.Zufall()) + rechts * wurf.Zufall(-.055f, .055f);
            // Die dicken Brocken verlassen den Reifen früh und flach, die feinen laufen weiter mit herum und fliegen höher
            float w = wurf.Zufall();
            Wirf(o, w * .8f, .45f, .95f, wurf.Klumpengroesse(grob));
            for (int i = 0; i < Erdwurf.KRUEMEL_JE; i++) Wirf(o, wurf.Zufall(), .35f, .95f, wurf.Kruemelgroesse());
            // Die feine Erde ist ein dichter Fächer: flach und schnell unten, dünn und hoch oben
            for (s.schwarm += SCHWARM_JE; s.schwarm >= 1; s.schwarm--)
            {
                float hoch = wurf.Zufall();
                var u = Erdwurf.Schleuder(fahrt, vorn, auf, felge, Erdwurf.Winkel(felge, hoch), wurf.Zufall(.45f, .85f)) + rechts * wurf.Zufall(-.5f, .5f);
                Schwarm(o + Vector3.up * .1f + u * wurf.Zufall(0, dt + .02f), u, wurf.Zufall(.6f, 1.1f), Mathf.Clamp(.35f + u.y * .16f, .4f, 1.1f), Mathf.Lerp(1, .6f, hoch));
            }
            for (s.fahne += FAHNE_JE; s.fahne >= 1; s.fahne--)
            {
                var u = Erdwurf.Schleuder(fahrt, vorn, auf, felge, Erdwurf.Winkel(felge, wurf.Zufall() * .8f), wurf.Zufall(.35f, .7f)) + rechts * wurf.Zufall(-.4f, .4f);
                Fein(o + Vector3.up * .12f + u * wurf.Zufall(.01f, dt + .03f), u, wurf.Zufall(.26f, .44f), wurf.Zufall(.45f, .85f), wurf.Zufall(.6f, 1));
            }
        }
        return stueck;

        void Wirf(Vector3 o, float hoch, float ab, float bis, float groesse)
        {
            var u = Erdwurf.Schleuder(fahrt, vorn, auf, felge, Erdwurf.Winkel(felge, hoch), wurf.Zufall(ab, bis));
            // Der Schwall geht auseinander: je schneller, desto breiter
            float breit = .4f + .07f * u.magnitude;
            wurf.Wirf(o + u * wurf.Zufall(0, dt), u + rechts * wurf.Zufall(-breit, breit) + Vector3.up * wurf.Zufall(0, .3f), groesse);
        }
    }
    /// Das Vorderrad schiebt in Kurven und beim Bremsen einen kleinen Wulst zur Seite
    void Vorderrad(Spur s, Fahrwerk f, Vector3 ort, float yaw, float dt)
    {
        float v = Mathf.Abs(f.tempo), reibt = v * (.10f * Mathf.Abs(f.lenk) + .22f * f.brems);
        float stueck = Erdwurf.Klumpen(reibt, .5f) * .5f * Untergrund(f.T, ort.x, ort.z) * VIEL * menge;
        for (s.vorderrad += stueck * dt; s.vorderrad >= 1; s.vorderrad--)
        {
            var o = Vector3.Lerp(s.vorn, ort, wurf.Zufall());
            float seite = Mathf.Abs(f.lenk) > .2f ? -Mathf.Sign(f.lenk) : wurf.Zufall() < .5f ? -1 : 1; // nach außen
            for (int i = 0; i < 4; i++)
            {
                var u = new Vector3(f.vx, 0, f.vz) * wurf.Zufall(.3f, .8f) + Rechts(yaw) * (seite * wurf.Zufall(.4f, 1.2f + .12f * v)) + Vector3.up * wurf.Zufall(.4f, 1 + .09f * v);
                wurf.Wirf(o, u, i == 0 ? wurf.Klumpengroesse(grob * .5f) : wurf.Kruemelgroesse());
            }
        }
    }

    /// Auf nassem Boden drückt jeder Reifen das Wasser als flaches V zur Seite. Heller als die Erde, weil es glänzt
    void Spritzwasser(Spur s, Fahrwerk f, Vector3 vorn, Vector3 hinten, float yaw, float viel, float dt)
    {
        float nass = f.relief != null ? f.relief.Nass(vorn.x, vorn.z) : 0, v = Mathf.Abs(f.tempo);
        if (nass <= NASS_AB || v < 3) { s.wasser = 0; return; }
        float k = Mathf.Clamp01((nass - NASS_AB) / (1 - NASS_AB));
        for (s.wasser += k * Mathf.Min(v, 22) * SPRITZT * viel * menge * dt; s.wasser >= 1; s.wasser--)
        {
            float seite = wurf.Zufall() < .5f ? -1 : 1, w = wurf.Zufall();
            bool vorderrad = wurf.Zufall() < .6f;
            var u = new Vector3(f.vx, 0, f.vz) * wurf.Zufall(.25f, .6f) + Rechts(yaw) * (seite * (.8f + (.4f + .11f * v) * w)) + Vector3.up * (.5f + .075f * v * wurf.Zufall());
            var o = (vorderrad ? Vector3.Lerp(s.vorn, vorn, wurf.Zufall()) : Vector3.Lerp(s.hinten, hinten, wurf.Zufall())) + Rechts(yaw) * (seite * .08f) + Vector3.up * .05f;
            Schwarm(o, u, wurf.Zufall(.35f, .75f), wurf.Zufall(.3f, .55f), .8f, NASS);
            if (w < .3f) Fein(o, u * .7f, wurf.Zufall(.14f, .24f), wurf.Zufall(.25f, .4f), .5f * k, NASS);
        }
    }
    /// Unity rechnet Teilchenfarben noch in linear um: .86 sind rund 70 %. Der Stoff ist dafür heller angelegt (NASS_HELL in MotocrossDreck.cs)
    static readonly Color NASS = Color.white, ERDE = new(.86f, .86f, .86f);

    // ---------- Staub ----------
    /// Aufruhr 0 … 1: Fahrtwind wirbelt ein wenig auf, ein grabendes, rutschendes oder bremsendes Rad viel mehr
    static float Aufruhr(Fahrwerk f)
    {
        float v = Mathf.Abs(f.tempo);
        return Mathf.Clamp01((v - 1.5f) / 5) * Mathf.Clamp01(Mathf.Min(v, 30) * .014f + (Ueberdreht(f) + Quer(f)) * .09f + f.brems * .25f);
    }
    /// Wie sehr es hier staubt: feuchter Boden bindet den Staub
    float Staubig(Fahrwerk f, float x, float z)
    {
        float nass = f.relief != null ? f.relief.Nass(x, z) : .3f, q = Mathf.Clamp01(1.25f - nass);
        return Untergrund(f.T, x, z) * trocken * q * menge;
    }
    void Fahne(Spur s, Fahrwerk f, Vector3 ort, float yaw, float aufruhr, float staubig, float groesser, float dt)
    {
        var fahrt = new Vector3(f.vx, 0, f.vz);
        for (s.staub += aufruhr * staubig * STAUB_VOLL * dt; s.staub >= 1; s.staub--)
        {
            // Der Sog nimmt den Staub ein Stück mit, dann bleibt er in der Luft stehen und treibt mit dem Wind
            var v = fahrt * R.Range(.18f, .42f) + Rechts(yaw) * R.Range(-1.1f, 1.1f) + Vector3.up * R.Range(.5f, 1.5f);
            Wolke(Vector3.Lerp(s.hinten, ort, R.value) + Vector3.up * .15f, v, R.Range(WOLKE_AB, WOLKE_BIS) * groesser, R.Range(STEHT_AB, STEHT_BIS), Mathf.Lerp(.5f, 1, aufruhr) * R.Range(.75f, 1));
        }
    }
    void Wolke(Vector3 ort, Vector3 v, float groesse, float dauer, float dichte) => staub.Emit(new ParticleSystem.EmitParams
    {
        position = ort, velocity = v + wind, startSize = groesse, startLifetime = dauer, startColor = new Color(1, 1, 1, dichte),
    }, 1);
    void Schwarm(Vector3 ort, Vector3 v, float groesse, float dauer, float dichte = 1, Color? ton = null) => Los(schwarm, ort, v, groesse, dauer, dichte, ton);
    /// Weiche Erdfahne
    void Fein(Vector3 ort, Vector3 v, float groesse, float dauer, float dichte, Color? ton = null) => Los(fahne, ort, v, groesse, dauer, dichte, ton);
    static void Los(ParticleSystem p, Vector3 ort, Vector3 v, float groesse, float dauer, float dichte, Color? ton)
    {
        if (!p) return;
        var c = ton ?? ERDE;
        c.a = dichte;
        p.Emit(new ParticleSystem.EmitParams { position = ort, velocity = v, startSize = groesse, startLifetime = dauer, startColor = c }, 1);
    }

    // ---------- Jedes Bild ----------
    void Bereit(Strecke T, Relief relief)
    {
        if (wurf != null) return;
        useGUILayout = false; // die Spritzer auf der Brille rechnen ihre Orte selbst: spart je Bild einen OnGUI-Durchgang
        wurf = new Erdwurf(T.Sicht, relief == null ? null : (x, z) => T.Sicht(x, z) + relief.Hoehe(x, z));
        var spiel = FindAnyObjectByType<Motocross>();
        rad = spiel ? spiel.rad : null;
    }

    public void Zeige(Fahrwerk f, float dt)
    {
        b = f;
        if (!staub || dt <= 0) return;
        var T = b.T;
        Bereit(T, b.relief);
        Halte(false);
        // Dort, wo das Rad im Bild gerade steht: Die Rechnung ist ihm bis zu 1/60 s voraus, bei Tempo sähe man eine Lücke
        var mitte = new Vector3(b.x, 0, b.z);
        if (rad && b.sturz <= 0 && (rad.transform.position - new Vector3(b.x, b.y, b.z)).sqrMagnitude < 4) mitte = rad.transform.position;
        Stelle(T, mitte, b.yaw, out var hinten, out var vorn);
        if (!meine.da || (hinten - meine.hinten).sqrMagnitude > 16) (meine.hinten, meine.vorn) = (hinten, vorn); // nach dem Zurücksetzen keine Spur quer über die Karte
        meine.da = true;
        float staubig = Staubig(b, hinten.x, hinten.z);
        if (b.sturz > 0)
        {
            float rest = new Vector2(b.vx, b.vz).magnitude;
            if (b.y < T.Sicht(b.x, b.z) + .5f) Fahne(meine, b, hinten, b.yaw, Mathf.Clamp01(rest * .08f), staubig, 1, dt);
        }
        else if (b.boden)
        {
            Fahne(meine, b, hinten, b.yaw, Aufruhr(b), staubig, 1, dt);
            Hinterrad(meine, b, hinten, b.yaw, b.kipp, 1, dt, GRABEN_AUSGANG * Ausgang(dt));
            Kante(vorn, hinten, dt);
            Vorderrad(meine, b, vorn, b.yaw, dt);
            Spritzwasser(meine, b, vorn, hinten, b.yaw, 1, dt);
        }
        (meine.hinten, meine.vorn) = (hinten, vorn);
        Dunst(dt);
        Schweben();
        Hagel = Mathf.MoveTowards(Hagel, hagelZiel, dt * 5);
        if (ego && hagelZiel > .25f && R.value < hagelZiel * dt * 3.5f) Fleckig(1);
        hagelZiel = 0;
        Brille(dt);
        Zeichne(dt);
    }
    /// 0 … 1: Das Motorrad lag gerade noch in der Kurve und richtet sich unter Gas wieder auf
    float Ausgang(float dt)
    {
        float q = Mathf.Min(1, Mathf.Abs(b.quer) / 14);
        inKurve = Mathf.Max(q, inKurve - dt * 1.3f);
        return Mathf.Clamp01((inKurve - q) * 2) * Mathf.Clamp01((b.gas - .4f) * 2.5f);
    }
    /// Im Anlieger spritzt die Kante: Beide Räder drücken Erde nach außen und oben über den Wall
    void Kante(Vector3 vorn, Vector3 hinten, float dt)
    {
        if (walken < .25f) { restKante = 0; return; }
        float v = Mathf.Abs(b.tempo), lose = Untergrund(b.T, hinten.x, hinten.z) * menge, seite = b.kipp < 0 ? -1 : 1; // kipp − = rechts, also fliegt es nach links
        var rechts = Rechts(b.yaw);
        for (restKante += KANTE * walken * lose * Mathf.Min(1.5f, v / 10) * dt; restKante >= 1; restKante--)
        {
            bool hinterrad = wurf.Zufall() < .65f;
            var o = (hinterrad ? Vector3.Lerp(meine.hinten, hinten, wurf.Zufall()) : Vector3.Lerp(meine.vorn, vorn, wurf.Zufall())) + rechts * (seite * .08f) + Vector3.up * .05f;
            var u = new Vector3(b.vx, 0, b.vz) * wurf.Zufall(.3f, .75f) + rechts * (seite * wurf.Zufall(1.2f, 2.2f + .16f * v)) + Vector3.up * wurf.Zufall(1.1f, 2 + .12f * v);
            wurf.Wirf(o, u, wurf.Klumpengroesse(grob * .7f));
            for (int i = 0; i < 2; i++) wurf.Wirf(o, u * wurf.Zufall(.6f, 1.2f), wurf.Kruemelgroesse());
            Schwarm(o, u * .85f, wurf.Zufall(.45f, .85f), wurf.Zufall(.4f, .75f));
            if (wurf.Zufall() < .4f) Fein(o, u * .7f, wurf.Zufall(.22f, .38f), wurf.Zufall(.4f, .7f), .55f + .35f * walken);
        }
    }
    static void Stelle(Strecke T, Vector3 mitte, float yaw, out Vector3 hinten, out Vector3 vorn)
    {
        var v = Vorn(yaw) * HINTEN;
        hinten = mitte - v;
        hinten.y = T.Sicht(hinten.x, hinten.z) + .03f;
        vorn = mitte + v;
        vorn.y = T.Sicht(vorn.x, vorn.z) + .03f;
    }
    /// In der Pause und im Standfoto rechnet niemand weiter, die Klumpen müssen trotzdem im Bild bleiben. Staub und Schwarm liefen sonst allein weiter:
    /// Das Motorrad steht, und über ihm steigt eine Wolke auf
    void LateUpdate()
    {
        if (wurf == null || gezeigt == Time.frameCount) return;
        Halte(true);
        Zeichne(0);
    }
    void Halte(bool an)
    {
        if (steht == an) return;
        steht = an;
        foreach (var p in new[] { staub, schwarm, fahne })
        {
            if (!p) continue;
            if (an) p.Pause(); else p.Play();
        }
    }

    /// Ein Gegner: dieselbe Fontäne mit weniger Stücken. Fährt der Spieler dicht dahinter, prasselt es auf ihn ein
    public void Gegner(Spur s, Fahrwerk f, Lage l, float abstand, float landung, float dt)
    {
        if (!staub || dt <= 0 || b == null) return; // b fehlt nur im allerersten Bild
        var T = f.T;
        Bereit(T, b.relief);
        Stelle(T, l.ort, l.yaw, out var hinten, out var vorn);
        if (!s.da || (hinten - s.hinten).sqrMagnitude > 16) (s.hinten, s.vorn) = (hinten, vorn);
        s.da = true;
        bool unten = f.boden || f.sturz > 0 && l.ort.y < hinten.y + .5f;
        if (unten && abstand < GEGNER_STAUB_WEIT)
        {
            float staubig = Staubig(f, hinten.x, hinten.z) * Mathf.Lerp(.55f, .25f, abstand / GEGNER_STAUB_WEIT);
            if (landung > 1.5f) s.staub += Mathf.Min(5, landung * .6f) * staubig;
            Fahne(s, f, hinten, l.yaw, f.sturz > 0 ? .5f : Aufruhr(f), staubig, 1.25f, dt);
        }
        if (f.boden && f.sturz <= 0 && abstand < GEGNER_WEIT)
        {
            float wirft = Hinterrad(s, f, hinten, l.yaw, l.kipp, GEGNER, dt) / GEGNER;
            if (abstand < GEGNER_WEIT * .6f) Spritzwasser(s, f, vorn, hinten, l.yaw, GEGNER, dt);
            if (abstand < 11)
            {
                // Im Kegel hinter seinem Hinterrad?
                var weg = new Vector3(b.x - hinten.x, 0, b.z - hinten.z);
                var zurueck = -Vorn(l.yaw);
                float laengs = Vector3.Dot(weg, zurueck), quer = (weg - zurueck * laengs).magnitude;
                if (laengs > 0) hagelZiel = Mathf.Max(hagelZiel, Mathf.Clamp01(wirft / 60) * Mathf.Clamp01(1.4f - quer / (.8f + laengs * .22f)) * Mathf.Clamp01(1.3f - laengs / 10));
            }
        }
        (s.hinten, s.vorn) = (hinten, vorn);
    }

    void Zeichne(float dt)
    {
        gezeigt = Time.frameCount;
        if (!erde || klumpen == null || klumpen.Length < Erdwurf.SORTEN) return;
        var auge = kamera ? kamera.transform.position : new Vector3(b.x, b.y, b.z);
        wurf.Schritt(Mathf.Min(dt, .1f), auge, SICHT);
        var stoff = Stil.Schalter.Stoff(erde);
        for (int s = 0; s < Erdwurf.SORTEN; s++)
        {
            int n = wurf.zahl[s];
            if (n == 0) continue;
            var p = new RenderParams(stoff)
            {
                worldBounds = new Bounds(auge, Vector3.one * (2 * SICHT)), layer = gameObject.layer, receiveShadows = true,
                shadowCastingMode = s < Erdwurf.KRUEMEL ? ShadowCastingMode.On : ShadowCastingMode.Off, motionVectorMode = MotionVectorGenerationMode.Object,
            };
            // 64 KB je Aufruf sind die Grenze der Grafikkarte: vier Matrizen je Stück, also höchstens 250
            for (int ab = 0; ab < n; ab += 250) Graphics.RenderMeshInstanced(p, klumpen[s], 0, wurf.bilder[s], Mathf.Min(250, n - ab), ab);
        }
    }

    // ---------- Landung und Sturz ----------
    /// Landung: Ring aus Staub nach außen, dazu drücken beide Räder die Erde in einem V zur Seite. Aufprall in m/s, ab 1,5 sichtbar, ab 13 voll
    /// Güte 1 = genau in den Hang: Die Reifen drücken die Erde kräftig und sauber nach links und rechts weg · 0 = es staubt wild rundherum
    public void Aufprall(float staerke, float guete = .5f)
    {
        if (b == null || !staub || wurf == null) return;
        float k = Mathf.Clamp01((staerke - 1.5f) / 11.5f), lose = Untergrund(b.T, b.x, b.z) * menge;
        if (k <= 0) return;
        Stoss((int)((3 + 11 * k) * (1.25f - .5f * guete) * Staubig(b, b.x, b.z)), 1.8f + 4.4f * k, .4f + .55f * k);
        Spritzen((int)((16 + 40 * k) * (.8f + .5f * guete) * lose), Mathf.Clamp01(.12f + k + .25f * guete));
        if (ego && k > .45f) Fleckig(1 + (int)(k * 2));
    }
    public void Sturz()
    {
        if (b == null || !staub || wurf == null) return;
        Stoss((int)(13 * Staubig(b, b.x, b.z)), 3.6f, .95f);
        Spritzen((int)(40 * Untergrund(b.T, b.x, b.z) * menge), .9f);
        if (ego) Fleckig(5);
    }
    void Stoss(int n, float tempo, float dichte)
    {
        for (int i = 0; i < n; i++)
        {
            float w = (i + R.value) / n * Mathf.PI * 2;
            var r = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w));
            var o = new Vector3(b.x, 0, b.z) + Vorn(b.yaw) * R.Range(-.8f, .8f) + r * .25f;
            o.y = b.T.Sicht(o.x, o.z) + .15f;
            var v = new Vector3(b.vx, 0, b.vz) * R.Range(.35f, .8f) + r * tempo * R.Range(.6f, 1.2f) + Vector3.up * R.Range(.2f, .7f) * (1 + tempo * .15f);
            Wolke(o, v, R.Range(WOLKE_AB, WOLKE_BIS) * 1.15f, R.Range(2.6f, 4.6f), dichte * R.Range(.7f, 1));
        }
    }
    void Spritzen(int n, float k)
    {
        var rechts = Rechts(b.yaw);
        for (int i = 0; i < n; i++)
        {
            float seite = i % 4 < 2 ? 1 : -1;
            var o = new Vector3(b.x, 0, b.z) + Vorn(b.yaw) * (i % 2 == 0 ? -HINTEN : HINTEN) + rechts * (seite * .07f);
            o.y = b.T.Sicht(o.x, o.z) + .04f;
            var v = new Vector3(b.vx, 0, b.vz) * wurf.Zufall(.35f, .85f) + rechts * (seite * wurf.Zufall(.6f, 1.6f + 3.2f * k)) + Vector3.up * wurf.Zufall(.6f, 1.4f + 3.4f * k);
            wurf.Wirf(o, v, wurf.Klumpengroesse(grob));
            for (int j = 0; j < 3; j++) wurf.Wirf(o, v * wurf.Zufall(.5f, 1.3f) + Vector3.up * wurf.Zufall(0, 1), wurf.Kruemelgroesse());
            Schwarm(o + Vector3.up * .06f, v * wurf.Zufall(.6f, 1), wurf.Zufall(.5f, 1), wurf.Zufall(.4f, .8f));
            if (i % 2 == 0) Fein(o + Vector3.up * .06f, v * .75f, wurf.Zufall(.26f, .46f), wurf.Zufall(.4f, .75f), .55f + .4f * k); // auch auf nassem Boden, wo kein Staub steht
        }
    }

    // ---------- Luft ----------
    /// Alter Staub, der weiter vorn noch über der Bahn hängt: Darin sieht man das Gegenlicht auch, wenn die eigene Fahne hinter einem liegt
    void Dunst(float dt)
    {
        for (restDunst += Mathf.Clamp01(Mathf.Abs(b.tempo) / 20) * 1.1f * trocken * menge * dt; restDunst >= 1; restDunst--)
        {
            var o = b.T.Ort(b.T.Vor(b.s, R.Range(35f, 75f)), R.Range(-b.T.W, b.T.W), out _);
            o.y = b.T.Sicht(o.x, o.z) + R.Range(.3f, 1.1f);
            Wolke(o, Vector3.up * .1f, R.Range(2.2f, 3.2f), R.Range(5f, 7f), R.Range(.07f, .16f));
        }
    }

    /// Schwebstaub: feste Zahl feiner Punkte in einem Kasten vor der Kamera. Wer hinten herausfällt, kommt vorn wieder herein, am Rand sind sie unsichtbar
    readonly ParticleSystem.Particle[] punkte = new ParticleSystem.Particle[SCHWEB];
    int punktZahl;
    void Schweben()
    {
        if (!schweb || !kamera) return;
        var k = kamera.transform;
        var m = k.position + k.forward * WEIT * .7f;
        float t = Time.time, dt = Mathf.Min(Time.deltaTime, .1f), da = Mathf.Min(1, trocken) * menge;
        if (punktZahl == 0)
        {
            for (int i = 0; i < SCHWEB; i++)
                punkte[i] = new ParticleSystem.Particle
                {
                    position = m + new Vector3(R.Range(-WEIT, WEIT), R.Range(-HOCH, HOCH), R.Range(-WEIT, WEIT)),
                    startSize = R.Range(.008f, .020f), startLifetime = 1e4f, remainingLifetime = 1e4f, randomSeed = (uint)i + 1,
                };
            punktZahl = SCHWEB;
        }
        for (int i = 0; i < SCHWEB; i++)
        {
            var d = punkte[i].position + new Vector3(wind.x + Mathf.Sin(t * .7f + i) * .25f, Mathf.Sin(t * .5f + i * 2.4f) * .15f, wind.z + Mathf.Cos(t * .6f + i) * .25f) * dt - m;
            d.x -= Mathf.Round(d.x / (2 * WEIT)) * 2 * WEIT;
            d.y -= Mathf.Round(d.y / (2 * HOCH)) * 2 * HOCH;
            d.z -= Mathf.Round(d.z / (2 * WEIT)) * 2 * WEIT;
            punkte[i].position = m + d;
            float rand = Mathf.Max(Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)) / WEIT, Mathf.Abs(d.y) / HOCH);
            punkte[i].startColor = new Color(1, 1, 1, Mathf.Clamp01((1 - rand) * 3) * da);
        }
        schweb.SetParticles(punkte, SCHWEB);
    }

    // ---------- Brille: unscharfe Flecken am Rand. Wird es zu viel, reißt der Fahrer in einem ruhigen Moment die oberste Folie ab ----------
    struct Fleck { public Vector2 ort; public float groesse, zeit; public int bild; }
    const int FOLIE_AB = 7; // so viele Flecken, dann ist die Folie fällig
    const float FOLIE_DAUER = .30f;
    readonly Fleck[] flecken = new Fleck[14];
    int naechster;
    float ruhig, folie;
    void Fleckig(int n)
    {
        for (; n > 0; n--)
        {
            float w = R.Range(0, Mathf.PI * 2), r = R.Range(.37f, .49f);
            flecken[naechster++ % flecken.Length] = new Fleck { ort = new(.5f + Mathf.Cos(w) * r, .5f + Mathf.Sin(w) * r), groesse = R.Range(.04f, .12f), zeit = R.Range(5f, 9f), bild = R.Range(0, 4) };
        }
    }
    void Brille(float dt)
    {
        int da = 0;
        for (int i = 0; i < flecken.Length; i++)
        {
            if (flecken[i].zeit <= 0) continue;
            flecken[i].zeit -= dt;
            flecken[i].ort.y += dt * .004f;
            da++;
        }
        if (folie > 0)
        {
            folie -= dt;
            // Der Rand der Folie läuft von links nach rechts und nimmt alles mit
            float rand = 1.1f - 1.2f * Mathf.Clamp01(folie / FOLIE_DAUER);
            for (int i = 0; i < flecken.Length; i++) if (flecken[i].ort.x < rand) flecken[i].zeit = 0;
            return;
        }
        // Eine Hand muss frei sein: geradeaus oder in der Luft, nicht in der Kurve und nicht beim Bremsen
        bool frei = b.sturz <= 0 && Mathf.Abs(b.lenk) < .15f && b.brems < .1f && b.wackeln <= 0;
        ruhig = da >= FOLIE_AB && frei ? ruhig + dt : 0;
        if (ruhig < .5f) return;
        ruhig = 0;
        folie = FOLIE_DAUER;
        Folien++;
    }
    static Texture2D rahmen;
    /// Innerhalb dieser Grenzen ist das Rahmenbild ganz durchsichtig (Anteile des Bildes: Rand links und rechts, oben, unten). Gezeichnet werden nur die vier Streifen außen herum, ein Fünftel der Fläche
    const float RAND_SEITE = .054f, RAND_OBEN = .054f, RAND_UNTEN = .056f;
    /// Dunkler, weicher Schaumstoff: runde Ecken, oben kaum zu sehen, unten nur eine Leiste von gut einem Hundertstel der Höhe mit der Kerbe für die Nase. Mehr verdeckt Arme und Lenker
    static Texture2D Rahmen()
    {
        const int B = 384, H = 216;
        var farben = new Color32[B * H];
        for (int j = 0; j < H; j++)
            for (int i = 0; i < B; i++)
            {
                float x = Mathf.Abs((i + .5f) / B * 2 - 1), y = (j + .5f) / H * 2 - 1; // y = −1 unten
                float rund = Mathf.Pow(Mathf.Pow(x / 1.03f, 8) + Mathf.Pow(Mathf.Abs(y) / 1.03f, 8), .125f);
                float ecke = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.945f, 1.07f, rund));
                float unten = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.955f, -.995f, y - .025f * Mathf.Exp(-x * x / .02f)));
                float korn = .97f + .03f * Mathf.PerlinNoise(i * .9f, j * .9f);
                farben[j * B + i] = new Color32(9, 9, 10, (byte)(255 * .9f * korn * (1 - (1 - ecke) * (1 - unten))));
            }
        var t = new Texture2D(B, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        t.SetPixels32(farben);
        t.Apply(false, true);
        return t;
    }
    void OnGUI()
    {
        if (!ego || visier <= 0 || !tropfen || Event.current.type != EventType.Repaint) return;
        GUI.depth = 10;
        var alt = GUI.color;
        // Rahmen der Brille, hinter der Anzeige: gibt dem Blick Halt
        if (Einstellungen.Brille.An)
        {
            if (!rahmen) rahmen = Rahmen();
            GUI.color = new Color(1, 1, 1, Mathf.Clamp01(visier / .3f));
            float b = Screen.width, h = Screen.height, seite = Mathf.Ceil(b * RAND_SEITE), oben = Mathf.Ceil(h * RAND_OBEN), unten = Mathf.Ceil(h * RAND_UNTEN);
            void Streifen(float x, float y, float breit, float hoch) => GUI.DrawTextureWithTexCoords(new Rect(x, y, breit, hoch), rahmen, new Rect(x / b, 1 - (y + hoch) / h, breit / b, hoch / h));
            Streifen(0, 0, b, oben);
            Streifen(0, h - unten, b, unten);
            Streifen(0, oben, seite, h - oben - unten);
            Streifen(b - seite, oben, seite, h - oben - unten);
        }
        foreach (var f in flecken)
        {
            if (f.zeit <= 0) continue;
            float g = f.groesse * Screen.height;
            GUI.color = new Color(1, 1, 1, Mathf.Clamp01(f.zeit / 1.5f) * visier * .8f);
            GUI.DrawTextureWithTexCoords(new Rect(f.ort.x * Screen.width - g / 2, f.ort.y * Screen.height - g / 2, g, g), tropfen, new Rect(f.bild * .25f, 0, .25f, 1));
        }
        if (folie > 0)
        {
            // Heller, schmaler Streifen: die Kante der Folie im Licht
            float rand = (1.1f - 1.2f * Mathf.Clamp01(folie / FOLIE_DAUER)) * Screen.width, breit = Screen.width * .05f;
            for (int i = 0; i < 5; i++)
            {
                GUI.color = new Color(1, 1, 1, .035f * (5 - i) * visier);
                GUI.DrawTexture(new Rect(rand - breit * (i + 1) / 5, 0, breit / 5, Screen.height), Texture2D.whiteTexture);
            }
        }
        GUI.color = alt;
    }
}
