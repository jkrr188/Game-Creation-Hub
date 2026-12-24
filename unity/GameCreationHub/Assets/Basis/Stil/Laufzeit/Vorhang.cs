using UnityEngine;

namespace Stil
{
    /// Schwarzes Bild für die paar Bilder, in denen Stil.Schalter beim Laden die Retro-Flächen vorwärmt
    public class Vorhang : MonoBehaviour
    {
        void OnGUI()
        {
            GUI.depth = -1000; GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        }
    }
}
