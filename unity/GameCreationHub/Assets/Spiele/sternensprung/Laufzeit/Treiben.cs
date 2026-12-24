using UnityEngine;

namespace Sternensprung
{
    /// Lässt Kulisse leben: sanft auf und ab schweben, langsam drehen, mit dem Wind ziehen
    public class Treiben : MonoBehaviour
    {
        public float hub, dauer = 6, dreh;
        public Vector3 wind;
        /// Nach dieser Strecke beginnt der Zug von vorn (0 = nie)
        public float strecke;
        Vector3 ort;
        float zeit;
        bool da;

        void OnEnable()
        {
            if (!da) { ort = transform.localPosition; zeit = Mathf.Repeat(ort.x * .37f + ort.z * .19f, dauer); }
            da = true;
        }

        void Update()
        {
            zeit += Time.deltaTime;
            var zug = wind * zeit;
            if (strecke > 0 && wind.sqrMagnitude > 0) zug = wind.normalized * (Mathf.Repeat(zug.magnitude + strecke / 2, strecke) - strecke / 2);
            transform.localPosition = ort + zug + Vector3.up * (hub * Mathf.Sin(zeit / dauer * Mathf.PI * 2));
            if (dreh != 0) transform.Rotate(0, dreh * Time.deltaTime, 0, Space.World);
        }
    }
}
