using UnityEngine;
using R = UnityEngine.Random;

namespace Falllinie
{
    /// Staub, Erde und Laub: Fahne hinter dem Hinterrad, Krümel beim Bremsen, aufgewirbelte Blätter, Landung, dazu Blätter, die im Wald herabsegeln.
    /// Gebaut von Editor/FalllinieBild.Wirbel. Das Spiel ruft jedes Bild Zeige auf
    public class Wirbel : MonoBehaviour
    {
        public const int STAUB = 160, KRUEMEL = 160, LAUB = 130;
        public ParticleSystem staub, kruemel, laub;
        public Camera kamera;
        /// Regler: 0 = aus, 1 = normal
        public float menge = 1;
        Vector3 letzter, ortAlt, wind = new(.25f, 0, .15f);
        bool da, luftAlt, sturzAlt;
        float restStaub, restKruemel, restLaub, restFall, sinken;
        readonly ParticleSystem.Particle[] teile = new ParticleSystem.Particle[KRUEMEL];

        public void Zeige(Stand s, Strecke T, float dt)
        {
            if (!staub || dt <= 0) return;
            var vor = s.haltung * Vector3.forward;
            vor.y = 0;
            vor = vor.normalized;
            var rechts = new Vector3(vor.z, 0, -vor.x);
            var v = (s.ort - ortAlt) / dt;
            var ort = s.ort - vor * .62f;
            ort.y = T.Hoch(ort.x, ort.z) + .04f;
            if (!da || (ort - letzter).sqrMagnitude > 16) { letzter = ort; v = vor * s.tempo; }
            da = true;
            float tempo = Mathf.Abs(s.tempo), boden = Lose(T, ort);
            if (!s.luft && !s.sturz)
            {
                // Waldboden ist feucht: rollend kaum Staub, beim Bremsen und in Anliegern sichtbar
                float quer = Mathf.Abs(s.kipp) * tempo / 9;
                float rate = Mathf.Clamp01((tempo - 3) / 6) * (tempo * .55f + quer * 11 + s.bremse * 22) * boden;
                for (restStaub += rate * menge * dt; restStaub >= 1; restStaub--)
                    Wolke(Vector3.Lerp(letzter, ort, R.value), v * R.Range(.15f, .4f) + rechts * R.Range(-.6f, .6f) + Vector3.up * R.Range(.25f, .8f), R.Range(.45f, 1.05f), R.Range(1.1f, 2.2f), R.Range(.28f, .55f));
                for (restKruemel += Mathf.Clamp01(tempo / 5) * (s.bremse * 55 + quer * 16) * boden * menge * dt; restKruemel >= 1; restKruemel--)
                    Kruemel(ort, v * R.Range(.1f, .5f) - vor * R.Range(.2f, 1.5f) + rechts * R.Range(-1.3f, 1.3f) + Vector3.up * R.Range(.6f, 2.6f));
                for (restLaub += Mathf.Clamp01((tempo - 5) / 9) * 5 * menge * dt; restLaub >= 1; restLaub--)
                    Blatt(ort + rechts * R.Range(-.35f, .35f), v * R.Range(.2f, .55f) + rechts * R.Range(-1.2f, 1.2f) + Vector3.up * R.Range(.9f, 2.4f), R.Range(1.4f, 2.6f));
            }
            if (luftAlt && !s.luft || s.sturz && !sturzAlt) Aufprall(s, T, vor, rechts, v, s.sturz ? 1 : Mathf.Clamp01((-sinken - 1.5f) / 8));
            Fallen(T, dt);
            Abprallen(T);
            sinken = v.y;
            letzter = ort;
            ortAlt = s.ort;
            luftAlt = s.luft;
            sturzAlt = s.sturz;
        }

        /// 1 = lose Erde auf dem Weg, wenig auf Holz und im Wald
        static float Lose(Strecke T, Vector3 o)
        {
            if (!T.Lage(o.x, o.z, out float s, out float quer)) return .15f;
            if (T.Bei(s) is { art: "northshore" } t && s < t.Kante) return 0;
            return Mathf.Lerp(1, .3f, Mathf.Clamp01(Mathf.Abs(quer) - T.pts[T.Index(s)].breite / 2));
        }

        void Aufprall(Stand s, Strecke T, Vector3 vor, Vector3 rechts, Vector3 v, float k)
        {
            if (k <= 0) return;
            float b = Lose(T, s.ort) * menge;
            int n = (int)((5 + 16 * k) * b);
            for (int i = 0; i < n; i++)
            {
                float w = (i + R.value) / n * Mathf.PI * 2;
                var r = new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w));
                var o = s.ort + vor * R.Range(-.7f, .7f) + r * .2f;
                o.y = T.Hoch(o.x, o.z) + .06f;
                Wolke(o, v * R.Range(.4f, .8f) + r * (1 + 2.2f * k) + Vector3.up * R.Range(.2f, .6f), R.Range(.6f, 1.2f), R.Range(1.2f, 2.4f), .3f + .35f * k);
            }
            for (int i = 0; i < 26 * k * b; i++)
                Kruemel(s.ort + vor * (i % 2 == 0 ? -.62f : .64f) + Vector3.up * .05f, v * R.Range(.4f, .9f) + rechts * R.Range(-2f, 2f) + Vector3.up * R.Range(.5f, 1.4f) * (1.4f + 2 * k));
            for (int i = 0; i < 9 * k * menge; i++)
                Blatt(s.ort + Vector3.up * .1f, v * R.Range(.3f, .7f) + rechts * R.Range(-2f, 2f) + Vector3.up * R.Range(1f, 2.6f), R.Range(1.6f, 3));
        }

        void Wolke(Vector3 ort, Vector3 v, float groesse, float dauer, float dichte) => staub.Emit(new ParticleSystem.EmitParams
        {
            position = ort, velocity = v + wind, startSize = groesse, startLifetime = dauer, startColor = new Color(1, 1, 1, dichte),
        }, 1);

        void Kruemel(Vector3 ort, Vector3 v)
        {
            float g = R.value;
            kruemel.Emit(new ParticleSystem.EmitParams
            {
                position = ort, velocity = v, startSize = .008f + .034f * g * g * g, startLifetime = R.Range(1f, 1.8f),
                rotation3D = new Vector3(R.Range(0, 360f), R.Range(0, 360f), 0), angularVelocity3D = new Vector3(R.Range(-500, 500f), R.Range(-500, 500f), 0),
            }, 1);
        }

        void Blatt(Vector3 ort, Vector3 v, float dauer) => laub.Emit(new ParticleSystem.EmitParams
        {
            position = ort, velocity = v, startSize = R.Range(.035f, .070f), startLifetime = dauer, startColor = Color.white,
            rotation3D = new Vector3(R.Range(0, 360f), R.Range(0, 360f), R.Range(0, 360f)), angularVelocity3D = new Vector3(R.Range(-240, 240f), R.Range(-240, 240f), R.Range(-160, 160f)),
        }, 1);

        /// Einzelne Blätter und Nadeln segeln vor der Kamera herab
        void Fallen(Strecke T, float dt)
        {
            if (!kamera) return;
            var k = kamera.transform;
            for (restFall += 7 * menge * dt; restFall >= 1; restFall--)
            {
                var o = k.position + k.forward * R.Range(6, 22f) + k.right * R.Range(-9, 9f);
                o.y = T.Hoch(o.x, o.z) + R.Range(1.5f, 6);
                Blatt(o, new Vector3(R.Range(-.4f, .5f), -.4f, R.Range(-.4f, .4f)), R.Range(2.5f, 4.5f));
            }
        }

        /// Krümel bleiben auf dem Boden liegen (die Szene hat keine Kollisionskörper)
        void Abprallen(Strecke T)
        {
            int n = kruemel.GetParticles(teile);
            if (n == 0) return;
            for (int i = 0; i < n; i++)
            {
                var o = teile[i].position;
                float h = T.Hoch(o.x, o.z) + .01f;
                if (o.y > h) continue;
                var v = teile[i].velocity;
                bool prallt = v.y < -1.6f;
                o.y = h;
                teile[i].position = o;
                teile[i].velocity = prallt ? new Vector3(v.x * .5f, -v.y * .28f, v.z * .5f) : default;
                if (!prallt) teile[i].angularVelocity3D = default;
            }
            kruemel.SetParticles(teile, n);
        }
    }
}
