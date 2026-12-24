using System;

namespace Basis.Hub.Editor
{
    /// <summary>
    /// Markiert die statische Methode ohne Parameter, die den Inhalt der Szene eines Spiels per Code baut:
    /// [HubSzene("mein-spiel")]. Der Hub ruft sie in einer leeren Szene auf und speichert das Ergebnis.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class HubSzeneAttribute : Attribute
    {
        public string Slug { get; }

        public HubSzeneAttribute(string slug)
        {
            Slug = slug;
        }
    }
}
