using UnityEngine;

namespace Nachtflut
{
    /// Meer um die Insel: ein Netz, dessen Ecken auf vier Wellen reiten, dazu zwei Wellenbilder, die gegeneinander wandern, und die Schaumkante
    /// am Strand. Eigene Lösung statt HDRP Water: läuft mit HDRP/Lit (Spiegelung, Nebel, Licht der Lampen) und ohne Umbau der Pipeline.
    public class Meer : MonoBehaviour
    {
        public MeshFilter flaeche;
        public MeshRenderer schaum;
        /// 1 = ruhige Nacht, 1,6 = Sturm
        public float seegang = 1;

        // Richtung x, z · Wellenlänge · Höhe · Tempo
        static readonly float[,] WELLEN = { { .35f, .94f, 13, .085f, 1.9f }, { -.30f, .95f, 7.5f, .050f, 1.5f }, { .82f, .57f, 4.6f, .028f, 1.2f }, { -.75f, .66f, 2.9f, .016f, 1.0f } };
        Mesh netz;
        Vector3[] ruhe, ort, normale;
        float[] ruhig;
        Material stoff, kante;
        float offen;
        static readonly int BILD = Shader.PropertyToID("_BaseColorMap"), FEIN = Shader.PropertyToID("_DetailMap");

        void Start()
        {
            netz = Instantiate(flaeche.sharedMesh);
            netz.MarkDynamic();
            flaeche.mesh = netz;
            ruhe = netz.vertices;
            ort = netz.vertices;
            normale = netz.normals;
            ruhig = new float[ruhe.Length];
            for (int i = 0; i < ruhe.Length; i++)
            {   // zum fernen Rand und am Ufer flacher, dort bricht die Schaumkante
                float r = Mathf.Sqrt(ruhe[i].x * ruhe[i].x + ruhe[i].z * ruhe[i].z), tief = InselForm.MEER - InselForm.Hoehe(ruhe[i].x, ruhe[i].z);
                ruhig[i] = InselForm.Weich(118, 80, r) * Mathf.Lerp(.25f, 1, InselForm.Weich(0, 2.2f, tief));
            }
            stoff = flaeche.GetComponent<MeshRenderer>().material;
            if (schaum) kante = schaum.material;
        }
        void OnDestroy() { if (netz) Destroy(netz); }

        void Update()
        {
            float t = Time.time;
            stoff.SetTextureOffset(BILD, new Vector2(t * .021f, t * .034f));
            stoff.SetTextureOffset(FEIN, new Vector2(-t * .052f, t * .041f));
            if (kante)
            {   // läuft auf und zieht sich zurück; auflaufen geht schneller
                float w = t * .62f, zug = Mathf.Sin(w + .45f * Mathf.Sin(w));
                kante.SetTextureOffset(BILD, new Vector2(Mathf.Sin(t * .05f) * .1f, -.13f * zug));
                kante.SetColor("_BaseColor", new Color(1, 1, 1, .55f + .35f * zug));
            }
            if ((offen += Time.deltaTime) < 1 / 40f) return;
            offen = 0;
            for (int i = 0; i < ruhe.Length; i++)
            {
                float x = ruhe[i].x, z = ruhe[i].z, y = 0, dx = 0, dz = 0;
                for (int k = 0; k < 4; k++)
                {
                    float q = 6.2831853f / WELLEN[k, 2], a = WELLEN[k, 3] * seegang * ruhig[i], p = q * (WELLEN[k, 0] * x + WELLEN[k, 1] * z) + WELLEN[k, 4] * t, c = a * q * Mathf.Cos(p);
                    y += a * Mathf.Sin(p);
                    dx += c * WELLEN[k, 0];
                    dz += c * WELLEN[k, 1];
                }
                ort[i].y = ruhe[i].y + y;
                normale[i] = new Vector3(-dx, 1, -dz).normalized;
            }
            netz.SetVertices(ort);
            netz.SetNormals(normale);
        }
    }
}
