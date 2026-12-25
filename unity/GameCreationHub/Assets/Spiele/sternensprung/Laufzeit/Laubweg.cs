using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sternensprung
{
    /// Bäume haben keine Wand, die Kamera fährt durch sie hindurch: Steht eine Krone zwischen Kamera und Pip,
    /// wird der Baum so lange unsichtbar. Sein Schatten bleibt liegen
    public partial class Spiel
    {
        struct Baumkrone { public Vector3 mitte; public float r; public Renderer[] teile; public bool weg; }
        Baumkrone[] kronen;
        LevelWelt kronenWelt;

        /// Ausgeblendete Bäume wieder zeigen: vor einem Levelwechsel und im Menü, dort läuft LaubFrei nicht
        void LaubZurueck()
        {
            if (kronen == null) return;
            for (int i = 0; i < kronen.Length; i++)
            {
                if (!kronen[i].weg) continue;
                kronen[i].weg = false;
                foreach (var r in kronen[i].teile) if (r) r.shadowCastingMode = ShadowCastingMode.On;
            }
        }

        void LaubFrei(Vector3 auge, Vector3 kopf)
        {
            if (kronenWelt != welten[nr])
            {
                kronenWelt = welten[nr];
                var l = new List<Baumkrone>();
                foreach (var t in kronenWelt.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("deko ")) continue;
                    var laub = t.Find("Laub");
                    if (!laub || !laub.TryGetComponent<Renderer>(out var r)) continue;
                    var b = r.bounds;
                    if (b.extents.y < 1) continue; // Blumen
                    l.Add(new Baumkrone { mitte = b.center, r = Mathf.Max(b.extents.x, b.extents.z) + .15f, teile = t.GetComponentsInChildren<Renderer>(true) });
                }
                kronen = l.ToArray();
            }
            var hin = kopf - auge;
            float weit = Mathf.Max(.01f, hin.magnitude);
            hin /= weit;
            for (int i = 0; i < kronen.Length; i++)
            {
                ref var k = ref kronen[i];
                float s = Mathf.Clamp(Vector3.Dot(k.mitte - auge, hin), 0, Mathf.Max(0, weit - k.r * .8f));
                // etwas Spiel, damit der Baum an der Grenze nicht flackert
                bool weg = (auge + hin * s - k.mitte).sqrMagnitude < k.r * k.r * (k.weg ? 1.2f : .85f);
                if (weg == k.weg) continue;
                k.weg = weg;
                foreach (var r in k.teile) if (r) r.shadowCastingMode = weg ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            }
        }
    }
}
