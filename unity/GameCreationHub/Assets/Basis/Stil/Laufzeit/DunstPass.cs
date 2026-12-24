using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Stil
{
    /// Dunst mit kurzer Sicht für Retro. Beginnt erst hinter der Kampfentfernung und hat die Farbe des Horizonts, am Tag wie in der Nacht.
    [System.Serializable]
    public class DunstPass : CustomPass
    {
        static readonly int DUNST = Shader.PropertyToID("_StilDunst");
        const int DURCHGANG = 4;

        public Material stoff;
        /// Anfang und Ende in Metern, Stärke 0…1, Helligkeit
        public Vector4 werte = new(48, 135, 1, 1);

        protected override bool executeInSceneView => false;

        protected override void Execute(CustomPassContext ctx)
        {
            if (!stoff || werte.z <= 0) return;
            ctx.propertyBlock.SetVector(DUNST, werte);
            CoreUtils.DrawFullScreen(ctx.cmd, stoff, ctx.propertyBlock, DURCHGANG);
        }
    }
}
