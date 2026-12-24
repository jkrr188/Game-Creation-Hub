using System;
using System.IO;
using System.Text;

namespace Basis.Hub
{
    /// <summary>Startargumente und Dateien, die der Hub liest: immer ganz oder gar nicht geschrieben.</summary>
    public static class HubDatei
    {
        static readonly UTF8Encoding OhneBom = new UTF8Encoding(false);

        /// <summary>Wert hinter einem Startargument ("-hubPruefung ordner"), sonst null.</summary>
        public static string Argument(string name)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (string.Equals(a[i], name, StringComparison.OrdinalIgnoreCase)) return a[i + 1];
            return null;
        }

        /// <summary>Schreibt erst daneben und schiebt dann an die richtige Stelle.</summary>
        public static void SchreibeAtomar(string pfad, string text)
        {
            string ordner = Path.GetDirectoryName(pfad);
            if (!string.IsNullOrEmpty(ordner)) Directory.CreateDirectory(ordner);
            string tmp = pfad + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            File.WriteAllText(tmp, text, OhneBom);
            try
            {
                if (File.Exists(pfad)) File.Replace(tmp, pfad, null);
                else File.Move(tmp, pfad);
            }
            catch (Exception)
            {
                // Datei dazwischen angelegt oder entfernt, oder das Dateisystem kann kein Replace.
                if (File.Exists(pfad)) File.Delete(pfad);
                File.Move(tmp, pfad);
            }
        }
    }
}
