using UnityEngine;

namespace Nachtflut
{
    /// Pflanzt beim Start das hohe Gras nach InselForm.Gras. Die Szene bleibt dadurch klein, gezeichnet wird gebündelt über den GPU Resident Drawer.
    public class Inselgras : MonoBehaviour
    {
        public GameObject[] bueschel;
        /// Meter zwischen den Büscheln
        public float raster = .78f;

        void Start()
        {
            if (bueschel == null || bueschel.Length == 0) return;
            int n = (int)(44 / raster);
            for (int j = -n; j <= n; j++) for (int i = -n; i <= n; i++)
            {
                float x = (i + InselForm.Zahl(i, j, 71) * .9f) * raster, z = (j + InselForm.Zahl(i, j, 72) * .9f) * raster;
                if (x * x + z * z > 43 * 43) continue;
                float dicht = InselForm.Gras(x, z);
                if (InselForm.Zahl(i, j, 73) > dicht * .95f) continue;
                float g = .7f + .65f * InselForm.Zahl(i, j, 74) * (.6f + .6f * dicht);
                // am Weg niedergetreten, abseits hüfthoch
                g *= Mathf.Lerp(.55f, 1.15f, InselForm.Weich(.8f, 4, InselForm.WegAbstand(x, z)));
                var o = Instantiate(bueschel[(int)(InselForm.Zahl(i, j, 75) * bueschel.Length) % bueschel.Length], transform).transform;
                var hang = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, InselForm.Normale(x, z), .7f));
                o.localPosition = new Vector3(x, InselForm.Hoehe(x, z) - .02f, z);
                o.localRotation = hang * Quaternion.Euler(0, InselForm.Zahl(i, j, 76) * 360, 0);
                o.localScale = Vector3.one * g;
            }
        }
    }
}
