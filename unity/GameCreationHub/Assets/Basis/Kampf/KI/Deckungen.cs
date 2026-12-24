using System.Collections.Generic;
using UnityEngine;

namespace Kampf
{
    /// Deckungspunkte der Szene, beim Szenenbau von NavBau gesammelt
    public class Deckungen : MonoBehaviour
    {
        public List<Deckungspunkt> punkte = new();

        void OnDrawGizmosSelected()
        {
            foreach (var p in punkte)
            {
                Gizmos.color = p.seite == 0 ? Color.green : p.Knien ? Color.yellow : Color.cyan;
                Gizmos.DrawSphere(p.ort + Vector3.up * .1f, .12f);
                Gizmos.DrawLine(p.ort + Vector3.up * .1f, p.heraus + Vector3.up * Mathf.Min(p.hoehe, 1.8f));
            }
        }
    }
}
