using UnityEngine;
using R = UnityEngine.Random;

/// Staub und Dreck: Fahne hinter dem Hinterrad, Erdbrocken, Landung, Sturz, Schwebstaub im Gegenlicht, Spritzer auf der Brille.
/// Gebaut von Editor/MotocrossDreck.cs. Motocross.cs ruft jedes Bild Zeige auf, dazu Aufprall und Sturz.
public class Dreck : MonoBehaviour
{
    public const int STAUB = 340, BROCKEN = 320, SCHWEB = 90; // Obergrenzen: mehr lebt nie gleichzeitig
    const float HINTEN = .74f, WEIT = 11, HOCH = 3.2f; // Achse hinter der Mitte, halbe Kantenlänge des Kastens mit Schwebstaub
    public ParticleSystem staub, brocken, schweb; public Texture2D tropfen; public Camera kamera;
    /// ego = Sicht aus dem Helm. visier 0 … 1 = wie stark Dreck auf der Brille zu sehen ist, 0 = aus
    [System.NonSerialized] public bool ego; public float visier = .6f, menge = 1;
    Fahrwerk b; Vector3 letzter, wind = new(.35f, 0, .22f); bool da; float restStaub, restBrocken, restDunst, erde;
    readonly ParticleSystem.Particle[] teile = new ParticleSystem.Particle[BROCKEN], punkte = new ParticleSystem.Particle[SCHWEB]; int punktZahl;
    struct Fleck { public Vector2 ort; public float groesse, zeit; public int bild; } readonly Fleck[] flecken = new Fleck[8]; int naechster;

    Vector3 Vorn => new(Mathf.Sin(b.yaw), 0, Mathf.Cos(b.yaw)); Vector3 Rechts => new(Mathf.Cos(b.yaw), 0, -Mathf.Sin(b.yaw));
    /// Wie viel lose Erde liegt hier: 1 auf der Bahn, fast 0 im Gras
    static float Untergrund(Strecke T, float x, float z) => Mathf.Lerp(.05f, 1, Mathf.Clamp01(T.erde[T.Zelle(x, z)] * 1.4f - .2f));

    /// 0 = Rad rollt sauber, 1 = Heck bricht aus. Im Fahrtest rutscht das Rad in Kurven 0,05 bis 0,13 rad
    static float Rutscht(float schlupf) => Mathf.Clamp01((schlupf - .03f) / .15f);
    /// Staubwolken je Sekunde: Fahrtwind wirbelt auf, ein rutschendes oder durchdrehendes Rad viel mehr
    public static float StaubRate(float tempo, float gas, float brems, float schlupf) { float v = Mathf.Abs(tempo); return Mathf.Clamp01((v - 1.5f) / 5) * (Mathf.Min(v, 30) * 1.5f + Rutscht(schlupf) * 45 + gas * 20 * Mathf.Clamp01(1.2f - v / 25) + brems * 12); }
    /// Erdbrocken je Sekunde: nur wenn das Hinterrad gräbt
    public static float BrockenRate(float tempo, float gas, float schlupf) { float v = Mathf.Abs(tempo); return Mathf.Clamp01((v - 1) / 3) * (gas * gas * 55 * Mathf.Clamp01(1.25f - v / 40) + Rutscht(schlupf) * 95 * (.35f + .65f * gas)); }

    public void Zeige(Fahrwerk f, float dt)
    {
        b = f; if (!staub || dt <= 0) return; var T = b.T; var ort = new Vector3(b.x, b.y, b.z) - Vorn * HINTEN; ort.y = T.Sicht(ort.x, ort.z) + .06f;
        if (!da || (ort - letzter).sqrMagnitude > 16) letzter = ort; da = true; erde = Untergrund(T, ort.x, ort.z); // nach dem Zurücksetzen keine Spur quer über die Karte
        if (b.sturz > 0) { if (b.y < T.Sicht(b.x, b.z) + .5f) Fahne(ort, new Vector2(b.vx, b.vz).magnitude * 3, .8f, dt); }
        else if (b.boden) { Fahne(ort, StaubRate(b.tempo, b.gas, b.brems, b.schlupf), Mathf.Clamp01(.45f + Mathf.Abs(b.tempo) / 60 + Rutscht(b.schlupf) * .3f), dt); Graben(ort, dt); }
        Dunst(dt); Abprallen(dt); Schweben(); letzter = ort; Verlaufen(dt);
    }

    void Fahne(Vector3 ort, float rate, float dichte, float dt)
    {
        var fahrt = new Vector3(b.vx, 0, b.vz); for (restStaub += rate * erde * menge * dt; restStaub >= 1; restStaub--)
        {   // Der Sog des Motorrads nimmt den Staub ein Stück mit, danach steht er in der Luft
            var v = fahrt * R.Range(.30f, .62f) - Vorn * b.gas * 1.5f + Rechts * R.Range(-.9f, .9f) + Vector3.up * R.Range(.5f, 1.5f);
            Wolke(Vector3.Lerp(letzter, ort, R.value) + Rechts * R.Range(-.12f, .12f), v, R.Range(1f, 1.9f), R.Range(1.9f, 3.8f), dichte * R.Range(.7f, 1));
        }
    }
    void Wolke(Vector3 ort, Vector3 v, float groesse, float dauer, float dichte) => staub.Emit(new ParticleSystem.EmitParams { position = ort, velocity = v + wind, startSize = groesse, startLifetime = dauer, startColor = new Color(1, 1, 1, dichte) }, 1);

    void Graben(Vector3 ort, float dt)
    {
        for (restBrocken += BrockenRate(b.tempo, b.gas, b.schlupf) * erde * menge * dt; restBrocken >= 1; restBrocken--)
            Brocken(Vector3.Lerp(letzter, ort, R.value), new Vector3(b.vx, 0, b.vz) * .25f - Vorn * R.Range(2f, 9f) * (.35f + .65f * b.gas) + Rechts * R.Range(-1.4f, 1.4f) + Vector3.up * R.Range(1.4f, 5.2f));
    }
    /// Viele Krümel, wenige große Klumpen
    void Brocken(Vector3 ort, Vector3 v) { float g = R.value; brocken.Emit(new ParticleSystem.EmitParams { position = ort, velocity = v, startSize = .014f + .075f * g * g * g, startLifetime = R.Range(1.4f, 2.4f), rotation3D = new(R.Range(0, 360f), R.Range(0, 360f), 0), angularVelocity3D = new(R.Range(-500, 500f), R.Range(-500, 500f), R.Range(-500, 500f)) }, 1); }

    /// Landung: flacher Ring nach außen und Spritzer, beides nach Härte (Aufprall in m/s, ab 1,5 sichtbar, ab 13 voll)
    public void Aufprall(float staerke)
    {
        if (b == null || !staub) return; float k = Mathf.Clamp01((staerke - 1.5f) / 11.5f), e = Untergrund(b.T, b.x, b.z) * menge; if (k <= 0) return; Stoss((int)((7 + 32 * k) * e), 1.6f + 4.2f * k, .35f + .6f * k); Spritzen((int)((4 + 52 * k) * e), 1.5f + 3 * k); if (ego && k > .35f) Fleckig(1 + (int)(k * 2.5f));
    }
    public void Sturz() { if (b == null || !staub) return; float e = Untergrund(b.T, b.x, b.z) * menge; Stoss((int)(34 * e), 3.4f, .95f); Spritzen((int)(60 * e), 3.5f); if (ego) Fleckig(5); }
    void Stoss(int n, float tempo, float dichte)
    {
        for (int i = 0; i < n; i++)
        {
            float w = (i + R.value) / n * Mathf.PI * 2; var r = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)); var o = new Vector3(b.x, 0, b.z) + Vorn * R.Range(-.8f, .8f) + r * .25f; o.y = b.T.Sicht(o.x, o.z) + .1f;
            Wolke(o, new Vector3(b.vx, 0, b.vz) * R.Range(.55f, 1f) + r * tempo * R.Range(.6f, 1.2f) + Vector3.up * R.Range(.2f, .7f) * (1 + tempo * .15f), R.Range(1f, 1.9f), R.Range(1.6f, 3.4f), dichte * R.Range(.7f, 1));
        }
    }
    void Spritzen(int n, float hoch) { for (int i = 0; i < n; i++) { var r = R.insideUnitSphere; var o = new Vector3(b.x, 0, b.z) + Vorn * (i % 2 == 0 ? -HINTEN : HINTEN); o.y = b.T.Sicht(o.x, o.z) + .05f; Brocken(o, new Vector3(b.vx, 0, b.vz) * R.Range(.5f, .95f) + new Vector3(r.x, 0, r.z) * 3.5f + Vector3.up * R.Range(.4f, 1) * hoch); } }

    /// Alter Staub, der weiter vorn noch über der Bahn hängt: Darin sieht man das Gegenlicht auch, wenn die eigene Fahne hinter einem liegt
    void Dunst(float dt)
    {
        for (restDunst += Mathf.Clamp01(Mathf.Abs(b.tempo) / 20) * 1.8f * menge * dt; restDunst >= 1; restDunst--) { var o = b.T.Ort(b.T.Vor(b.s, R.Range(35f, 75f)), R.Range(-7f, 7f), out _); o.y = b.T.Sicht(o.x, o.z) + R.Range(.3f, 1.1f); Wolke(o, Vector3.up * .1f, R.Range(2f, 3f), R.Range(5f, 7f), R.Range(.07f, .16f)); }
    }

    /// Brocken fallen auf das echte Gelände, prallen einmal ab und bleiben dann liegen (die Szene hat keine Kollisionskörper)
    void Abprallen(float dt)
    {
        int n = brocken.GetParticles(teile); if (n == 0) return; for (int i = 0; i < n; i++)
        {
            var o = teile[i].position; float h = b.T.Sicht(o.x, o.z) + teile[i].startSize * .3f; if (o.y > h) continue; var v = teile[i].velocity; bool prallt = v.y < -1.6f; o.y = h; teile[i].position = o;
            teile[i].velocity = prallt ? new Vector3(v.x * .5f, Mathf.Min(-v.y * .3f, 1.5f), v.z * .5f) : default; teile[i].angularVelocity3D = prallt ? teile[i].angularVelocity3D * .5f : default;
        }
        brocken.SetParticles(teile, n);
    }

    /// Schwebstaub: feste Zahl feiner Punkte in einem Kasten vor der Kamera. Wer hinten herausfällt, kommt vorn wieder herein, am Rand sind sie unsichtbar
    void Schweben()
    {
        if (!schweb || !kamera) return; var k = kamera.transform; var m = k.position + k.forward * WEIT * .7f; float t = Time.time;
        if (punktZahl == 0) { for (int i = 0; i < SCHWEB; i++) punkte[i] = new ParticleSystem.Particle { position = m + new Vector3(R.Range(-WEIT, WEIT), R.Range(-HOCH, HOCH), R.Range(-WEIT, WEIT)), startSize = R.Range(.012f, .034f), startLifetime = 1e4f, remainingLifetime = 1e4f, randomSeed = (uint)i + 1 }; punktZahl = SCHWEB; }
        for (int i = 0; i < SCHWEB; i++)
        {
            var d = punkte[i].position + new Vector3(wind.x + Mathf.Sin(t * .7f + i) * .25f, Mathf.Sin(t * .5f + i * 2.4f) * .15f, wind.z + Mathf.Cos(t * .6f + i) * .25f) * Mathf.Min(Time.deltaTime, .1f) - m;
            d.x -= Mathf.Round(d.x / (2 * WEIT)) * 2 * WEIT; d.y -= Mathf.Round(d.y / (2 * HOCH)) * 2 * HOCH; d.z -= Mathf.Round(d.z / (2 * WEIT)) * 2 * WEIT; punkte[i].position = m + d;
            float rand = Mathf.Max(Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z)) / WEIT, Mathf.Abs(d.y) / HOCH); punkte[i].startColor = new Color(1, 1, 1, Mathf.Clamp01((1 - rand) * 3) * menge);
        }
        schweb.SetParticles(punkte, SCHWEB);
    }

    // ---------- Dreck auf der Brille: wenige unscharfe Flecken am Bildrand, die nach ein paar Sekunden verschwinden ----------
    void Fleckig(int n) { for (; n > 0; n--) { float w = R.Range(0, Mathf.PI * 2), r = R.Range(.30f, .47f); flecken[naechster++ % flecken.Length] = new Fleck { ort = new(.5f + Mathf.Cos(w) * r, .5f + Mathf.Sin(w) * r), groesse = R.Range(.05f, .13f), zeit = R.Range(2.5f, 4.5f), bild = R.Range(0, 4) }; } }
    void Verlaufen(float dt) { for (int i = 0; i < flecken.Length; i++) if (flecken[i].zeit > 0) { flecken[i].zeit -= dt; flecken[i].ort.y += dt * .004f; } }
    void OnGUI()
    {
        if (!ego || visier <= 0 || !tropfen || Event.current.type != EventType.Repaint) return; GUI.depth = 10; var alt = GUI.color;
        foreach (var f in flecken) if (f.zeit > 0) { float g = f.groesse * Screen.height; GUI.color = new Color(1, 1, 1, Mathf.Clamp01(f.zeit / 1.5f) * visier * .8f); GUI.DrawTextureWithTexCoords(new Rect(f.ort.x * Screen.width - g / 2, f.ort.y * Screen.height - g / 2, g, g), tropfen, new Rect(f.bild * .25f, 0, .25f, 1)); }
        GUI.color = alt;
    }
}
