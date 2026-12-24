using UnityEngine;
using UnityEngine.AI;

namespace Kampf
{
    /// Welt der Gegner in Unity: Wege über das NavMesh, Sicht über Physics. Legt im Spiel keinen Speicher an
    public class UnityUmwelt : IUmwelt
    {
        const QueryTriggerInteraction OHNE = QueryTriggerInteraction.Ignore;
        readonly NavMeshPath pfad = new();
        /// Ohne Netz (Probeszene) laufen sie geradeaus und bleiben vor Wänden stehen
        public bool netz;

        public bool Sicht(Vector3 a, Vector3 b) => !Physics.Linecast(a, b, Ebene.SICHT, OHNE);

        public bool Weg(Vector3 von, Vector3 zu, Vector3[] ecken, out int zahl)
        {
            zahl = 0;
            if (!netz) { ecken[0] = zu; zahl = 1; return true; }
            if (NavMesh.SamplePosition(zu, out var z, 2.5f, NavMesh.AllAreas)) zu = z.position;
            if (NavMesh.SamplePosition(von, out var v, 1, NavMesh.AllAreas)) von = v.position;
            if (!NavMesh.CalculatePath(von, zu, NavMesh.AllAreas, pfad) || pfad.status == NavMeshPathStatus.PathInvalid) return false;
            zahl = pfad.GetCornersNonAlloc(ecken);
            return zahl > 0;
        }

        public bool Rand(Vector3 von, Vector3 zu, out Vector3 ort, out Vector3 normale)
        {
            normale = Vector3.zero;
            if (!netz)
            {
                var r = zu - von;
                r.y = 0;
                float l = r.magnitude;
                ort = zu;
                if (l < 1e-5f || !Physics.SphereCast(von + Vector3.up * .8f, .3f, r / l, out var h, l, Ebene.WELT, OHNE)) return false;
                ort = von + r / l * Mathf.Max(0, h.distance - .02f);
                normale = new Vector3(h.normal.x, 0, h.normal.z).normalized;
                return true;
            }
            bool zuEnde = NavMesh.Raycast(von, zu, out var t, NavMesh.AllAreas);
            ort = t.position;
            if (!zuEnde) return false;
            normale = new Vector3(t.normal.x, 0, t.normal.z);
            if (t.mask != 0 && ort.x > -1e6f && ort.x < 1e6f) { ort += normale * .01f; return true; }
            // steht neben dem Netz: zurück auf den nächsten begehbaren Platz
            ort = NavMesh.SamplePosition(von, out var s, 1.5f, NavMesh.AllAreas) ? s.position : von;
            return true;
        }

        public bool Boden(Vector3 p, float weite, out Vector3 ort)
        {
            ort = p;
            if (!netz) { ort.y = Hoehe(p); return !Physics.CheckSphere(ort + Vector3.up * .9f, .35f, Ebene.WELT, OHNE); }
            if (!NavMesh.SamplePosition(p, out var t, weite, NavMesh.AllAreas)) return false;
            ort = t.position;
            return true;
        }

        public float Hoehe(Vector3 p) => Physics.Raycast(p + Vector3.up * .9f, Vector3.down, out var t, 2.4f, Ebene.WELT, OHNE) ? t.point.y : p.y;
    }
}
