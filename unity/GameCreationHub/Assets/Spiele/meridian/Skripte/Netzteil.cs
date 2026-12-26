using System.Collections.Generic;
using UnityEngine;

namespace Spiele.Meridian
{
    /// <summary>Ein Netz, dessen Punkte als Länge, Breite und Höhe gespeichert sind. <see cref="Rechne"/> darf neben dem Hauptfaden laufen, <see cref="Lade"/> nicht.</summary>
    public sealed class Netzteil
    {
        public readonly Mesh netz;
        readonly float[] punkt, normale; // je drei Zahlen: Länge, Breite, Höhe und Osten, Norden, Oben
        readonly Vector3[] orte, normalen;
        readonly Vector4[] tangenten;

        /// <summary>dreiecke = je Teilnetz eine Liste, dasselbe Feld darf mehrfach vorkommen (Schleier der Nacht über dem Land).</summary>
        public Netzteil(string name, List<float> punkt, List<float> normale, List<Vector4> uv, bool mitTangenten, params int[][] dreiecke)
        {
            this.punkt = punkt.ToArray(); this.normale = normale.ToArray();
            int n = punkt.Count / 3;
            orte = new Vector3[n]; normalen = new Vector3[n]; tangenten = mitTangenten ? new Vector4[n] : null;
            netz = new Mesh { name = name, indexFormat = n > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            netz.MarkDynamic();
            Rechne(0f);
            netz.SetVertices(orte);
            netz.SetNormals(normalen);
            if (tangenten != null) netz.SetTangents(tangenten);
            netz.SetUVs(0, uv);
            netz.subMeshCount = dreiecke.Length;
            for (int i = 0; i < dreiecke.Length; i++) netz.SetTriangles(dreiecke[i], i);
            netz.RecalculateBounds();
        }

        public void Rechne(float t)
        {
            for (int i = 0, k = 0; i < orte.Length; i++, k += 3)
            {
                Gestalt.Ort(punkt[k], punkt[k + 1], punkt[k + 2], t, out orte[i], out Vector3 ost, out Vector3 nord, out Vector3 oben);
                normalen[i] = ost * normale[k] + nord * normale[k + 1] + oben * normale[k + 2];
                if (tangenten != null) tangenten[i] = new Vector4(ost.x, ost.y, ost.z, -1f);
            }
        }

        public void Lade()
        {
            netz.SetVertices(orte);
            netz.SetNormals(normalen);
            if (tangenten != null) netz.SetTangents(tangenten);
            netz.RecalculateBounds();
        }
    }
}
