// Erzeugt von unity/werkzeuge/meridian/erde.py. Nicht von Hand ändern, Zuschnitt und Seewege stehen in gebiete.py.
namespace Spiele.Meridian.Regeln
{
    /// <summary>Die Weltkarte: Regionen, Gebiete, Grenzen, Seewege.</summary>
    public static class WeltDaten
    {
        public static readonly string[] Region = { "Arktis", "Nordamerika", "Südamerika", "Europa", "Afrika", "Orient", "Asien", "Ozeanien", "Antarktis" };
        public static readonly int[] Bonus = { 3, 5, 3, 6, 5, 4, 7, 4, 2 };
        public static readonly string[] Kuerzel = { "alaska", "nunavut", "groenland", "island", "westkanada", "ostkanada", "weststaaten", "oststaaten", "mexiko", "karibik", "orinoko", "amazonien", "brasilien", "anden", "patagonien", "britannien", "nordland", "westeuropa", "mitteleuropa", "mittelmeer", "dnjepr", "wolga", "sahara", "westafrika", "niltal", "ostafrika", "kongo", "suedafrika", "madagaskar", "levante", "arabien", "persien", "turkestan", "ural", "sibirien", "kamtschatka", "mongolei", "gelberfluss", "jangtse", "japan", "indochina", "indien", "sundainseln", "philippinen", "neuguinea", "westaustralien", "ostaustralien", "neuseeland", "westantarktis", "koeniginmaud", "wilkesland" };
        public static readonly string[] Name = { "Alaska", "Nunavut", "Grönland", "Island", "Westkanada", "Ostkanada", "Weststaaten", "Oststaaten", "Mexiko", "Karibik", "Orinoko", "Amazonien", "Brasilien", "Anden", "Patagonien", "Britannien", "Nordland", "Westeuropa", "Mitteleuropa", "Mittelmeer", "Dnjepr", "Wolga", "Sahara", "Westafrika", "Niltal", "Ostafrika", "Kongo", "Südafrika", "Madagaskar", "Levante", "Arabien", "Persien", "Turkestan", "Ural", "Sibirien", "Kamtschatka", "Mongolei", "Gelber Fluss", "Jangtse", "Japan", "Indochina", "Indien", "Sundainseln", "Philippinen", "Neuguinea", "Westaustralien", "Ostaustralien", "Neuseeland", "Westantarktis", "Königin-Maud-Land", "Wilkesland" };
        public static readonly int[] InRegion = { 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 2, 2, 2, 2, 2, 3, 3, 3, 3, 3, 3, 3, 4, 4, 4, 4, 4, 4, 4, 5, 5, 5, 5, 6, 6, 6, 6, 6, 6, 6, 6, 6, 7, 7, 7, 7, 7, 7, 8, 8, 8 };
        /// <summary>Mitte je Gebiet in Grad.</summary>
        public static readonly float[] Laenge = { -148.27f, -102.86f, -41.83f, -18.71f, -111.87f, -74.95f, -107.92f, -85.45f, -102.07f, -83.06f, -68.71f, -57.75f, -46.12f, -70.12f, -64.64f, -3.98f, 18.97f, -0.69f, 15.37f, 19.50f, 30.76f, 44.79f, 3.16f, -1.05f, 27.16f, 38.50f, 20.66f, 26.40f, 46.76f, 38.92f, 46.72f, 61.04f, 66.22f, 74.65f, 101.73f, 139.59f, 103.15f, 104.87f, 102.07f, 134.00f, 101.12f, 80.23f, 111.00f, 122.70f, 141.44f, 128.13f, 145.31f, 173.09f, -99.73f, 21.33f, 112.02f };
        public static readonly float[] Breite = { 64.35f, 68.71f, 73.18f, 64.94f, 55.13f, 51.97f, 39.72f, 38.94f, 23.86f, 15.04f, 4.59f, -6.15f, -17.04f, -12.57f, -33.39f, 54.01f, 62.46f, 43.99f, 50.49f, 43.38f, 50.03f, 57.73f, 24.21f, 9.91f, 16.82f, 2.36f, -4.28f, -22.78f, -19.25f, 36.93f, 22.43f, 32.21f, 45.91f, 60.11f, 61.14f, 62.92f, 46.96f, 42.36f, 30.47f, 38.13f, 17.72f, 22.97f, -0.67f, 12.85f, -5.44f, -24.74f, -26.94f, -39.42f, -80.22f, -78.41f, -76.91f };
        /// <summary>Gebiete mit einem Vulkan und sein Ort (Länge, Breite).</summary>
        public static readonly int[] Vulkan = { 3, 6, 8, 13, 19, 25, 35, 39, 42, 47, 50 };
        public static readonly float[] VulkanOrt = { -19.00f, 64.60f, -110.60f, 44.50f, -98.60f, 19.00f, -68.00f, -17.50f, 14.60f, 40.90f, 37.30f, -3.10f, 160.60f, 56.00f, 138.70f, 35.40f, 112.90f, -7.90f, 175.60f, -39.20f, 167.20f, -77.50f };
        /// <summary>Taugt als Hauptstadt.</summary>
        public static readonly int[] Hauptstadt = { 5, 6, 7, 8, 10, 12, 13, 14, 15, 16, 17, 18, 19, 21, 22, 23, 24, 25, 26, 27, 29, 30, 31, 32, 34, 36, 37, 38, 39, 40, 41, 42, 43, 45, 46 };
        /// <summary>Landgrenzen, immer zwei Zahlen.</summary>
        public static readonly int[] Grenze = { 0,1, 0,4, 1,4, 4,5, 4,6, 4,7, 5,7, 6,8, 6,7, 8,9, 9,10, 10,11, 10,13, 11,12, 11,13, 12,13, 12,14, 13,14, 16,20, 16,21, 17,18, 17,19, 18,19, 18,20, 18,21, 19,20, 19,29, 20,21, 21,32, 21,33, 21,29, 22,24, 22,23, 23,26, 24,25, 24,26, 24,29, 25,26, 25,27, 26,27, 29,30, 29,31, 31,32, 31,41, 31,37, 32,33, 32,37, 33,34, 33,36, 34,35, 34,36, 34,37, 35,37, 36,37, 37,38, 37,39, 37,41, 38,40, 38,41, 40,41, 40,42, 45,46, 48,49, 49,50 };
        /// <summary>Seewege, immer zwei Zahlen. Gleiche Reihenfolge wie in erde.bytes.</summary>
        public static readonly int[] Seeweg = { 0,35, 1,2, 2,3, 3,15, 3,16, 5,2, 7,9, 7,17, 12,23, 15,17, 15,16, 16,18, 17,22, 19,22, 24,30, 25,30, 25,28, 27,28, 28,41, 30,41, 39,35, 39,43, 43,38, 43,42, 43,44, 42,45, 44,46, 46,47, 28,45, 6,39, 1,34, 14,48, 27,49, 45,50, 47,50, 47,48 };
    }
}
