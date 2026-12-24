using UnityEngine;

namespace Kampf
{
    /// Sitzt auf jedem Trefferkörper (Ebene TREFFER) und leitet an den Besitzer weiter
    public class Trefferzone : MonoBehaviour { public Zone zone; public MonoBehaviour besitzer; public ITreffbar Ziel => besitzer as ITreffbar; }
}
