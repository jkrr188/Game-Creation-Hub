using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Handschuh mit 25 Gelenken und Ärmel (Vorlage „Waffen/ArmL“, „Waffen/ArmR“ von WaffenBau)
    public class EgoArm : MonoBehaviour
    {
        [Serializable]
        public class Haltung
        {
            public string name;
            public Quaternion[] dreh;
        }

        public Transform hand,
            aermel,
            ellbogen;
        public Transform[] gelenke;
        public Haltung[] haltungen;
        readonly Dictionary<string, Quaternion[]> karte = new();
        Quaternion[] ist;
        Quaternion[] ziel,
            abzug;
        string name1;

        void Awake()
        {
            foreach (var h in haltungen)
                karte[h.name] = h.dreh;
            abzug = karte.TryGetValue("abzug", out var a) ? a : null;
            ist = new Quaternion[gelenke.Length];
            for (int i = 0; i < ist.Length; i++)
                ist[i] = gelenke[i].localRotation;
        }

        public void Stelle(EgoRechnung.Lage2 h, EgoRechnung.Lage2 a, Quaternion e)
        {
            hand.localPosition = h.ort;
            hand.localRotation = h.dreh;
            aermel.localPosition = a.ort;
            aermel.localRotation = a.dreh;
            ellbogen.localRotation = e;
        }

        /// zug 0…1 krümmt den Zeigefinger zum Abzug
        public void Greife(string haltung, float zug, float dt)
        {
            if (haltung != name1 && karte.TryGetValue(haltung, out var z))
            {
                name1 = haltung;
                ziel = z;
            }
            if (ziel == null)
                return;
            float k = dt > .2f ? 1 : 1 - Mathf.Exp(-dt * 16);
            for (int i = 1; i < gelenke.Length; i++)
            {
                bool finger = zug > 0 && abzug != null && i > 5 && i < 10;
                var q = finger ? Quaternion.Slerp(ziel[i], abzug[i], zug) : ziel[i];
                ist[i] = Quaternion.Slerp(ist[i], q, finger ? 1 : k);
                gelenke[i].localRotation = ist[i];
            }
        }
    }
}
