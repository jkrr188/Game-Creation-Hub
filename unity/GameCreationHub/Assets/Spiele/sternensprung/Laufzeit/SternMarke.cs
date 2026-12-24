using System.Collections.Generic;
using UnityEngine;

namespace Sternensprung
{
    /// Hängt an jedem Stern, damit Pip zum nächsten schauen kann. Eingesammelte (ausgeschaltete) Sterne fallen von selbst heraus
    public class SternMarke : MonoBehaviour
    {
        public static readonly List<SternMarke> alle = new();
        void OnEnable() => alle.Add(this);
        void OnDisable() => alle.Remove(this);
    }
}
