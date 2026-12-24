using UnityEngine;

namespace Derby
{
    /// Bewegt Kulisse hin und her: Kranausleger, pendelnde Last, Presse, Drehlampen
    public class Getriebe : MonoBehaviour
    {
        /// Drehung in Grad und Weg in Metern bei vollem Ausschlag
        public Vector3 dreht, faehrt;
        public float dauer = 20, versatz;
        /// 0 = schwingt weich, größer = verharrt an den Enden (Presse); rundum = dreht immer weiter
        public float halt;
        public bool rundum;
        Vector3 ort;
        Quaternion ruhe;

        void Awake() { ort = transform.localPosition; ruhe = transform.localRotation; }
        void Update()
        {
            float t = Time.time / dauer + versatz;
            float k = rundum ? t % 1 : Mathf.Sin(t * Mathf.PI * 2);
            if (halt > 0 && !rundum) k = Mathf.Clamp(k * (1 + halt), -1, 1);
            transform.localRotation = ruhe * Quaternion.Euler(dreht * k);
            transform.localPosition = ort + faehrt * k;
        }
    }
}
