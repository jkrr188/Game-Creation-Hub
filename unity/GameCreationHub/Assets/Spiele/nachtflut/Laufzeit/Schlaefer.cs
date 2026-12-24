using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Nachtflut
{
    /// Wo Infizierte schon vor der ersten Welle stehen und nichts ahnen: hinter den Schuppen, abgewandt vom Mast.
    /// Wer leise kommt und die Lampe ausmacht, kann an ihnen vorbei
    public static class Schlaefer
    {
        public static List<Vector3> Plaetze(JObject insel, int zahl)
        {
            var l = new List<Vector3>();
            var s = (JArray)insel["schuppen"];
            for (int i = 0; i < zahl; i++)
            {
                var o = s[i % s.Count]["ort"];
                float w = (float)s[i % s.Count]["yaw"] * Mathf.Deg2Rad, seite = i < s.Count ? 1 : -1;
                // 4,5 m hinter der Rückwand, etwas zur Seite
                float lx = seite * 3.4f, lz = -4.5f;
                l.Add(new Vector3((float)o[0] + lx * Mathf.Cos(w) + lz * Mathf.Sin(w), 0, (float)o[2] - lx * Mathf.Sin(w) + lz * Mathf.Cos(w)));
            }
            return l;
        }
    }
}
