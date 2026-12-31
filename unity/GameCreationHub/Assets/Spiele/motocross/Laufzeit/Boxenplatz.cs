using System;
using UnityEngine;

namespace Mx
{
    /// Boden unter dem Bike in der Werkstatt: Gummimatte wie in der Boxengasse, ringsum ein Fleck festgetretene Erde, darüber wächst kein Gras.
    /// Beides schmiegt sich beim Öffnen an den Boden der Strecke. Beim Fahren ist das Objekt aus und kostet nichts. Gebaut von Editor/MotocrossBoxenplatz.cs
    public class Boxenplatz : MonoBehaviour
    {
        // ---- Zum Nachstellen in Unity (Meter) ----
        /// Halbe Breite und Länge der Matte · halbe Breite und Länge der Standfläche, die ganz eben ist (Räder und Montageständer) · Dicke
        public const float BREIT = .65f, LANG = 1.36f, EBEN_X = .32f, EBEN_Z = 1.10f, DICK = .014f;
        /// Erdfleck: halbe Breite und Länge, Höhe über dem Boden, so weit läuft der Rand in den Boden hinein, Weite des Netzes
        const float ERDE_X = 2.7f, ERDE_Z = 3.1f, HOCH = .022f, TIEF = .07f, ZELLE = .08f;
        /// Bis hier wächst gar kein Gras, ab dort wieder alles
        const float GRAS_WEG = 2.25f, GRAS_DA = 3.3f;

        public MeshFilter matte, erde;
        static readonly int ID_FREI = Shader.PropertyToID("_MxGrasFrei");
        Mesh netzMatte, netzErde;

        /// Legt alles unter das Bike und hebt es an, bis nirgends Boden durch die Matte kommt. mitErde = nur auf der Wiese nötig, im Park steht es schon auf Erde
        public Lage Lege(Lage l, Func<float, float, float> boden, bool mitErde)
        {
            l.ort.y += Hub(l, boden, mitErde);
            transform.SetPositionAndRotation(l.ort, Quaternion.Euler(0, l.yaw * Mathf.Rad2Deg, 0));
            float sin = Mathf.Sin(l.yaw), cos = Mathf.Cos(l.yaw);
            float Unten(float x, float z) => boden(l.ort.x + cos * x + sin * z, l.ort.z - sin * x + cos * z) - l.ort.y;
            matte.sharedMesh = netzMatte = Matte(netzMatte, l, Unten, mitErde ? HOCH : 0);
            erde.gameObject.SetActive(mitErde);
            if (mitErde) erde.sharedMesh = netzErde = Erde(netzErde, Unten);
            gameObject.SetActive(true);
            Shader.SetGlobalVector(ID_FREI, new(l.ort.x, l.ort.z, GRAS_WEG, GRAS_DA));
            Stil.Schalter.Melde(gameObject);
            return l;
        }
        public void Weg() => gameObject.SetActive(false);
        void OnDisable() => Shader.SetGlobalVector(ID_FREI, default);
        void OnDestroy()
        {
            Destroy(netzMatte);
            Destroy(netzErde);
        }

        static float Hub(Lage l, Func<float, float, float> boden, bool mitErde) =>
            Stellplatz.Hub(l.ort, l.yaw, l.neig, l.kipp, EBEN_X, EBEN_Z, boden) + DICK + (mitErde ? HOCH : 0);

        /// Unter dem Bike eben, zum Rand hin liegt sie auf dem Boden auf
        static Mesh Matte(Mesh m, Lage l, Func<float, float, float> unten, float erde)
        {
            const int NX = 14, NZ = 28;
            float tx = Mathf.Tan(l.kipp), tz = Mathf.Tan(l.neig);
            var v = new Vector3[(NX + 3) * (NZ + 3)];
            var u = new Vector2[v.Length];
            for (int j = 0; j < NZ + 3; j++)
                for (int i = 0; i < NX + 3; i++)
                {
                    // Die äußerste Reihe ist die Kante: gleich daneben, aber im Boden
                    float x = BREIT * (2f * Mathf.Clamp(i - 1, 0, NX) / NX - 1), z = LANG * (2f * Mathf.Clamp(j - 1, 0, NZ) / NZ - 1);
                    bool kante = i == 0 || j == 0 || i == NX + 2 || j == NZ + 2;
                    float weit = Mathf.Max(Mathf.InverseLerp(EBEN_X, BREIT, Mathf.Abs(x)), Mathf.InverseLerp(EBEN_Z, LANG, Mathf.Abs(z)));
                    float auf = unten(x, z) + erde + DICK, eben = x * tx + z * tz;
                    float y = weit <= 0 ? eben : Mathf.Max(auf, Mathf.Lerp(eben, auf, Mathf.SmoothStep(0, 1, weit)));
                    int k = j * (NX + 3) + i;
                    // Schräge von 3 mm, sonst teilt sich die Kante alle Normalen mit der Fläche genau senkrecht darüber
                    v[k] = kante ? new(x + (i == 0 ? -.003f : i == NX + 2 ? .003f : 0), y - DICK - .03f, z + (j == 0 ? -.003f : j == NZ + 2 ? .003f : 0)) : new(x, y, z);
                    u[k] = new(.5f + z / (2 * LANG), .5f - x / (2 * BREIT)); // die Schrift liest man von rechts neben dem Bike
                }
            return Fertig(m, "Boxenmatte", v, u, NX + 2, NZ + 2, _ => true);
        }
        /// Der Rand taucht unregelmäßig unter den Boden, so entsteht ein ausgefranster Umriss ohne Naht
        static Mesh Erde(Mesh m, Func<float, float, float> unten)
        {
            int nx = Mathf.CeilToInt(2 * 1.15f * ERDE_X / ZELLE), nz = Mathf.CeilToInt(2 * 1.15f * ERDE_Z / ZELLE);
            var v = new Vector3[(nx + 1) * (nz + 1)];
            var u = new Vector2[v.Length];
            var rand = new float[v.Length];
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = (i - nx / 2f) * ZELLE, z = (j - nz / 2f) * ZELLE;
                    int k = j * (nx + 1) + i;
                    float R(float f, float s) => Mathf.PerlinNoise(x * f + s, z * f + s * 1.7f) - .5f;
                    float r = rand[k] = Mathf.Sqrt(x * x / (ERDE_X * ERDE_X) + z * z / (ERDE_Z * ERDE_Z)) + .30f * R(.9f, 11.3f) + .20f * R(3.1f, 5.7f) + .12f * R(8.3f, 23.9f);
                    // Außerhalb der Matte ist die Erde etwas uneben, darunter glatt
                    float frei = Mathf.Clamp01(Mathf.Max(Mathf.Abs(x) - BREIT, Mathf.Abs(z) - LANG) * 4);
                    v[k] = new(x, unten(x, z) + HOCH - .003f + .016f * frei * R(5.3f, 41.1f) - TIEF * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.72f, 1, r)), z);
                    u[k] = new(x, z);
                }
            return Fertig(m, "Boxenerde", v, u, nx, nz, k => rand[k] < 1.05f);
        }
        static Mesh Fertig(Mesh m, string name, Vector3[] v, Vector2[] u, int nx, int nz, Func<int, bool> da)
        {
            var d = new System.Collections.Generic.List<int>();
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + nx + 1;
                    if (!da(a) && !da(a + 1) && !da(b) && !da(b + 1)) continue;
                    d.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            if (m) m.Clear();
            else m = new Mesh { name = name };
            m.vertices = v;
            m.uv = u;
            m.triangles = d.ToArray();
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }
    }
}
