using UnityEngine;

namespace Nachtflut
{
    /// Licht, das lebt: Feuer flackert, alte Lampen setzen aus, das Mastlicht blinkt. Glas leuchtet im selben Takt mit.
    [RequireComponent(typeof(Light))]
    public class Flackern : MonoBehaviour
    {
        public enum Art { Feuer, Lampe, Blinken }
        public Art art;
        /// Ausgeschaltet bleibt es dunkel (Strom weg)
        public bool an = true;
        public Renderer glas;
        /// Farbe mal Leuchtdichte (nits) des Glases bei voller Helligkeit
        public Color glut;
        Light licht;
        MaterialPropertyBlock block;
        float voll, eigen, aussetzer;
        static readonly int LEUCHTEN = Shader.PropertyToID("_EmissiveColor");

        void Awake()
        {
            licht = GetComponent<Light>();
            voll = licht.intensity;
            eigen = Random.value * 100;
        }
        void Update()
        {
            float t = Time.time + eigen, k;
            switch (art)
            {
                case Art.Feuer: k = .72f + .34f * Mathf.PerlinNoise(t * 5.5f, .5f) + .14f * Mathf.PerlinNoise(t * 17, 9.5f) - .10f; break;
                case Art.Blinken:
                    float p = Mathf.Repeat(Time.time, 2.4f);
                    k = p < .9f ? InselForm.Weich(0, .12f, p) * InselForm.Weich(.9f, .55f, p) : 0;
                    break;
                default:
                    if ((aussetzer -= Time.deltaTime) < -.35f) aussetzer = 4 + Random.value * 14;
                    k = aussetzer < 0 ? (Mathf.PerlinNoise(t * 24, 3) > .5f ? 1 : .12f) : .96f + .04f * Mathf.PerlinNoise(t * 3, 1);
                    break;
            }
            if (!an) k = 0;
            licht.intensity = voll * k;
            if (!glas) return;
            block ??= new MaterialPropertyBlock();
            block.SetColor(LEUCHTEN, glut * k);
            glas.SetPropertyBlock(block);
        }
    }
}
