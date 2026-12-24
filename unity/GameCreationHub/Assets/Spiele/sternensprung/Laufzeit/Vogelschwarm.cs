using UnityEngine;

namespace Sternensprung
{
    /// Kleine Vögel ziehen weite Bögen um die Inseln: gleiten, schlagen ab und zu mit den Flügeln, legen sich in die Kurve
    public class Vogelschwarm : MonoBehaviour
    {
        public Transform[] voegel = new Transform[0];
        /// Kinder 0 und 1 jedes Vogels sind die Flügel links und rechts
        public float radius = 60, tempo = 7;
        float zeit;

        void Update()
        {
            zeit += Time.deltaTime;
            for (int i = 0; i < voegel.Length; i++) Setze(voegel[i], i, zeit);
        }

        public void Setze(Transform v, int i, float t)
        {
            float w = t * tempo / radius + i * .035f * (i % 2 == 0 ? 1 : -1.4f), r = radius + (i * 37 % 11 - 5) * 1.3f;
            var p = Bahn(w, r, i, t);
            var d = Bahn(w + .02f, r, i, t + .02f * radius / tempo) - p;
            v.localPosition = p;
            v.localRotation = Quaternion.LookRotation(d, Vector3.up) * Quaternion.Euler(0, 0, 17 + 7 * Mathf.Sin(t * .7f + i));
            // Schlagen in Schüben, sonst Gleiten mit leicht gehobenen Flügeln
            float schub = Mathf.Clamp01(Mathf.Sin(t * .55f + i * 1.9f) * 2.4f + .5f), schlag = Mathf.Sin(t * 11 + i * 2.1f) * 34 * schub + 9;
            if (v.childCount < 2) return;
            v.GetChild(0).localRotation = Quaternion.Euler(0, 0, -schlag);
            v.GetChild(1).localRotation = Quaternion.Euler(0, 0, schlag);
        }
        static Vector3 Bahn(float w, float r, int i, float t) =>
            new(Mathf.Sin(w) * r, Mathf.Sin(w * 2 + i) * 2.2f + i % 5 * .8f + .5f * Mathf.Sin(t * .9f + i * 3), Mathf.Cos(w) * r * 1.35f);
    }
}
